using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderingModule.Migrations
{
    /// <inheritdoc />
    public partial class ADD_cl_DeliveredAt_tb_Order : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeliveredAt",
                schema: "ordering",
                table: "Order",
                type: "timestamp with time zone",
                nullable: true);

            // In the existing lifecycle UpdatedAt is written only on status transitions;
            // DELIVERED is terminal, so its last transition is the delivery confirmation.
            // Do not invent a timestamp for rows without a valid historical transition.
            migrationBuilder.Sql("""
                UPDATE ordering."Order"
                SET "DeliveredAt" = "UpdatedAt"
                WHERE "Status" = 'DELIVERED'
                  AND "DeliveredAt" IS NULL
                  AND "UpdatedAt" IS NOT NULL
                  AND "UpdatedAt" >= "CreatedAt";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeliveredAt",
                schema: "ordering",
                table: "Order");
        }
    }
}
