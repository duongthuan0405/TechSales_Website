using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AfterSaleModule.Migrations
{
    /// <inheritdoc />
    public partial class ADD_cl_ContactName_ContactPhone_ContactNote_tb_ReturnTicket_RepairTicket : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ContactName",
                schema: "after_sale",
                table: "ReturnTicket",
                type: "character varying(150)",
                maxLength: 150,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ContactNote",
                schema: "after_sale",
                table: "ReturnTicket",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactPhone",
                schema: "after_sale",
                table: "ReturnTicket",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ContactName",
                schema: "after_sale",
                table: "RepairTicket",
                type: "character varying(150)",
                maxLength: 150,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ContactNote",
                schema: "after_sale",
                table: "RepairTicket",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactPhone",
                schema: "after_sale",
                table: "RepairTicket",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ContactName",
                schema: "after_sale",
                table: "ReturnTicket");

            migrationBuilder.DropColumn(
                name: "ContactNote",
                schema: "after_sale",
                table: "ReturnTicket");

            migrationBuilder.DropColumn(
                name: "ContactPhone",
                schema: "after_sale",
                table: "ReturnTicket");

            migrationBuilder.DropColumn(
                name: "ContactName",
                schema: "after_sale",
                table: "RepairTicket");

            migrationBuilder.DropColumn(
                name: "ContactNote",
                schema: "after_sale",
                table: "RepairTicket");

            migrationBuilder.DropColumn(
                name: "ContactPhone",
                schema: "after_sale",
                table: "RepairTicket");
        }
    }
}
