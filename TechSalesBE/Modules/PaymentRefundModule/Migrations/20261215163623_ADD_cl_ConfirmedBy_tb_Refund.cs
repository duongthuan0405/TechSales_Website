using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PaymentRefundModule.Migrations
{
    /// <inheritdoc />
    public partial class ADD_cl_ConfirmedBy_tb_Refund : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ConfirmedBy",
                schema: "payment_refund",
                table: "Refund",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ConfirmedBy",
                schema: "payment_refund",
                table: "Refund");
        }
    }
}
