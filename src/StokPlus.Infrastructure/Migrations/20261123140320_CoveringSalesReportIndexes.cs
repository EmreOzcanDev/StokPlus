using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StokPlus.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CoveringSalesReportIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Orders_Status_OrderDate",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_OrderItems_OrderId_Included",
                table: "OrderItems");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_OrderDate_Included",
                table: "Orders",
                column: "OrderDate")
                .Annotation("SqlServer:Include", new[] { "Status", "TotalAmount" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderItems_OrderId_Included",
                table: "OrderItems",
                column: "OrderId")
                .Annotation("SqlServer:Clustered", false)
                .Annotation("SqlServer:Include", new[] { "ProductId", "Quantity", "UnitPrice" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Orders_OrderDate_Included",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_OrderItems_OrderId_Included",
                table: "OrderItems");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_Status_OrderDate",
                table: "Orders",
                columns: new[] { "Status", "OrderDate" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderItems_OrderId_Included",
                table: "OrderItems",
                column: "OrderId")
                .Annotation("SqlServer:Clustered", false);
        }
    }
}
