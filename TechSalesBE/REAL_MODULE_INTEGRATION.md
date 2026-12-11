# Giao tiếp liên module bằng dữ liệu thật

## Các luồng runtime

Các adapter trong `TechSalesBE.WebAPI/Integration` hiện gọi contract provider; không đọc bộ dữ liệu mẫu hoặc fixture cấu hình. DI đăng ký adapter thật ở mọi môi trường. Mock cũ phục vụ kiểm thử đã chuyển sang project test, không đăng ký trong WebAPI runtime.

| Caller | Provider contract |
|---|---|
| Order đọc sản phẩm | CatalogModule.Contracts.IProductCatalog, tái sử dụng |
| Order lấy địa chỉ và phí | ShippingModule.Contracts.IShippingCheckout |
| Order dùng/hoàn voucher | PromotionModule.Contracts.IOrderVouchers |
| Order xóa lượng hàng đã mua trong giỏ | CartModule.Contracts.IPurchasedCartItems |
| Order giữ hàng/gán serial/xuất/giải phóng | InventoryModule.Contracts.IOrderInventory |
| Order đọc phương thức/trạng thái thanh toán | PaymentRefundModule.Contracts.IOrderPaymentStatus |
| Review kiểm tra đã nhận sản phẩm | OrderingModule.Contracts.IOrderReviewEligibility, tái sử dụng |
| Review đọc tên/avatar | AuthModule.Contracts.IUserProfiles |
| Payment kiểm tra sở hữu/số tiền Order | OrderingModule.Contracts.IOrderPaymentQuery |
| Payment kiểm tra sở hữu/số tiền sửa chữa | AfterSaleModule.Contracts.IRepairPaymentQuery |

Contract nằm trong provider; module chỉ map/ghi database của mình. Adapter chỉ chuyển đổi dữ liệu và gọi contract, không giữ rule nghiệp vụ hoặc truy cập DbContext khác.

## Schema cần nâng cấp trước khi dùng thao tác ghi

Hai migration dưới đây đã được xác nhận có trong lịch sử database cấu hình ngày 08/12/2026. Môi trường mới vẫn cần áp dụng trước khi dùng thao tác ghi:

- Inventory: `AddOrderReservations`, tạo `inventory.OrderReservation` theo OrderId + ProductId. Lưu số lượng giữ, trạng thái RESERVED/RELEASED/SOLD và danh sách serial đã cấp.
- Promotion: `TrackOrderVoucherUsage`, lưu metadata và cờ Restored trên OrderVoucher, thêm unique OrderId để một đơn chỉ sử dụng một voucher theo luồng checkout hiện tại.

Sau khi kiểm tra đúng database/cấu hình, chạy từng context từ thư mục `TechSalesBE`:

```powershell
dotnet ef database update --project Modules/InventoryModule --context InventoryDbContext -- --environment Development
dotnet ef database update --project Modules/PromotionModule --context PromotionDbContext -- --environment Development
```

Các context khác cũng phải có schema hiện hành. Runtime không tự migrate. Không chạy update vào môi trường khác khi chưa kiểm tra cấu hình. Nếu dữ liệu cũ có nhiều OrderVoucher cho cùng OrderId, unique index sẽ từ chối migration; phải rà dữ liệu trước, không tự xóa lịch sử.

Đơn đã tạo bằng mock không có reservation Inventory thật. Không tự backfill hoặc suy ra hàng đã giữ cho các đơn đó; dùng dữ liệu kiểm thử mới hoặc xử lý chuyển đổi có chủ đích trước khi duyệt/hủy đơn cũ.

## Quy tắc thao tác thật

- Tạo đơn: giữ số lượng bằng Inventory.Reserve, chưa chọn serial; voucher được kiểm tra lại dưới khóa trước tăng lượt dùng. Lưu Order trong transaction riêng. Lỗi có bước bù giải phóng hàng/hoàn voucher như CreateOrder hiện có.
- Duyệt: nhân viên gửi rõ ProductId/SerialNumber cho từng chiếc. Inventory.Allocate kiểm tra và giữ đúng bộ serial đó, không tự chọn hoặc thay serial khác. Serial phải tồn tại, đúng sản phẩm, đủ số lượng, không trùng và còn IN_STOCK; chuyển RESERVED và lưu theo đơn. Gọi lại cùng đơn/bộ serial không cấp thêm; bộ khác bị từ chối. Online chỉ duyệt khi có payment SUCCESS; CASH vẫn được duyệt khi chưa trả. Không có payment/phương thức hợp lệ thì không duyệt. UC tạo Order nay gọi contract ghi của Payment để tạo Payment ban đầu; contract đọc vẫn không tự tạo Payment.
- Giao: MarkUnitsSoldAsync đã nhận thêm OrderId để provider xác minh đúng reservation và tập serial. Chuyển đơn vị sang SOLD và giảm ReservedQuantity đúng một lần; retry với cùng đơn/serial không trừ lần nữa.
- Hủy: chỉ release reservation chưa bán; trả lượng giữ về khả dụng và trả serial RESERVED về IN_STOCK. RELEASED là dấu vết để gọi lặp không cộng kho lần hai. Voucher.Restore giữ dấu Restored để không hoàn lượt hai lần.
- Giỏ: chỉ trừ số lượng đã mua của đúng khách, xóa dòng khi hết, giữ sản phẩm khác. Contract này không cung cấp bảo đảm idempotency theo OrderId; không tự retry thao tác trừ giỏ sau timeout chưa rõ kết quả. CreateOrder trả cảnh báo riêng nếu đơn đã lưu nhưng cập nhật giỏ lỗi.
- Voucher hiện chỉ có FIXED/PERCENT trên tiền hàng; adapter chuyển PERCENT thành PERCENTAGE của Order. Không giả lập voucher phí ship hay mức giảm tối đa khi schema provider chưa có. Thời gian/giới hạn sử dụng null được diễn giải là không giới hạn, nhưng vẫn giới hạn bộ đếm int.
- Shipping chỉ trả địa chỉ active thuộc khách và phí tỉnh thật. Thiếu phí trả lỗi, không mặc định 0. Snapshot hiện là địa chỉ hành chính/detail; không tự bịa tên hoặc số điện thoại người nhận.
- Payment dùng TotalAmount Order thật; Order CANCELLED hoặc không có số tiền hợp lệ bị từ chối. Sửa chữa lấy TotalAmount từ RepairResult thật; thiếu kết quả/số tiền hợp lệ bị từ chối thay vì dùng số tiền mẫu. Contract đọc không thay thế vòng đời AfterSale chưa triển khai.

## Tính nhất quán và giới hạn

Inventory dùng transaction PostgreSQL, khóa theo OrderId và khóa stock theo thứ tự ProductId. Promotion khóa theo OrderId và row voucher để chống vượt lượt khi nhiều đơn tranh lượt cuối. Không có distributed transaction giữa các context.

Retry thao tác cùng OrderId có thể hoàn tất bước Order sau khi provider đã commit; nhưng process crash giữa các module vẫn cần đối soát. Chưa có durable outbox/coordinator tự khôi phục sau crash. Hoàn tiền, thanh toán gateway thật, migration vào DB thật và sửa FE không được tự chạy bởi thay đổi này.

## API duyệt với serial nhân viên nhập

```http
POST /api/orders/management/{orderId}/approve
Authorization: Bearer <token có role Staff/Business Admin/Technical Admin>
Content-Type: application/json
```

```json
{
  "units": [
    { "productId": "11111111-1111-4111-8111-111111111111", "serialNumber": "SERIAL-NHAP-TAY-001" },
    { "productId": "11111111-1111-4111-8111-111111111111", "serialNumber": "SERIAL-NHAP-TAY-002" }
  ]
}
```

Mỗi chiếc tương ứng một dòng trong units; số lượng theo mỗi ProductId phải bằng số lượng mặt hàng trong đơn. ProductId/serial trong ví dụ là minh họa, phải thay bằng dữ liệu thật. Không có units hoặc rỗng trả lỗi, không có chế độ duyệt tự lấy serial.

FE có thể hỗ trợ điền form bằng API kho hiện có:

```http
GET /api/inventory/units?productId={productId}&status=IN_STOCK&keyword={tuKhoaSerial}&pageNumber=1&pageSize=20
```

API này phân trang và chỉ đọc, dành cho cùng các role quản lý kho. Chọn từ danh sách trên FE chỉ điền serial vào payload; nhân viên vẫn gửi cùng mẫu POST như nhập tay. Đọc/chọn trên FE không giữ hàng/serial. Nếu serial đã bị một đơn khác lấy trước khi POST duyệt, BE từ chối, không tự lấy serial thay thế. Đổi cách nhập không thay đổi rule online đã thanh toán và số lượng đã giữ khi tạo đơn.

### Gợi ý đúng số lượng theo đơn, không phân trang

```http
GET /api/orders/management/{orderId}/serial-suggestions
Authorization: Bearer <token có role quản lý đơn>
```

Không cần body, không nhận số lượng hay tham số phân trang. Chỉ dành cho đơn PENDING. Server đọc OrderItem để lấy đúng số lượng từng sản phẩm, qua port gọi contract Inventory lấy các serial IN_STOCK theo thứ tự SerialNumber. Nếu một sản phẩm thiếu serial thì trả lỗi nghiệp vụ 422, không trả bộ gợi ý thiếu số lượng.

Ví dụ đơn mua 2 chiếc cùng sản phẩm:

```json
{
  "success": true,
  "message": "Lấy gợi ý serial theo số lượng đơn hàng thành công.",
  "data": {
    "orderId": "22222222-2222-4222-8222-222222222222",
    "units": [
      { "productId": "11111111-1111-4111-8111-111111111111", "serialNumber": "SERIAL-001" },
      { "productId": "11111111-1111-4111-8111-111111111111", "serialNumber": "SERIAL-002" }
    ]
  }
}
```

FE lấy data.units điền form và gửi lại qua POST approve khi nhân viên xác nhận; vẫn có thể nhập serial khác hợp lệ. GET chỉ gợi ý, không tạo OrderItemUnit, không đổi Order.Status/ProductUnit.Status, không ghi reservation. Danh sách có thể hết khả dụng do đơn khác gán trước; POST approve luôn kiểm tra lại. Không có migration mới cho endpoint đọc này.

Không có thay đổi schema hoặc migration mới cho cơ chế nhập serial này. Luồng duyệt HTTP đã bổ sung; phần UI chọn/nhập thuộc công việc FE.

## API chuyển trạng thái giao hàng

| API (POST, không cần body) | Trạng thái Order trước → sau | Tác động kho |
|---|---|---|
| `/api/orders/management/{orderId}/ship` | APPROVED → SHIPPING | Dùng serial đã gán, ghi nhận SOLD qua Inventory, giảm số lượng đang giữ đúng một lần |
| `/api/orders/management/{orderId}/deliver` | SHIPPING → DELIVERED | Không xuất/trừ kho thêm |

Cả hai dành cho Staff, Business Admin, Technical Admin, trả data gồm orderId/status. Không bỏ bước, không gửi status tùy ý từ client. Ship phải có đủ serial đã duyệt. Request lặp ở đúng trạng thái đích trả thành công, không lặp side effect; đơn ở trạng thái khác vẫn phải tuân thủ rule chuyển trạng thái. Chưa đăng nhập trả 401, Customer trả 403, không có đơn trả 404, sai trạng thái/thiếu serial trả lỗi nghiệp vụ 422.

## Tạo Order kèm Payment ban đầu

`POST /api/orders` bổ sung trường bắt buộc `transactionMethodId` (GUID từ danh sách phương thức). Preview dùng chung DTO nhưng không bắt buộc chọn phương thức và không tạo Payment.

```json
{
  "items": [{"productId": "11111111-1111-4111-8111-111111111111", "quantity": 1}],
  "addressId": "22222222-2222-4222-8222-222222222222",
  "voucherCode": null,
  "transactionMethodId": "33333333-3333-4333-8333-333333333333"
}
```

Luồng: kiểm tra phương thức có tồn tại/được hỗ trợ → tính lại quote → giữ kho, ghi voucher, commit Order → tạo Payment PENDING cho cùng Order và phương thức → cập nhật giỏ. Order dùng port `IOrderingPaymentCreation`; `OrderingPaymentCreationAdapter` tại Host gọi `IPaymentCreateContract` sẵn có. Contract bổ sung `EnsureTransactionMethodAvailableAsync`, tái sử dụng UC đọc phương thức để kiểm tra trước khi thay đổi kho/đơn. Payment tự kiểm tra lại quyền sở hữu và đọc tổng tiền thật của Order đã commit, không nhận số tiền từ FE/Order adapter.

Response tạo đơn thêm `transactionMethodId`, `paymentId`, `paymentInitialized`, `paymentWarning`. CASH và VNPay đều có Payment ban đầu PENDING; chưa gọi gateway, chưa có PaymentUrl. Với VNPay, FE gọi checkout/by-ref để tạo URL sau khi đặt đơn; CASH không gọi checkout.

Nếu Order đã commit nhưng chưa xác nhận được kết quả tạo Payment: vẫn trả 201 kèm OrderId, `paymentInitialized=false`, `paymentId=null`, `paymentWarning` và message hướng dẫn kiểm tra thanh toán. Không rollback Order, không giải phóng hàng/voucher của đơn đã lưu. Payment có thể đã commit trước khi phản hồi lỗi: FE phải GET Payment theo Type/RefId trước, dùng Payment PENDING đã có; chỉ POST tạo Payment cho chính Order đó khi xác nhận chưa có. Không tự retry tạo Order. Cảnh báo giỏ hàng vẫn nằm ở `cartUpdated`/`warning`, độc lập cảnh báo Payment.

Không có transaction chung Order–Payment hoặc bảo đảm tự phục hồi nếu tiến trình chết giữa hai lần commit. Không đổi schema hay thêm migration trong thay đổi này.

## Checkout theo mã đơn và loại đơn

```http
POST /api/payments/checkout/by-ref
Authorization: Bearer <access-token>
Content-Type: application/json

{"type":"ORDER","refId":"22222222-2222-4222-8222-222222222222"}
```

`type` nhận ORDER hoặc REPAIR, không phân biệt hoa/thường; `refId` là GUID của Order hoặc RepairRequest. Không nhận CustomerId hay số tiền từ client; actor lấy từ token.

UC `CheckoutPaymentByRef` gọi port `IPaymentReferenceQuery` qua `PaymentReferenceAdapter` tại Host, dùng contract Order/AfterSale thật để kiểm tra tồn tại và sở hữu. Không có đơn trả 404, khác chủ trả 403, Order đã CANCELLED hoặc chưa có số tiền dương hợp lệ trả 409. Repair cần có số tiền từ kết quả sửa chữa; contract AfterSale hiện chưa cung cấp trạng thái hủy nên chưa kiểm tra trạng thái hủy riêng cho Repair.

Sau kiểm tra đơn, BE chọn đúng Payment theo cả Type và RefId: có SUCCESS hoặc nhiều PENDING trả 409, không có PENDING trả 409 yêu cầu chọn phương thức/tạo Payment trước. Không tự chọn phương thức và không tự chọn bản ghi mới nhất. Số tiền Payment phải khớp số tiền đơn. CASH không có checkout URL nên trả lỗi ONLINE required, không tự đổi sang VNPay.

UC cũ `CheckoutPayment` và UC mới dùng chung `PaymentCheckoutService`: kiểm tra sở hữu, gọi strategy tạo URL hoặc query trạng thái URL đã có; nếu cổng xác nhận thất bại thì tạo Payment thay thế như luồng hiện tại. Response có `paymentId` và `paymentUrl`; FE luôn dùng PaymentId trả về. Các transaction chọn Payment và xử lý checkout chạy lần lượt, dùng cùng khóa reference, không lồng transaction. API checkout theo PaymentId vẫn giữ nguyên. Không thay đổi schema hay thêm migration.

## Payment PENDING có link hết hạn

`POST /api/payments/{paymentId}/checkout` không lưu hoặc dùng cột `PaymentUrlExpiresAt`. Mỗi lần checkout Payment PENDING đã có URL, BE truy vấn trực tiếp cổng trước:

`IPaymentGatewayStrategy` gồm cả `CheckoutAsync` và `QueryAsync`. Handler lấy strategy qua factory cho cả hai thao tác; `VnpayPaymentStrategy` triển khai tạo URL và QueryDr. Không còn interface/service truy vấn trạng thái riêng.

- VNPAY: QueryDr có response code `00`, trạng thái giao dịch `02` xác nhận thất bại; kiểm tra HMACSHA512, merchant, PaymentId, loại giao dịch và số tiền. Dùng `vnp_CreateDate` từ URL cũ làm `vnp_TransactionDate`, không lấy ngày tạo Payment thay thế.
- Đã thành công: ghi `SUCCESS` và trả conflict đã thanh toán, không tạo Payment mới.
- Cổng xác nhận vẫn chờ thanh toán: trả URL hiện tại, không tạo Payment mới. Nếu cổng chưa báo hết hạn thì BE chưa tự đánh dấu hết hạn.
- Không tìm thấy, timeout, không xác minh được: giữ `PENDING`, trả lỗi. QueryDr trả `91` chưa được tự giải phóng.
- Cổng xác nhận kết thúc thất bại: Payment cũ thành `FAILED` với FailureReason riêng cho phiên cần thay thế; tạo một Payment `PENDING` mới cùng đối tượng/phương thức, lấy lại số tiền thật qua port. Commit cả hai trước khi gọi tạo link mới. Đây không phải chức năng đổi phương thức hoặc hủy phiên đang hoạt động.

Response checkout vẫn có `paymentId` và `paymentUrl`; **FE phải sử dụng paymentId trả về**, vì có thể khác ID đã gửi. Retry ID hết hạn cũ dùng lại Payment đang chờ cùng phương thức, không tự tạo thêm. Nếu đang có nhiều PENDING hoặc đã đổi phương thức thì báo conflict. Khóa reference dùng chung với create/replace; sau query khóa lại dòng và ưu tiên trạng thái callback vừa ghi.

Chỉ hỗ trợ VNPay cho thanh toán ONLINE và CASH cho thanh toán tiền mặt. Đã bỏ MoMo: strategy, callback/return, use case IPN, polling worker và cấu hình mẫu. API liệt kê/chi tiết phương thức chỉ trả phương thức đang được hỗ trợ; create/replace/checkout từ chối mã MoMo cũ. Giữ lịch sử giao dịch trong DB, không tự đổi trạng thái hoặc xóa giao dịch cũ. VNPAY đối soát khi checkout; chưa có worker QueryDr nền.

Không thay đổi schema và không cần migration cho tính năng này. Migration thêm `PaymentUrlExpiresAt` ở lượt trước đã được bỏ trước khi áp dụng lên DB; giữ nguyên các migration lịch sử.

VNPAY cần cấu hình `PAYMENTREFUND__VNPAY__QueryUrl` và `PAYMENTREFUND__VNPAY__QueryIpAddress` theo `.env.example`; QueryIpAddress là IP máy chủ gọi API. Cấu hình thiếu thì chặn an toàn, không tạo Payment thay thế. Production phải dùng endpoint/IP merchant tương ứng, không dùng sandbox mặc định. Protocol dựa trên [VNPAY QueryDr](https://sandbox.vnpayment.vn/apis/docs/truy-van-hoan-tien/querydr%26refund.html).

Test dùng HTTP giả lập, chưa thực hiện thu tiền/truy vấn giao dịch trên cổng thật hoặc kiểm chứng cạnh tranh trên PostgreSQL trong lượt này.

## Kiểm thử

```powershell
dotnet build TechSalesBE.slnx --no-restore
dotnet test Tests/ModuleContracts.Tests/ModuleContracts.Tests.csproj --no-restore
dotnet test Tests/OrderingModule.Tests/OrderingModule.Tests.csproj --no-restore
dotnet test Tests/ReviewNotificationModule.Tests/ReviewNotificationModule.Tests.csproj --no-restore
```

`RealProviderQueryTests` kiểm tra query/adapter với database SQLite, không phải xác minh khóa PostgreSQL. `RealWriteContractTests` chạy migration và kiểm tra thao tác Inventory/Promotion/Cart thật trên database PostgreSQL riêng, gồm retry và cạnh tranh lượt voucher.

Để chạy test PostgreSQL, đặt biến `TECHSALES_TEST_POSTGRES` bằng connection string của **server test cho phép CREATE DATABASE**. Mỗi test tạo database `contracts_test_<guid>` rồi xóa đúng database đó sau khi xong; không dùng database nghiệp vụ làm nơi seed test. Không có biến thì test PostgreSQL được đánh dấu skipped, không được báo là đã kiểm chứng ghi dữ liệu/khóa thật.

### Kết quả kiểm tra khi bàn giao

- Build solution: 0 lỗi; vẫn có các cảnh báo package/EF version và code cũ.
- ModuleContracts: 179 passed, 7 skipped; sau bổ sung UC đọc số tiền, bộ kiểm tra tập trung query/amount đạt 12 passed, 3 skipped.
- Ordering: 120 passed. Review: 22 passed, 11 skipped. Promotion: 26 passed. Inventory: 63 passed, 54 skipped. Cart: 17 passed, 42 skipped.
- Các assertion tiếng Anh cũ của validator Cart/nhập kho đã cập nhật theo thông báo tiếng Việt hiện tại; không đổi nghiệp vụ validator để làm test qua.
- Payment sau bổ sung checkout theo mã/loại đơn: 129 passed, 1 skipped (thiếu cấu hình PostgreSQL test), 0 failed; gồm 20 test HTTP mới. 12 test contract/query liên quan đều qua. WebAPI và project test build thành công. Create/replace giữ chặn thay thế ONLINE đang hoạt động và trả lỗi conflict ở Application. Không gọi cổng thanh toán thật trong lượt kiểm tra này.
- Chưa có cấu hình PostgreSQL test riêng nên 3 test ghi thật mới được skipped. Lượt triển khai ban đầu không áp dụng migration/cập nhật DB nghiệp vụ và không thực hiện giao dịch cổng thanh toán; sau đó đã đọc lịch sử và xác nhận hai migration tồn tại trong DB như mục schema phía trên.
- EF kiểm tra Inventory/Promotion không có model change bị thiếu migration.
