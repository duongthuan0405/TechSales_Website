using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderingModule.Migrations
{
    /// <inheritdoc />
    public partial class ADD_OrderStageActors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ApprovedAt",
                schema: "ordering",
                table: "Order",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApprovedBy",
                schema: "ordering",
                table: "Order",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CancelledAt",
                schema: "ordering",
                table: "Order",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CancelledBy",
                schema: "ordering",
                table: "Order",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeliveredBy",
                schema: "ordering",
                table: "Order",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ShippedAt",
                schema: "ordering",
                table: "Order",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ShippedBy",
                schema: "ordering",
                table: "Order",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ApprovedAt",
                schema: "ordering",
                table: "Order");

            migrationBuilder.DropColumn(
                name: "ApprovedBy",
                schema: "ordering",
                table: "Order");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                schema: "ordering",
                table: "Order");

            migrationBuilder.DropColumn(
                name: "CancelledBy",
                schema: "ordering",
                table: "Order");

            migrationBuilder.DropColumn(
                name: "DeliveredBy",
                schema: "ordering",
                table: "Order");

            migrationBuilder.DropColumn(
                name: "ShippedAt",
                schema: "ordering",
                table: "Order");

            migrationBuilder.DropColumn(
                name: "ShippedBy",
                schema: "ordering",
                table: "Order");
        }
    }
}
