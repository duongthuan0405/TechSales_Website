using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AfterSaleModule.Migrations
{
    /// <inheritdoc />
    public partial class CHANGE_Tb_of_this_module : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RepairResult",
                schema: "after_sale");

            migrationBuilder.DropTable(
                name: "ReturnRequestImage",
                schema: "after_sale");

            migrationBuilder.DropTable(
                name: "ReturnResult",
                schema: "after_sale");

            migrationBuilder.DropTable(
                name: "ReturnResultProductUnit",
                schema: "after_sale");

            migrationBuilder.DropTable(
                name: "RepairRequest",
                schema: "after_sale");

            migrationBuilder.DropTable(
                name: "ReturnRequest",
                schema: "after_sale");

            migrationBuilder.DropTable(
                name: "ReturnRequestReason",
                schema: "after_sale");

            migrationBuilder.CreateTable(
                name: "RepairTicket",
                schema: "after_sale",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Note = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RepairTicket", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ReturnTicket",
                schema: "after_sale",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, defaultValue: "CHECKING"),
                    ReasonDescription = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReviewedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReturnTicket", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RepairTicketItem",
                schema: "after_sale",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RepairTicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    SerialNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, defaultValue: "CHECKING"),
                    ProblemDescription = table.Column<string>(type: "text", nullable: false),
                    ReceivedCondition = table.Column<string>(type: "text", nullable: false),
                    RepairType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CheckingResult = table.Column<string>(type: "text", nullable: true),
                    SolutionDescription = table.Column<string>(type: "text", nullable: true),
                    TotalAmount = table.Column<long>(type: "bigint", nullable: true),
                    CustomerApprovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CustomerApprovalRecordedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    RepairFinishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeliveredToCustomerAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RepairTicketItem", x => x.Id);
                    table.CheckConstraint("CK_RepairTicketItem_TotalAmount", "\"TotalAmount\" IS NULL OR \"TotalAmount\" >= 0");
                    table.ForeignKey(
                        name: "FK_RepairTicketItem_RepairTicket_RepairTicketId",
                        column: x => x.RepairTicketId,
                        principalSchema: "after_sale",
                        principalTable: "RepairTicket",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReturnTicketItem",
                schema: "after_sale",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReturnTicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    SerialNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Decision = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, defaultValue: "PENDING"),
                    CheckingDescription = table.Column<string>(type: "text", nullable: true),
                    RefundAmount = table.Column<long>(type: "bigint", nullable: true),
                    StockDisposition = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    InventoryProcessedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ReturnedToCustomerAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReturnTicketItem", x => x.Id);
                    table.CheckConstraint("CK_ReturnTicketItem_RefundAmount", "\"RefundAmount\" IS NULL OR \"RefundAmount\" >= 0");
                    table.ForeignKey(
                        name: "FK_ReturnTicketItem_ReturnTicket_ReturnTicketId",
                        column: x => x.ReturnTicketId,
                        principalSchema: "after_sale",
                        principalTable: "ReturnTicket",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RepairTicket_CustomerId_CreatedAt",
                schema: "after_sale",
                table: "RepairTicket",
                columns: new[] { "CustomerId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RepairTicketItem_OrderId",
                schema: "after_sale",
                table: "RepairTicketItem",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_RepairTicketItem_RepairTicketId_ProductId_SerialNumber",
                schema: "after_sale",
                table: "RepairTicketItem",
                columns: new[] { "RepairTicketId", "ProductId", "SerialNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_RepairTicketItem_ActiveSerial",
                schema: "after_sale",
                table: "RepairTicketItem",
                columns: new[] { "ProductId", "SerialNumber" },
                unique: true,
                filter: "\"Status\" IN ('CHECKING', 'IN_PROGRESS', 'READY_FOR_PICKUP')");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnTicket_CustomerId_CreatedAt",
                schema: "after_sale",
                table: "ReturnTicket",
                columns: new[] { "CustomerId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ReturnTicket_OrderId",
                schema: "after_sale",
                table: "ReturnTicket",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnTicketItem_ReturnTicketId_ProductId_SerialNumber",
                schema: "after_sale",
                table: "ReturnTicketItem",
                columns: new[] { "ReturnTicketId", "ProductId", "SerialNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RepairTicketItem",
                schema: "after_sale");

            migrationBuilder.DropTable(
                name: "ReturnTicketItem",
                schema: "after_sale");

            migrationBuilder.DropTable(
                name: "RepairTicket",
                schema: "after_sale");

            migrationBuilder.DropTable(
                name: "ReturnTicket",
                schema: "after_sale");

            migrationBuilder.CreateTable(
                name: "RepairRequest",
                schema: "after_sale",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProblemDescription = table.Column<string>(type: "text", nullable: true),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReceivedDeviceAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SerialNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, defaultValue: "PENDING")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RepairRequest", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ReturnRequestReason",
                schema: "after_sale",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReturnRequestReason", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ReturnResultProductUnit",
                schema: "after_sale",
                columns: table => new
                {
                    ReturnResultId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    SerialNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    IsApproved = table.Column<bool>(type: "boolean", nullable: false),
                    ResultCheckingDescription = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReturnResultProductUnit", x => new { x.ReturnResultId, x.ProductId, x.SerialNumber });
                });

            migrationBuilder.CreateTable(
                name: "RepairResult",
                schema: "after_sale",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CheckingResult = table.Column<string>(type: "text", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ProcessingLocation = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    RepairType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, defaultValue: "REPAIR"),
                    ReturnedToStoreAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SolutionDescription = table.Column<string>(type: "text", nullable: true),
                    TotalAmount = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    TransferredToManufactureAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RepairResult", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RepairResult_RepairRequest_Id",
                        column: x => x.Id,
                        principalSchema: "after_sale",
                        principalTable: "RepairRequest",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReturnRequest",
                schema: "after_sale",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReasonId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    ReasonDescription = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReturnRequest", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReturnRequest_ReturnRequestReason_ReasonId",
                        column: x => x.ReasonId,
                        principalSchema: "after_sale",
                        principalTable: "ReturnRequestReason",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReturnRequestImage",
                schema: "after_sale",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReturnRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    ImageUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReturnRequestImage", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReturnRequestImage_ReturnRequest_ReturnRequestId",
                        column: x => x.ReturnRequestId,
                        principalSchema: "after_sale",
                        principalTable: "ReturnRequest",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReturnResult",
                schema: "after_sale",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApprovedQuantity = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    ResultCheckingDescription = table.Column<string>(type: "text", nullable: true),
                    TotalRefundAmount = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReturnResult", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReturnResult_ReturnRequest_Id",
                        column: x => x.Id,
                        principalSchema: "after_sale",
                        principalTable: "ReturnRequest",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReturnRequest_ReasonId",
                schema: "after_sale",
                table: "ReturnRequest",
                column: "ReasonId");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnRequestImage_ReturnRequestId",
                schema: "after_sale",
                table: "ReturnRequestImage",
                column: "ReturnRequestId");
        }
    }
}
