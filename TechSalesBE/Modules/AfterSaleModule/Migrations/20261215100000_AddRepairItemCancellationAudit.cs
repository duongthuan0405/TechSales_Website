using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AfterSaleModule.Migrations;

public partial class AddRepairItemCancellationAudit : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CancellationReason",
            schema: "after_sale",
            table: "RepairTicketItem",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "CancelledBy",
            schema: "after_sale",
            table: "RepairTicketItem",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "CancelledAt",
            schema: "after_sale",
            table: "RepairTicketItem",
            type: "timestamp with time zone",
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CancellationReason",
            schema: "after_sale",
            table: "RepairTicketItem");

        migrationBuilder.DropColumn(
            name: "CancelledBy",
            schema: "after_sale",
            table: "RepairTicketItem");

        migrationBuilder.DropColumn(
            name: "CancelledAt",
            schema: "after_sale",
            table: "RepairTicketItem");
    }
}
