using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderingModule.Migrations
{
    /// <inheritdoc />
    public partial class AddActiveOrderSerialUniqueness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Keep the backfill and active index consistent with Order status during this migration.
            migrationBuilder.Sql("""
                LOCK TABLE ordering."Order" IN SHARE ROW EXCLUSIVE MODE;
                """);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                schema: "ordering",
                table: "OrderItemUnit",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.Sql("""
                UPDATE ordering."OrderItemUnit" AS unit
                SET "IsActive" = (parent."Status" <> 'CANCELLED')
                FROM ordering."Order" AS parent
                WHERE parent."Id" = unit."OrderId";

                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM ordering."OrderItemUnit"
                        WHERE "IsActive"
                        GROUP BY "ProductId", "SerialNumber"
                        HAVING COUNT(*) > 1
                    ) THEN
                        RAISE EXCEPTION 'Có serial đang được gán cho nhiều đơn còn hiệu lực. Cần đối soát dữ liệu trước khi áp dụng migration; không tự xóa lịch sử.'
                            USING ERRCODE = '23505';
                    END IF;
                END;
                $$;
                """);

            migrationBuilder.CreateIndex(
                name: "UX_OrderItemUnit_Active_ProductId_SerialNumber",
                schema: "ordering",
                table: "OrderItemUnit",
                columns: new[] { "ProductId", "SerialNumber" },
                unique: true,
                filter: "\"IsActive\"");

            migrationBuilder.Sql("""
                CREATE FUNCTION ordering."SetOrderItemUnitActive"()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $$
                DECLARE
                    parent_status text;
                BEGIN
                    -- Serial writes and Order cancellation synchronize on the same parent row.
                    SELECT "Status" INTO parent_status
                    FROM ordering."Order"
                    WHERE "Id" = NEW."OrderId"
                    FOR UPDATE;

                    IF NOT FOUND THEN
                        RAISE EXCEPTION 'Đơn hàng của serial không tồn tại.' USING ERRCODE = '23503';
                    END IF;

                    NEW."IsActive" := parent_status <> 'CANCELLED';
                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER "TR_OrderItemUnit_SetActive"
                BEFORE INSERT OR UPDATE ON ordering."OrderItemUnit"
                FOR EACH ROW EXECUTE FUNCTION ordering."SetOrderItemUnitActive"();

                CREATE FUNCTION ordering."SyncOrderSerialActive"()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $$
                BEGIN
                    UPDATE ordering."OrderItemUnit"
                    SET "IsActive" = (NEW."Status" <> 'CANCELLED')
                    WHERE "OrderId" = NEW."Id"
                        AND "IsActive" IS DISTINCT FROM (NEW."Status" <> 'CANCELLED');
                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER "TR_Order_SyncSerialActive"
                AFTER UPDATE OF "Status" ON ordering."Order"
                FOR EACH ROW
                WHEN (OLD."Status" IS DISTINCT FROM NEW."Status")
                EXECUTE FUNCTION ordering."SyncOrderSerialActive"();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER "TR_Order_SyncSerialActive" ON ordering."Order";
                DROP TRIGGER "TR_OrderItemUnit_SetActive" ON ordering."OrderItemUnit";
                DROP FUNCTION ordering."SyncOrderSerialActive"();
                DROP FUNCTION ordering."SetOrderItemUnitActive"();
                """);

            migrationBuilder.DropIndex(
                name: "UX_OrderItemUnit_Active_ProductId_SerialNumber",
                schema: "ordering",
                table: "OrderItemUnit");

            migrationBuilder.DropColumn(
                name: "IsActive",
                schema: "ordering",
                table: "OrderItemUnit");
        }
    }
}
