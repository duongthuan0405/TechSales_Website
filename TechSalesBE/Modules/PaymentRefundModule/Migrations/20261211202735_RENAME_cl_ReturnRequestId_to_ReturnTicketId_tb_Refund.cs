using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PaymentRefundModule.Migrations
{
    /// <inheritdoc />
    public partial class RENAME_cl_ReturnRequestId_to_ReturnTicketId_tb_Refund : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ReturnRequestId",
                schema: "payment_refund",
                table: "Refund",
                newName: "ReturnTicketId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ReturnTicketId",
                schema: "payment_refund",
                table: "Refund",
                newName: "ReturnRequestId");
        }
    }
}
