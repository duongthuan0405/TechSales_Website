using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PromotionModule.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TrackOrderVoucherUsage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CustomerId",
                schema: "promotion",
                table: "OrderVoucher",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<long>(
                name: "DiscountAmount",
                schema: "promotion",
                table: "OrderVoucher",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "ProductAmount",
                schema: "promotion",
                table: "OrderVoucher",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<bool>(
                name: "Restored",
                schema: "promotion",
                table: "OrderVoucher",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_OrderVoucher_OrderId",
                schema: "promotion",
                table: "OrderVoucher",
                column: "OrderId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OrderVoucher_OrderId",
                schema: "promotion",
                table: "OrderVoucher");

            migrationBuilder.DropColumn(
                name: "CustomerId",
                schema: "promotion",
                table: "OrderVoucher");

            migrationBuilder.DropColumn(
                name: "DiscountAmount",
                schema: "promotion",
                table: "OrderVoucher");

            migrationBuilder.DropColumn(
                name: "ProductAmount",
                schema: "promotion",
                table: "OrderVoucher");

            migrationBuilder.DropColumn(
                name: "Restored",
                schema: "promotion",
                table: "OrderVoucher");
        }
    }
}
