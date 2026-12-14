# AfterSale — Return

## Tra cứu serial (phần 2)

`GET /api/after-sale/serials/lookup?serialNumber=SERIAL-001&productId=<optional UUID>`

Yêu cầu JWT với role Staff, Business Admin hoặc Technical Admin. Customer không được tra
chủ hàng qua API này. Serial được trim, phân biệt hoa/thường như Inventory và đối chiếu chính xác;
productId giúp phân biệt các sản phẩm có cùng chuỗi serial.

Response dùng envelope chung, `data.items` là danh sách ứng viên gồm ProductId, SerialNumber,
OrderId/CustomerId/OrderStatus (nullable nếu chưa có đơn), CanReturn, CanRepair, BlockingCode,
BlockingReason và HoldingTickets. Không có dữ liệu khớp trả danh sách rỗng.

CanReturn/CanRepair chỉ là điều kiện hệ thống; nhân viên vẫn kiểm tra chính sách và người mang hàng.
Lookup không quyết định bảo hành, không giữ serial, không thay đổi kho hoặc tạo giao dịch tiền.

## Ranh giới dữ liệu

- AfterSale sở hữu port IAfterSaleOrders và IAfterSaleInventory.
- Ordering cung cấp IOrderSerialSales, trả toàn bộ lịch sử serial cùng thời điểm tạo đơn và trạng thái.
- Inventory cung cấp ISerialUnitQuery, trả thiết bị khớp và trạng thái hiện tại.
- Adapter AfterSaleOrdersAdapter/AfterSaleInventoryAdapter tại WebAPI nối các port với contract.
- AfterSaleSerialHistoryRepository chỉ đọc các bảng Return/Repair của AfterSale.

Mỗi truy vấn provider và lookup có đủ UCInput, UCOutput, UCHandler, UCInput_Validator.
Runtime dùng adapter thật, không đăng ký dữ liệu mock.

## Quy tắc

Lần bán hiện tại được chọn theo CreatedAt của đơn giảm dần, OrderId giảm dần khi hòa.
Không lọc đơn đã giao trước khi chọn, nên đơn bán lại chưa giao không mở quyền cho chủ cũ.
Lịch sử Return được xét theo đúng OrderId của lần bán đó; hàng đã nhận trả ở đơn cũ không
chặn chủ mới sau khi bán lại và giao hàng.

Return còn giữ hàng đến khi ghi nhận xử lý kho (ACCEPTED) hoặc thực trả khách (PENDING/REJECTED).
Repair chưa có DeliveredToCustomerAt vẫn giữ hàng, kể cả CANCELLED hoặc COMPLETED.
Return ACCEPTED đã xử lý kho ở lần bán hiện tại được đánh dấu đã trả, không tiếp nhận lại.
Đơn phải DELIVERED, Inventory phải còn SOLD và không có phiếu giữ hàng mới đủ điều kiện.

Lookup là snapshot chỉ đọc. Khi tạo phiếu ở phần tiếp theo phải khóa và tra lại;
không được tin kết quả lookup cũ do FE gửi. Phần này không tạo/áp migration và không sửa
vòng đời hoặc lịch sử serial của Ordering/Inventory.

## Kiểm tra

```powershell
dotnet test TechSalesBE/Tests/ModuleContracts.Tests/ModuleContracts.Tests.csproj --filter "FullyQualifiedName~AfterSaleSerial"
```

Test dùng ba SQLite tạm, contract/adapter thật và xác thực giả lập chỉ trong test;
không kết nối DB nghiệp vụ. Kiểm tra SQLite không thay thế kiểm tra khóa/trigger PostgreSQL
khi triển khai thao tác ghi ở các phần sau.

## Tạo và xem phiếu (phần 3)

| HTTP | Route | Quyền |
|---|---|---|
| POST | `/api/after-sale/returns` | Staff, Business Admin, Technical Admin |
| GET | `/api/after-sale/returns/management` | Staff, Business Admin, Technical Admin |
| GET | `/api/after-sale/returns/management/{ticketId}` | Staff, Business Admin, Technical Admin |
| GET | `/api/after-sale/returns/my` | Đã đăng nhập, chỉ phiếu của actor |
| GET | `/api/after-sale/returns/my/{ticketId}` | Đã đăng nhập, chỉ phiếu của actor |

Ví dụ body tạo phiếu:

```json
{
  "reasonDescription": "Máy không hoạt động",
  "contactName": "Người mang hàng",
  "contactPhone": "0901234567",
  "contactNote": "Gọi trước khi xử lý",
  "items": [
    { "productId": "00000000-0000-0000-0000-000000000001", "serialNumber": "SERIAL-001" }
  ]
}
```

ProductId/serial trong ví dụ cần thay bằng chiếc đã mua thực tế. Không nhận OrderId, CustomerId,
CreatedBy, Status, giá hoặc mốc thời gian do client quyết định. Backend tra lại từng chiếc;
tất cả phải thuộc cùng một đơn DELIVERED, cùng chủ, còn SOLD và không được phiếu khác giữ.
Khác đơn dù cùng chủ vẫn phải tách phiếu. Người liên hệ không làm thay đổi chủ hàng.

Tạo thành công trả 201 và Location tới API chi tiết quản lý. Phiếu CHECKING, items PENDING;
RefundAmount/StockDisposition và mốc xử lý còn null. Tiếp nhận không tăng kho, không tạo Refund.
Một chiếc lỗi hoặc ghi DB thất bại thì không lưu một phần header/items.

Danh sách nhận pageNumber/pageSize (mặc định 1/20, tối đa 100 dòng), status, orderId,
customerId (chỉ quản lý), contactPhone (tìm chuỗi con), from/to theo CreatedAt (bao gồm hai biên).
Lọc trước count/phân trang, sắp CreatedAt giảm dần rồi Id giảm dần. Chi tiết đọc đầy đủ items;
ApprovedRefundAmount là tiền được duyệt theo hàng, null nghĩa chưa chốt, không phải đã hoàn tiền.
API my luôn lấy phạm vi CustomerId từ token, bỏ qua customerId/isManagement gửi lên.
Phiếu người khác và phiếu không tồn tại cùng trả 404; các API xem không cho cache dữ liệu riêng tư.

### Transaction và phối hợp Repair

IAfterSaleIntakeTransaction mở transaction ReadCommitted tại AfterSale, lấy advisory lock PostgreSQL
theo ProductId + serial đã trim, tra lại lookup sau khi giữ khóa và giữ khóa đến commit/rollback.
Lock ID dùng SHA-256 ổn định, lấy 64 bit và sắp thứ tự lock thực tế để tránh đảo thứ tự giữa các request.
Repair intake sau này phải dùng cùng service/quy tắc khóa; kiểm tra trước ghi mà không cùng khóa
không đủ bảo vệ Return/Repair nhận trùng. Không có transaction phân tán sang Order hoặc Inventory.
Thay đổi header và items chỉ SaveChanges/commit một lần; rollback dùng token độc lập và xóa tracking lỗi.

### Kiểm tra phần 3

```powershell
dotnet test TechSalesBE/Tests/ModuleContracts.Tests/ModuleContracts.Tests.csproj --filter "FullyQualifiedName~ReturnTicket|FullyQualifiedName~ReturnIntakePostgres"
```

HTTP test dùng database SQLite tạm, contract/adapter thật và transaction SQLite riêng chỉ trong test.
Có test lỗi xảy ra sau khi SQL đã ghi header/items để kiểm tra rollback. SQLite test không chứng minh
semantics advisory lock PostgreSQL. Runtime từ chối dùng transaction tiếp nhận này với provider khác PostgreSQL.

ReturnIntakePostgresTests dùng TECHSALES_TEST_POSTGRES, yêu cầu PostgreSQL **test** có quyền CREATE DATABASE.
Mỗi test tạo database `aftersale_test_<guid>` riêng, kiểm tra chờ khóa/gọi đồng thời, rollback và hủy chờ;
cleanup chỉ xóa database do test đó tạo. Không cấu hình biến này thì các test PostgreSQL được bỏ qua rõ ràng.
Không tự tạo/áp migration hoặc thay đổi schema nghiệp vụ trong phần 3. Mapping dấu vết hủy và thao tác
kiểm tra/kho/bàn giao/hoàn tất sẽ được bổ sung ở các phần tiếp theo.
