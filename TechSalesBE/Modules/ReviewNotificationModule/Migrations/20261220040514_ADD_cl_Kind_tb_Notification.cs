using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReviewNotificationModule.Migrations
{
    /// <inheritdoc />
    public partial class ADD_cl_Kind_tb_Notification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Kind",
                schema: "review_notification",
                table: "Notification",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notification_UserId_CreatedAt",
                schema: "review_notification",
                table: "Notification",
                columns: new[] { "UserId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Notification_UserId_CreatedAt",
                schema: "review_notification",
                table: "Notification");

            migrationBuilder.DropColumn(
                name: "Kind",
                schema: "review_notification",
                table: "Notification");
        }
    }
}
