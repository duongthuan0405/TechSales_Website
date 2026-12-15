using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReviewNotificationModule.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueReviewPerUserAndProduct : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1
                        FROM review_notification."Review"
                        GROUP BY "UserId", "ProductId"
                        HAVING COUNT(*) > 1
                    ) THEN
                        RAISE EXCEPTION 'Duplicate review user/product pairs exist. Resolve them before applying the unique index.';
                    END IF;
                END
                $$;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Review_UserId_ProductId",
                schema: "review_notification",
                table: "Review",
                columns: new[] { "UserId", "ProductId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Review_UserId_ProductId",
                schema: "review_notification",
                table: "Review");
        }
    }
}
