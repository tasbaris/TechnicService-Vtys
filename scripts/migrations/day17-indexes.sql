START TRANSACTION;
DROP INDEX "IX_StockMovements_SparePartId";

DROP INDEX "IX_ServiceOrders_DeviceId";

DROP INDEX "IX_ServiceOrders_TechnicianId";

CREATE INDEX "IX_StockMovements_SparePartId_CreatedAt_Id" ON "StockMovements" ("SparePartId", "CreatedAt" DESC, "Id" DESC);

CREATE INDEX "IX_ServiceOrders_DeviceId_OpenedAt_Id" ON "ServiceOrders" ("DeviceId", "OpenedAt" DESC, "Id" DESC);

CREATE INDEX "IX_ServiceOrders_TechnicianId_Status_OpenedAt_Id" ON "ServiceOrders" ("TechnicianId", "Status", "OpenedAt" DESC, "Id" DESC);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261222090131_WorkflowQueryIndexes', '10.0.12');

COMMIT;
