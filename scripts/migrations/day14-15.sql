START TRANSACTION;
CREATE VIEW vw_open_services AS
SELECT s."Id" AS "ServiceOrderId", s."ServiceNumber", d."CustomerId", c."FirstName" || ' ' || c."LastName" AS "CustomerName",
 d."Brand" || ' ' || d."Model" AS "DeviceName", s."TechnicianId", u."FirstName" || ' ' || u."LastName" AS "TechnicianName", s."Status", s."OpenedAt"
FROM "ServiceOrders" s JOIN "Devices" d ON d."Id"=s."DeviceId" JOIN "Customers" c ON c."Id"=d."CustomerId"
LEFT JOIN "AspNetUsers" u ON u."Id"=s."TechnicianId"
WHERE s."Status" IN ('Accepted','Inspecting','WaitingForPart','Repairing');

CREATE VIEW vw_technician_workload AS
SELECT u."Id" AS "TechnicianId", u."FirstName" || ' ' || u."LastName" AS "TechnicianName", count(s."Id")::integer AS "OpenCount"
FROM "AspNetUsers" u
LEFT JOIN "ServiceOrders" s ON s."TechnicianId"=u."Id" AND s."Status" IN ('Accepted','Inspecting','WaitingForPart','Repairing')
WHERE u."IsActive" AND EXISTS (SELECT 1 FROM "AspNetUserRoles" ur JOIN "AspNetRoles" r ON r."Id"=ur."RoleId" WHERE ur."UserId"=u."Id" AND r."Name"='Technician')
GROUP BY u."Id", u."FirstName", u."LastName";

CREATE VIEW vw_low_stock_parts AS
SELECT "Id" AS "SparePartId", "PartCode", "Name", "StockQuantity", "CriticalStockThreshold", "UnitPrice"
FROM "SpareParts" WHERE "IsActive" AND "StockQuantity" <= "CriticalStockThreshold";

CREATE VIEW vw_customer_service_history AS
SELECT s."Id" AS "ServiceOrderId", s."ServiceNumber", d."CustomerId", c."FirstName" || ' ' || c."LastName" AS "CustomerName",
 d."Id" AS "DeviceId", d."Brand" || ' ' || d."Model" AS "DeviceName", s."Status", s."OpenedAt", s."CompletedAt", s."DeliveredAt",
 fn_service_total(s."Id") AS "Total"
FROM "ServiceOrders" s JOIN "Devices" d ON d."Id"=s."DeviceId" JOIN "Customers" c ON c."Id"=d."CustomerId";

CREATE VIEW vw_monthly_service_totals AS
SELECT date_trunc('month', "CompletedAt" AT TIME ZONE 'Europe/Istanbul')::date AS "Month",
 count(*)::integer AS "CompletedCount", sum(fn_service_total("Id")) AS "Total"
FROM "ServiceOrders" WHERE "Status" IN ('Completed','Delivered') AND "CompletedAt" IS NOT NULL
GROUP BY date_trunc('month', "CompletedAt" AT TIME ZONE 'Europe/Istanbul')::date;

CREATE VIEW vw_masked_customers WITH (security_barrier = true) AS
SELECT "Id" AS "CustomerId", "FirstName" || ' ' || "LastName" AS "CustomerName", "IsActive",
 CASE WHEN length("Phone") > 4 THEN repeat('*',length("Phone")-4) || right("Phone",4) ELSE repeat('*',length("Phone")) END AS "MaskedPhone",
 CASE WHEN "Email" IS NULL THEN NULL WHEN position('@' in "Email") > 1 THEN left("Email",1) || '***@' || split_part("Email",'@',2) ELSE '***' END AS "MaskedEmail"
FROM "Customers";


INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261215000000_Reports', '10.0.12');

COMMIT;
