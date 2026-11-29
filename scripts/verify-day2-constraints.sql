\set ON_ERROR_STOP on

-- =============================================================================
-- Gün 2 — K3 (Anahtar, Silme Davranışı, Rollback) & K4 (Kısıt) Doğrulama Scripti
-- Hedef Veritabanı : technical_service_dev (PostgreSQL 17)
-- Güvenlik Kuralı  : Tüm negatif testler subtransaction (BEGIN ... EXCEPTION)
--                    içinde çalışır; veritabanında hiçbir test/kirli satır bırakmaz.
-- =============================================================================

DO $$
DECLARE
    v_customer_id       int;
    v_device_id         int;
    v_service_order_id  int;
    v_spare_part_id     int;
    v_operation_type_id int;
    v_user_id           text;
    v_sqlstate          text;
    v_constraint        text;
    v_mismatch_count    int;
    v_part_count        int;
BEGIN
    -- Mevcut seed verisinden geçerli referans kimliklerini al
    SELECT "Id" INTO v_customer_id
    FROM "Customers" c
    WHERE EXISTS (SELECT 1 FROM "Devices" d WHERE d."CustomerId" = c."Id")
    ORDER BY "Id"
    LIMIT 1;

    SELECT "Id" INTO v_device_id FROM "Devices" ORDER BY "Id" LIMIT 1;
    SELECT "Id" INTO v_service_order_id FROM "ServiceOrders" ORDER BY "Id" LIMIT 1;
    SELECT "Id" INTO v_spare_part_id FROM "SpareParts" ORDER BY "Id" LIMIT 1;
    SELECT "Id" INTO v_operation_type_id FROM "OperationTypes" ORDER BY "Id" LIMIT 1;
    SELECT "Id" INTO v_user_id FROM "AspNetUsers" ORDER BY "Id" LIMIT 1;

    IF v_customer_id IS NULL OR v_device_id IS NULL OR v_service_order_id IS NULL
       OR v_spare_part_id IS NULL OR v_operation_type_id IS NULL OR v_user_id IS NULL THEN
        RAISE EXCEPTION 'FAIL: Doğrulama için gerekli seed verileri eksik. Önce "--seed" çalıştırın.';
    END IF;

    -- =========================================================================
    -- TEST 1 (K3): Geçersiz Foreign Key (Devices.CustomerId = -99999)
    -- =========================================================================
    BEGIN
        INSERT INTO "Devices" ("CustomerId", "DeviceType", "Brand", "Model", "SerialNumber")
        VALUES (-99999, 'Telefon', 'TestBrand', 'TestModel', 'SN-INVALID-FK');
        RAISE EXCEPTION 'FAIL [Test 1 - K3 Invalid FK]: Geçersiz CustomerId (-99999) engellenmedi!';
    EXCEPTION
        WHEN foreign_key_violation THEN
            GET STACKED DIAGNOSTICS v_sqlstate = RETURNED_SQLSTATE, v_constraint = CONSTRAINT_NAME;
            RAISE NOTICE 'PASS [Test 1 - K3 Invalid FK]: SQLSTATE=%, Constraint=%', v_sqlstate, v_constraint;
    END;

    -- =========================================================================
    -- TEST 2 (K3): ON DELETE RESTRICT (Cihazı olan müşteriyi silme engeli)
    -- =========================================================================
    BEGIN
        DELETE FROM "Customers" WHERE "Id" = v_customer_id;
        RAISE EXCEPTION 'FAIL [Test 2 - K3 ON DELETE RESTRICT]: Cihazı olan müşteri silindi!';
    EXCEPTION
        WHEN foreign_key_violation THEN
            GET STACKED DIAGNOSTICS v_sqlstate = RETURNED_SQLSTATE, v_constraint = CONSTRAINT_NAME;
            RAISE NOTICE 'PASS [Test 2 - K3 ON DELETE RESTRICT]: SQLSTATE=%, Constraint=%', v_sqlstate, v_constraint;
    END;

    -- =========================================================================
    -- TEST 3 (K3): Transaction Atomik Rollback Testi
    -- Geçerli bir müşteri eklenir, hemen ardından aynı blokta geçersiz stok
    -- eklenerek CHECK ihlali tetiklenir; müşterinin de geri alındığı doğrulanır.
    -- =========================================================================
    BEGIN
        INSERT INTO "Customers" ("FirstName", "LastName", "Phone", "Email")
        VALUES ('Rollback', 'TestUser', '+905559990000', 'rollback.test@example.com');

        -- Bilinçli CHECK ihlali (StockQuantity = -1)
        INSERT INTO "SpareParts" ("PartCode", "Name", "UnitPrice", "StockQuantity", "CriticalStockThreshold")
        VALUES ('PRT-ROLLBACK-FAIL', 'Rollback Test Parçası', 100.00, -1, 0);

        RAISE EXCEPTION 'FAIL [Test 3 - K3 Transaction Rollback]: Hatalı stok kaydı engellenmedi!';
    EXCEPTION
        WHEN check_violation THEN
            GET STACKED DIAGNOSTICS v_sqlstate = RETURNED_SQLSTATE, v_constraint = CONSTRAINT_NAME;
            IF EXISTS (SELECT 1 FROM "Customers" WHERE "Phone" = '+905559990000') THEN
                RAISE EXCEPTION 'FAIL [Test 3 - K3 Transaction Rollback]: Müşteri kaydı geri alınmadı (kısmi kayıt kaldı)!';
            END IF;
            RAISE NOTICE 'PASS [Test 3 - K3 Transaction Rollback]: SQLSTATE=%, Constraint=%, Kısmi müşteri satırı geri alındı (0 satır).', v_sqlstate, v_constraint;
    END;

    -- =========================================================================
    -- TEST 4 (K4): UNIQUE Kısıtları (ServiceNumber & PartCode)
    -- =========================================================================
    -- 4a: Tekrarlı ServiceOrders.ServiceNumber ('SRV-000001')
    BEGIN
        INSERT INTO "ServiceOrders" ("ServiceNumber", "DeviceId", "CreatedByUserId", "Complaint", "Status")
        VALUES ('SRV-000001', v_device_id, v_user_id, 'Tekrarlı servis numarası testi', 'Accepted');
        RAISE EXCEPTION 'FAIL [Test 4a - K4 UNIQUE ServiceNumber]: Tekrarlı SRV-000001 engellenmedi!';
    EXCEPTION
        WHEN unique_violation THEN
            GET STACKED DIAGNOSTICS v_sqlstate = RETURNED_SQLSTATE, v_constraint = CONSTRAINT_NAME;
            RAISE NOTICE 'PASS [Test 4a - K4 UNIQUE ServiceNumber]: SQLSTATE=%, Constraint=%', v_sqlstate, v_constraint;
    END;

    -- 4b: Tekrarlı SpareParts.PartCode ('PRT-BAT-IP14')
    BEGIN
        INSERT INTO "SpareParts" ("PartCode", "Name", "UnitPrice", "StockQuantity", "CriticalStockThreshold")
        VALUES ('PRT-BAT-IP14', 'Tekrarlı Parça Kodu Testi', 500.00, 1, 0);
        RAISE EXCEPTION 'FAIL [Test 4b - K4 UNIQUE PartCode]: Tekrarlı PRT-BAT-IP14 engellenmedi!';
    EXCEPTION
        WHEN unique_violation THEN
            GET STACKED DIAGNOSTICS v_sqlstate = RETURNED_SQLSTATE, v_constraint = CONSTRAINT_NAME;
            RAISE NOTICE 'PASS [Test 4b - K4 UNIQUE PartCode]: SQLSTATE=%, Constraint=%', v_sqlstate, v_constraint;
    END;

    -- =========================================================================
    -- TEST 5 (K4): NOT NULL Kısıtı (Customers.Phone = NULL)
    -- =========================================================================
    BEGIN
        INSERT INTO "Customers" ("FirstName", "LastName", "Phone")
        VALUES ('Null', 'PhoneTest', NULL);
        RAISE EXCEPTION 'FAIL [Test 5 - K4 NOT NULL]: NULL telefon değeri engellenmedi!';
    EXCEPTION
        WHEN not_null_violation THEN
            GET STACKED DIAGNOSTICS v_sqlstate = RETURNED_SQLSTATE, v_constraint = CONSTRAINT_NAME;
            RAISE NOTICE 'PASS [Test 5 - K4 NOT NULL]: SQLSTATE=%, Column=Customers.Phone', v_sqlstate;
    END;

    -- =========================================================================
    -- TEST 6 (K4): CHECK Kısıtları — Miktar (PartUsages & StockMovements)
    -- =========================================================================
    -- 6a: PartUsages.Quantity = 0
    BEGIN
        INSERT INTO "PartUsages" ("ServiceOrderId", "SparePartId", "UsedByUserId", "Quantity", "UnitPriceAtUsage")
        VALUES (v_service_order_id, v_spare_part_id, v_user_id, 0, 100.00);
        RAISE EXCEPTION 'FAIL [Test 6a - K4 CHECK Miktar PartUsages]: Quantity=0 engellenmedi!';
    EXCEPTION
        WHEN check_violation THEN
            GET STACKED DIAGNOSTICS v_sqlstate = RETURNED_SQLSTATE, v_constraint = CONSTRAINT_NAME;
            RAISE NOTICE 'PASS [Test 6a - K4 CHECK Miktar PartUsages]: SQLSTATE=%, Constraint=%', v_sqlstate, v_constraint;
    END;

    -- 6b: StockMovements.QuantityChange = 0
    BEGIN
        INSERT INTO "StockMovements" ("SparePartId", "PartUsageId", "MovementType", "QuantityChange", "PerformedByUserId", "Note")
        VALUES (v_spare_part_id, NULL, 'StockIn', 0, v_user_id, 'Sıfır miktar testi');
        RAISE EXCEPTION 'FAIL [Test 6b - K4 CHECK Miktar StockMovements Zero]: QuantityChange=0 engellenmedi!';
    EXCEPTION
        WHEN check_violation THEN
            GET STACKED DIAGNOSTICS v_sqlstate = RETURNED_SQLSTATE, v_constraint = CONSTRAINT_NAME;
            RAISE NOTICE 'PASS [Test 6b - K4 CHECK Miktar StockMovements Zero]: SQLSTATE=%, Constraint=%', v_sqlstate, v_constraint;
    END;

    -- 6c: StockMovements yön tutarsızlığı (StockIn ile -1)
    BEGIN
        INSERT INTO "StockMovements" ("SparePartId", "PartUsageId", "MovementType", "QuantityChange", "PerformedByUserId", "Note")
        VALUES (v_spare_part_id, NULL, 'StockIn', -1, v_user_id, 'Yön tutarsızlığı testi');
        RAISE EXCEPTION 'FAIL [Test 6c - K4 CHECK Miktar StockMovements Direction]: StockIn ile -1 engellenmedi!';
    EXCEPTION
        WHEN check_violation THEN
            GET STACKED DIAGNOSTICS v_sqlstate = RETURNED_SQLSTATE, v_constraint = CONSTRAINT_NAME;
            RAISE NOTICE 'PASS [Test 6c - K4 CHECK Miktar StockMovements Direction]: SQLSTATE=%, Constraint=%', v_sqlstate, v_constraint;
    END;

    -- =========================================================================
    -- TEST 7 (K4): CHECK Kısıtları — Fiyat (AppliedLaborPrice & UnitPrice)
    -- =========================================================================
    -- 7a: ServiceOperations.AppliedLaborPrice = -10.00
    BEGIN
        INSERT INTO "ServiceOperations" ("ServiceOrderId", "OperationTypeId", "PerformedByUserId", "Description", "AppliedLaborPrice")
        VALUES (v_service_order_id, v_operation_type_id, v_user_id, 'Negatif işçilik ücreti testi', -10.00);
        RAISE EXCEPTION 'FAIL [Test 7a - K4 CHECK Fiyat ServiceOperations]: AppliedLaborPrice=-10.00 engellenmedi!';
    EXCEPTION
        WHEN check_violation THEN
            GET STACKED DIAGNOSTICS v_sqlstate = RETURNED_SQLSTATE, v_constraint = CONSTRAINT_NAME;
            RAISE NOTICE 'PASS [Test 7a - K4 CHECK Fiyat ServiceOperations]: SQLSTATE=%, Constraint=%', v_sqlstate, v_constraint;
    END;

    -- 7b: SpareParts.UnitPrice = -5.00
    BEGIN
        INSERT INTO "SpareParts" ("PartCode", "Name", "UnitPrice", "StockQuantity", "CriticalStockThreshold")
        VALUES ('PRT-NEG-PRICE', 'Negatif Fiyat Testi', -5.00, 1, 0);
        RAISE EXCEPTION 'FAIL [Test 7b - K4 CHECK Fiyat SpareParts]: UnitPrice=-5.00 engellenmedi!';
    EXCEPTION
        WHEN check_violation THEN
            GET STACKED DIAGNOSTICS v_sqlstate = RETURNED_SQLSTATE, v_constraint = CONSTRAINT_NAME;
            RAISE NOTICE 'PASS [Test 7b - K4 CHECK Fiyat SpareParts]: SQLSTATE=%, Constraint=%', v_sqlstate, v_constraint;
    END;

    -- =========================================================================
    -- TEST 8 (K4): CHECK Kısıtı — Stok (SpareParts.StockQuantity = -1)
    -- =========================================================================
    BEGIN
        INSERT INTO "SpareParts" ("PartCode", "Name", "UnitPrice", "StockQuantity", "CriticalStockThreshold")
        VALUES ('PRT-NEG-STOCK', 'Negatif Stok Testi', 250.00, -1, 0);
        RAISE EXCEPTION 'FAIL [Test 8 - K4 CHECK Stok]: StockQuantity=-1 engellenmedi!';
    EXCEPTION
        WHEN check_violation THEN
            GET STACKED DIAGNOSTICS v_sqlstate = RETURNED_SQLSTATE, v_constraint = CONSTRAINT_NAME;
            RAISE NOTICE 'PASS [Test 8 - K4 CHECK Stok]: SQLSTATE=%, Constraint=%', v_sqlstate, v_constraint;
    END;

    -- =========================================================================
    -- TEST 9 (K4): CHECK Kısıtları — Tarih Sırası (CompletedAt & DeliveredAt)
    -- =========================================================================
    -- 9a: CompletedAt < OpenedAt
    BEGIN
        INSERT INTO "ServiceOrders" (
            "ServiceNumber", "DeviceId", "TechnicianId", "CreatedByUserId",
            "Complaint", "Diagnosis", "Status", "OpenedAt", "CompletedAt"
        )
        VALUES (
            'SRV-TEST-DATE-1', v_device_id, v_user_id, v_user_id,
            'Tarih testi şikayeti', 'Tarih testi tespiti', 'Completed',
            TIMESTAMPTZ '2026-11-29 12:00:00+00',
            TIMESTAMPTZ '2026-11-29 10:00:00+00'
        );
        RAISE EXCEPTION 'FAIL [Test 9a - K4 CHECK Tarih CompletedAt]: CompletedAt < OpenedAt engellenmedi!';
    EXCEPTION
        WHEN check_violation THEN
            GET STACKED DIAGNOSTICS v_sqlstate = RETURNED_SQLSTATE, v_constraint = CONSTRAINT_NAME;
            RAISE NOTICE 'PASS [Test 9a - K4 CHECK Tarih CompletedAt]: SQLSTATE=%, Constraint=%', v_sqlstate, v_constraint;
    END;

    -- 9b: DeliveredAt < CompletedAt
    BEGIN
        INSERT INTO "ServiceOrders" (
            "ServiceNumber", "DeviceId", "TechnicianId", "CreatedByUserId",
            "Complaint", "Diagnosis", "Status", "OpenedAt", "CompletedAt", "DeliveredAt"
        )
        VALUES (
            'SRV-TEST-DATE-2', v_device_id, v_user_id, v_user_id,
            'Teslim tarih testi şikayeti', 'Teslim tarih testi tespiti', 'Delivered',
            TIMESTAMPTZ '2026-11-29 10:00:00+00',
            TIMESTAMPTZ '2026-11-29 12:00:00+00',
            TIMESTAMPTZ '2026-11-29 11:00:00+00'
        );
        RAISE EXCEPTION 'FAIL [Test 9b - K4 CHECK Tarih DeliveredAt]: DeliveredAt < CompletedAt engellenmedi!';
    EXCEPTION
        WHEN check_violation THEN
            GET STACKED DIAGNOSTICS v_sqlstate = RETURNED_SQLSTATE, v_constraint = CONSTRAINT_NAME;
            RAISE NOTICE 'PASS [Test 9b - K4 CHECK Tarih DeliveredAt]: SQLSTATE=%, Constraint=%', v_sqlstate, v_constraint;
    END;

    -- =========================================================================
    -- MUTABAKAT KONTROLÜ: SpareParts.StockQuantity == SUM(StockMovements.QuantityChange)
    -- =========================================================================
    SELECT COUNT(*) INTO v_part_count FROM "SpareParts";

    SELECT COUNT(*) INTO v_mismatch_count
    FROM "SpareParts" sp
    WHERE sp."StockQuantity" <> COALESCE(
        (SELECT SUM(sm."QuantityChange") FROM "StockMovements" sm WHERE sm."SparePartId" = sp."Id"),
        0
    );

    IF v_mismatch_count > 0 THEN
        RAISE EXCEPTION 'FAIL [Stok Mutabakatı]: % adet parçada StockQuantity ile StockMovements toplamı uyuşmuyor!', v_mismatch_count;
    END IF;

    RAISE NOTICE 'PASS [Stok Mutabakatı]: Tüm % yedek parçanın StockQuantity değeri StockMovements toplamıyla birebir eşleşiyor.', v_part_count;
END $$;

-- Salt-okunur stok mutabakat özeti
SELECT
    sp."PartCode",
    sp."StockQuantity" AS "CurrentStock",
    COALESCE(SUM(sm."QuantityChange"), 0) AS "MovementsSum",
    (sp."StockQuantity" = COALESCE(SUM(sm."QuantityChange"), 0)) AS "IsReconciled"
FROM "SpareParts" sp
LEFT JOIN "StockMovements" sm ON sm."SparePartId" = sp."Id"
GROUP BY sp."Id", sp."PartCode", sp."StockQuantity"
ORDER BY sp."PartCode";
