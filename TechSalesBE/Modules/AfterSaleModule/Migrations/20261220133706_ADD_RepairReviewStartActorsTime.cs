using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AfterSaleModule.Migrations
{
    /// <inheritdoc />
    public partial class ADD_RepairReviewStartActorsTime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewedAt",
                schema: "after_sale",
                table: "RepairTicketItem",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "StartedAt",
                schema: "after_sale",
                table: "RepairTicketItem",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                schema: "after_sale",
                table: "RepairTicketItem");

            migrationBuilder.DropColumn(
                name: "StartedAt",
                schema: "after_sale",
                table: "RepairTicketItem");
        }
    }
}
