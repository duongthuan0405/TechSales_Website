using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AfterSaleModule.Migrations
{
    /// <inheritdoc />
    public partial class ADD_AfterSaleStageActors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "InventoryProcessedBy",
                schema: "after_sale",
                table: "ReturnTicketItem",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReturnedToCustomerBy",
                schema: "after_sale",
                table: "ReturnTicketItem",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompletedBy",
                schema: "after_sale",
                table: "ReturnTicket",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeliveredBy",
                schema: "after_sale",
                table: "RepairTicketItem",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FinishedBy",
                schema: "after_sale",
                table: "RepairTicketItem",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReviewedBy",
                schema: "after_sale",
                table: "RepairTicketItem",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "StartedBy",
                schema: "after_sale",
                table: "RepairTicketItem",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "InventoryProcessedBy",
                schema: "after_sale",
                table: "ReturnTicketItem");

            migrationBuilder.DropColumn(
                name: "ReturnedToCustomerBy",
                schema: "after_sale",
                table: "ReturnTicketItem");

            migrationBuilder.DropColumn(
                name: "CompletedBy",
                schema: "after_sale",
                table: "ReturnTicket");

            migrationBuilder.DropColumn(
                name: "DeliveredBy",
                schema: "after_sale",
                table: "RepairTicketItem");

            migrationBuilder.DropColumn(
                name: "FinishedBy",
                schema: "after_sale",
                table: "RepairTicketItem");

            migrationBuilder.DropColumn(
                name: "ReviewedBy",
                schema: "after_sale",
                table: "RepairTicketItem");

            migrationBuilder.DropColumn(
                name: "StartedBy",
                schema: "after_sale",
                table: "RepairTicketItem");
        }
    }
}
