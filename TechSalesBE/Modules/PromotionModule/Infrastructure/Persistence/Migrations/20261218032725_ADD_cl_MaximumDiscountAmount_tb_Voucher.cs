using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PromotionModule.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ADD_cl_MaximumDiscountAmount_tb_Voucher : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "MaximumDiscountAmount",
                schema: "promotion",
                table: "Voucher",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MaximumDiscountAmount",
                schema: "promotion",
                table: "Voucher");
        }
    }
}
