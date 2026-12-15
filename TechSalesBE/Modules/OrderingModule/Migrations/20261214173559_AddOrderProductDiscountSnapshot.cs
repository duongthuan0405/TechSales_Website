using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderingModule.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderProductDiscountSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "ProductDiscountAmount",
                schema: "ordering",
                table: "Order",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ProductDiscountAmount",
                schema: "ordering",
                table: "Order");
        }
    }
}
