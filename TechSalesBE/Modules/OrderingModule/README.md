# Ordering — phạm vi người 2

Module dùng một project Clean Architecture; entity tách khỏi DbModel. Mỗi use case có UCInput, UCOutput, UCHandler và UCInput_Validator. Controller lấy khách từ JWT, gửi qua MediatR/validation pipeline và trả envelope của CommonModule.

## API

| Method | Đường dẫn | Quyền |
|---|---|---|
| POST | `/api/orders/checkout/preview` | Đã đăng nhập |
| POST | `/api/orders` | Đã đăng nhập |
| GET | `/api/orders/my` | Đơn của actor từ JWT |
| GET | `/api/orders/my/{orderId}` | Đơn của actor từ JWT |
| GET | `/api/orders/management` | Staff, Business Admin, Technical Admin |
| GET | `/api/orders/management/{orderId}` | Staff, Business Admin, Technical Admin |

Checkout nhận `items: [{ productId, quantity }]`, `addressId`, `voucherCode` tùy chọn. Không nhận tổng tiền, trạng thái, thời gian hoặc khách hàng do client quyết định. Create tính lại giá hiện tại, lưu snapshot và tạo đơn PENDING; không gán serial hoặc tạo Payment.

Danh sách khách hỗ trợ `status`, `pageNumber`, `pageSize`. Danh sách quản lý thêm `orderId`, `customerId`, `from`, `to`. Lọc trước count/phân trang, sắp CreatedAt rồi Id giảm dần. Danh sách không trả serial. Chi tiết khách chỉ trả serial khi SHIPPING/DELIVERED; chi tiết quản lý trả serial đã gán ở mọi trạng thái, chưa gán trả `[]`.

## Contract cung cấp

- `IOrderReviewEligibility.CheckAsync(customerId, productId, ct)`: trả NoMatchingOrder / NotDelivered / Eligible. Chỉ xét đơn của đúng khách; không trả đơn/serial. CustomerId phải xuất phát từ danh tính tin cậy ở bên gọi.
- `IOrderPaymentQuery.CheckAsync(orderId, customerId, ct)`: trả NotFound / NotOwned / Found. Chỉ Found có snapshot chủ sở hữu, tổng tiền và trạng thái contract riêng; không có serial.

Provider dùng dữ liệu Ordering thật. Người phụ trách Review/Payment sở hữu port/adapter bên gọi; các adapter Payment hiện hữu không bị thay đổi trong phần này.

## Repository, khóa và phối hợp người 3

`IOrderRepository` cung cấp GetByIdAsync, GetByIdForUpdateAsync, GetItemsByOrderIdAsync, GetPageAsync, AddAsync, UpdateAsync và SaveChangesAsync.

- GetByIdForUpdateAsync yêu cầu transaction đang mở và dùng PostgreSQL `FOR UPDATE`. Đọc mặt hàng/serial sau khi đã lấy khóa.
- UpdateAsync yêu cầu đã khóa đúng đơn trong **cùng transaction**; chỉ ghi Status/UpdatedAt. Giá mua, tiền và snapshot lịch sử được giữ nguyên. Người 3 triển khai hành vi chuyển trạng thái và ghi OrderItemUnit.
- AddAsync/UpdateAsync không tự commit. IExecuteAtomically dùng cùng scoped OrderingDbContext, flush và commit một lần ở cuối; rollback không che lỗi gốc và xóa tracking của thao tác thất bại.
- Khóa Order bảo vệ cạnh tranh trên cùng đơn. Unique serial ở DB bảo vệ việc gán cùng thiết bị cho các đơn khác nhau.

Migration mới bổ sung IsActive ở storage model OrderItemUnit và unique `(ProductId, SerialNumber)` **chỉ với bản ghi còn hiệu lực**. PostgreSQL trigger lấy hiệu lực từ Order.Status: CANCELLED không còn hiệu lực. Trigger khóa đơn khi ghi unit và đồng bộ hiệu lực khi trạng thái đơn đổi; không dựa vào cờ do caller tự gửi. Nhờ vậy lịch sử đơn hủy được giữ và serial có thể gán cho đơn khác.

Migration backfill theo trạng thái hiện tại và dừng với lỗi rõ ràng nếu có serial trùng giữa các đơn còn hiệu lực. Không tự xóa dữ liệu hoặc áp migration vào DB dùng chung. Chỉ có một bộ migration/ModelSnapshot Ordering để người 2 ghép thay đổi của cả hai người.

## Adapter mock và side effect

Các adapter Ordering mới nằm ở WebAPI/Integration, dữ liệu ảo nằm trong OrderingCheckoutMockData. Không thay các adapter thật hiện hữu. Các bộ port thuộc module gọi; module nghiệp vụ không reference nhau.

| Dữ liệu mock | Giá trị |
|---|---|
| CustomerId | `20000000-0000-0000-0000-000000000001` |
| Khách khác | `20000000-0000-0000-0000-000000000002` |
| Sản phẩm 100.000 | `21000000-0000-0000-0000-000000000001` |
| Sản phẩm 250.000 | `21000000-0000-0000-0000-000000000002` |
| Sản phẩm ngừng bán | `21000000-0000-0000-0000-000000000003` |
| Sản phẩm chưa có giá | `21000000-0000-0000-0000-000000000004` |
| Địa chỉ của khách mẫu, phí 30.000 | `22000000-0000-0000-0000-000000000001` |
| Địa chỉ của khách khác | `22000000-0000-0000-0000-000000000002` |

Voucher: SAVE10 hợp lệ, SHIP50 giảm phí giao hàng; INACTIVE, EXPIRED, EXHAUSTED, MINIMUM mô phỏng vi phạm điều kiện; FAIL_USE mô phỏng lỗi dùng voucher. Test có thể đổi collection/failure flags để mô phỏng giá mới, hết kho, lỗi lưu đơn, lỗi giải phóng/hoàn lượt hoặc lỗi cập nhật giỏ. Collection và thay đổi số lượng/lượt trong adapter được bảo vệ bằng khóa chung.

Preview không giữ kho, dùng voucher, tạo đơn hoặc xóa giỏ. Create giữ số lượng qua bộ Inventory dùng chung, dùng voucher nếu có, rồi lưu đơn trong transaction cục bộ. Khi tạo thất bại, không gọi xóa giỏ; phần bù mock giải phóng kho/hoàn lượt theo OrderId và giữ nguyên lỗi gốc nếu bù cũng thất bại.

Sau khi commit, giỏ chỉ bị trừ đúng mặt hàng/số lượng đã mua. Nếu cập nhật giỏ thất bại, response vẫn xác nhận đơn đã tồn tại (`201`, `CartUpdated=false`, Warning tiếng Việt); không giả vờ tạo đơn thất bại hoặc hoàn kho cho đơn đã commit.

Transaction Ordering không bao phủ Inventory/Promotion/Cart. Tuần sau cần nối contract provider thật, kiểm chứng cạnh tranh, outcome khi commit không rõ, compensation/retry và trường hợp tiến trình dừng. Chưa có idempotency key tạo đơn, outbox, gateway, callback hoặc hoàn tiền.

## Kiểm tra

Cần .NET SDK 10. Chạy `dotnet test TechSalesBE/Tests/ModuleContracts.Tests/ModuleContracts.Tests.csproj`. Nếu host đang chạy và khóa DLL, dùng `-p:BaseOutputPath=bin/OrderWorkValidation/` để build ra thư mục riêng.

Các test thường dùng SQLite trong bộ nhớ, fake provider và TestServer để kiểm tra pipeline/HTTP, tính tiền, snapshot, ownership, phân trang, serial, điều phối side effect và rollback. SQLite không mô phỏng khóa dòng hoặc trigger PostgreSQL.

Test PostgreSQL riêng chỉ bật khi đặt `ORDERING_TEST_POSTGRES` trỏ đến server thử nghiệm có quyền tạo database. Fixture tạo database `ordering_test_<guid>` riêng, migrate và xóa đúng database đó khi kết thúc; không migrate lên database cấu hình trong ứng dụng. Khi không có cấu hình này, các test PostgreSQL được đánh dấu bỏ qua; không coi kết quả SQLite là bằng chứng tích hợp PostgreSQL hoặc provider thật.
