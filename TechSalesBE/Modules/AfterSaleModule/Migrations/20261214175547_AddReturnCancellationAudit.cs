using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AfterSaleModule.Migrations
{
    /// <inheritdoc />
    public partial class AddReturnCancellationAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CancellationReason",
                schema: "after_sale",
                table: "ReturnTicket",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CancelledAt",
                schema: "after_sale",
                table: "ReturnTicket",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CancelledBy",
                schema: "after_sale",
                table: "ReturnTicket",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CancellationReason",
                schema: "after_sale",
                table: "ReturnTicket");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                schema: "after_sale",
                table: "ReturnTicket");

            migrationBuilder.DropColumn(
                name: "CancelledBy",
                schema: "after_sale",
                table: "ReturnTicket");
        }
    }
}
