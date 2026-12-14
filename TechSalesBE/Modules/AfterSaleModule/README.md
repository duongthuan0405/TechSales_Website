# AfterSale — Return, phần 2: tra cứu serial

## API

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
