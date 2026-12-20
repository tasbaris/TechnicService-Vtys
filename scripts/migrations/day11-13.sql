START TRANSACTION;
CREATE FUNCTION fn_service_total(p_service integer) RETURNS numeric
LANGUAGE sql STABLE AS $$
 SELECT COALESCE((SELECT sum("AppliedLaborPrice") FROM "ServiceOperations" WHERE "ServiceOrderId"=p_service),0)
 + COALESCE((SELECT sum("Quantity"::numeric * "UnitPriceAtUsage") FROM "PartUsages" WHERE "ServiceOrderId"=p_service),0);
$$;
CREATE FUNCTION fn_service_duration_hours(p_service integer) RETURNS numeric
LANGUAGE sql STABLE AS $$
 SELECT extract(epoch FROM ("CompletedAt" - "OpenedAt"))/3600 FROM "ServiceOrders" WHERE "Id"=p_service;
$$;

CREATE PROCEDURE sp_use_spare_part(p_service integer, p_part integer, p_quantity integer, p_actor text)
LANGUAGE plpgsql AS $$
DECLARE s "ServiceOrders"%ROWTYPE; p "SpareParts"%ROWTYPE; usage_id integer;
BEGIN
 SELECT * INTO s FROM "ServiceOrders" WHERE "Id"=p_service FOR UPDATE;
 IF NOT FOUND THEN RAISE EXCEPTION 'Servis bulunamadı.' USING ERRCODE='P0002'; END IF;
 IF NOT EXISTS (SELECT 1 FROM "AspNetUsers" u JOIN "AspNetUserRoles" ur ON ur."UserId"=u."Id" JOIN "AspNetRoles" r ON r."Id"=ur."RoleId"
 WHERE u."Id"=p_actor AND u."IsActive" AND (r."Name" IN ('Admin','Advisor') OR (r."Name"='Technician' AND s."TechnicianId"=p_actor)))
 THEN RAISE EXCEPTION 'Servis bulunamadı.' USING ERRCODE='P0002'; END IF;
 IF s."Status" NOT IN ('Accepted','Inspecting','WaitingForPart','Repairing') THEN RAISE EXCEPTION 'Kapalı servise parça eklenemez.'; END IF;
 IF p_quantity IS NULL OR p_quantity <= 0 THEN RAISE EXCEPTION 'Miktar pozitif olmalıdır.'; END IF;
 SELECT * INTO p FROM "SpareParts" WHERE "Id"=p_part FOR UPDATE;
 IF NOT FOUND OR NOT p."IsActive" THEN RAISE EXCEPTION 'Aktif parça seçiniz.'; END IF;
 IF p."StockQuantity" < p_quantity THEN RAISE EXCEPTION 'Yetersiz stok.'; END IF;
 INSERT INTO "PartUsages" ("ServiceOrderId","SparePartId","UsedByUserId","Quantity","UnitPriceAtUsage","UsedAt")
 VALUES (p_service,p_part,p_actor,p_quantity,p."UnitPrice",clock_timestamp()) RETURNING "Id" INTO usage_id;
 UPDATE "SpareParts" SET "StockQuantity"="StockQuantity"-p_quantity WHERE "Id"=p_part;
 INSERT INTO "StockMovements" ("SparePartId","PartUsageId","MovementType","QuantityChange","PerformedByUserId","CreatedAt")
 VALUES (p_part,usage_id,'PartUsage',-p_quantity,p_actor,clock_timestamp());
END; $$;

CREATE PROCEDURE sp_complete_service(p_service integer, p_actor text)
LANGUAGE plpgsql AS $$
DECLARE s "ServiceOrders"%ROWTYPE; completed timestamptz;
BEGIN
 SELECT * INTO s FROM "ServiceOrders" WHERE "Id"=p_service FOR UPDATE;
 IF NOT FOUND THEN RAISE EXCEPTION 'Servis bulunamadı.' USING ERRCODE='P0002'; END IF;
 IF NOT EXISTS (SELECT 1 FROM "AspNetUsers" u JOIN "AspNetUserRoles" ur ON ur."UserId"=u."Id" JOIN "AspNetRoles" r ON r."Id"=ur."RoleId"
 WHERE u."Id"=p_actor AND u."IsActive" AND (r."Name" IN ('Admin','Advisor') OR (r."Name"='Technician' AND s."TechnicianId"=p_actor)))
 THEN RAISE EXCEPTION 'Servis bulunamadı.' USING ERRCODE='P0002'; END IF;
 IF s."Status" NOT IN ('Inspecting','WaitingForPart','Repairing') OR s."TechnicianId" IS NULL THEN RAISE EXCEPTION 'Servis tamamlanmaya uygun değil.'; END IF;
 IF s."Diagnosis" IS NULL OR length(btrim(s."Diagnosis"))=0 THEN RAISE EXCEPTION 'Arıza tespiti zorunludur.'; END IF;
 IF NOT EXISTS (SELECT 1 FROM "ServiceOperations" WHERE "ServiceOrderId"=p_service) AND NOT EXISTS (SELECT 1 FROM "PartUsages" WHERE "ServiceOrderId"=p_service) THEN RAISE EXCEPTION 'En az bir işçilik veya parça kaydı gerekir.'; END IF;
 completed := clock_timestamp();
 UPDATE "ServiceOrders" SET "Status"='Completed', "CompletedAt"=completed WHERE "Id"=p_service;
 INSERT INTO "ServiceStatusHistories" ("ServiceOrderId","PreviousStatus","NewStatus","ChangedByUserId","ChangedAt","Note")
 VALUES (p_service,s."Status",'Completed',p_actor,completed,'Servis tamamlandı.');
END; $$;


INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261214000000_ServiceProcedures', '10.0.12');

COMMIT;
