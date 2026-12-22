using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TechnicalService.Data.Migrations
{
    /// <inheritdoc />
    public partial class WorkflowQueryIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockMovements_SparePartId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_ServiceOrders_DeviceId",
                table: "ServiceOrders");

            migrationBuilder.DropIndex(
                name: "IX_ServiceOrders_TechnicianId",
                table: "ServiceOrders");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_SparePartId_CreatedAt_Id",
                table: "StockMovements",
                columns: new[] { "SparePartId", "CreatedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrders_DeviceId_OpenedAt_Id",
                table: "ServiceOrders",
                columns: new[] { "DeviceId", "OpenedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrders_TechnicianId_Status_OpenedAt_Id",
                table: "ServiceOrders",
                columns: new[] { "TechnicianId", "Status", "OpenedAt", "Id" },
                descending: new[] { false, false, true, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockMovements_SparePartId_CreatedAt_Id",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_ServiceOrders_DeviceId_OpenedAt_Id",
                table: "ServiceOrders");

            migrationBuilder.DropIndex(
                name: "IX_ServiceOrders_TechnicianId_Status_OpenedAt_Id",
                table: "ServiceOrders");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_SparePartId",
                table: "StockMovements",
                column: "SparePartId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrders_DeviceId",
                table: "ServiceOrders",
                column: "DeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrders_TechnicianId",
                table: "ServiceOrders",
                column: "TechnicianId");
        }
    }
}
