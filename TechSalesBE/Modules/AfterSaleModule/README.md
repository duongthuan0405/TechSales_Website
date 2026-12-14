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

## Kiểm tra và tính tiền được duyệt (phần 4)

`PUT /api/after-sale/returns/management/{ticketId}/review` dành cho Staff, Business Admin,
Technical Admin. Gửi đủ tất cả items của phiếu, mỗi item đúng một lần:

```json
{
  "items": [
    {
      "itemId": "00000000-0000-0000-0000-000000000001",
      "decision": "ACCEPTED",
      "checkingDescription": "Đã kiểm tra lỗi thực tế",
      "stockDisposition": "DAMAGED"
    },
    {
      "itemId": "00000000-0000-0000-0000-000000000002",
      "decision": "REJECTED",
      "checkingDescription": "Không đủ điều kiện nhận trả",
      "stockDisposition": null
    }
  ]
}
```

ACCEPTED cần IN_STOCK hoặc DAMAGED; REJECTED cần lý do và không có hướng kho.
Không nhận RefundAmount từ client. Backend lấy snapshot đơn gốc qua contract IOrderReturnPricing
của Ordering và adapter tại WebAPI, không đọc bảng module khác hoặc lấy giá catalog hiện tại.
Giảm tiền hàng chung chia theo tỷ lệ giá trị dòng, làm tròn xuống rồi chia dư theo phần lẻ
giảm dần, hòa theo ProductId. Tiền ròng mỗi dòng chia cho **tất cả serial đã giao**, kể cả
serial không được trả trong phiếu này hoặc đã inactive, chia dư theo serial ordinal tăng dần.
Không hoàn ship/giảm ship; snapshot dòng đã ròng dùng trực tiếp, không giảm hai lần.
Thiếu giá gốc, serial gốc hoặc không tách được giảm hàng/ship trả lỗi
`AFTERSALE.RETURN_PRICING_UNAVAILABLE` (422), không đoán số tiền.
Nếu tất cả bị từ chối thì tiền được duyệt bằng 0 và không cần truy vấn giá.

IAfterSaleTicketTransaction dùng PostgreSQL `SELECT ... FOR UPDATE` trên header phiếu,
đọc lại trạng thái sau khi giữ khóa. Quyết định/tiền từng chiếc và Status=PROCESSING,
ReviewedBy lấy từ token, ReviewedAt/UpdatedAt lấy giờ server được lưu trong một transaction.
Repository từ chối ghi kết quả duyệt ngoài transaction đã khóa đúng phiếu. Lỗi ghi rollback
cả header/items. Request lặp cùng nội dung trả quyết định, tiền và audit đã lưu, không đọc/tính
lại giá; nội dung khác trả 409. Bước này chưa nhập kho, chưa bàn giao và chưa tạo/chi Refund;
phiếu vẫn PROCESSING kể cả toàn bộ bị từ chối hoặc có tiền bằng 0.

### Snapshot giảm giá và triển khai

Ordering bổ sung nullable ProductDiscountAmount bằng migration `AddOrderProductDiscountSnapshot`.
**Cần áp migration này vào DB đích trước khi chạy phiên bản mới**; phần 4 chỉ tạo file migration,
không tự áp lên DB nghiệp vụ. Migration Up chỉ thêm một cột nullable, không xóa/ghi đè dữ liệu cũ.
Checkout mới ghi đúng phần giảm hàng theo scope voucher (giảm ship ghi 0), giữ nguyên phép tính
và hợp đồng checkout hiện tại. Đơn cũ giữ null: nếu tổng giảm bằng 0 có thể tính như không giảm;
nếu có giảm nhưng thiếu cách tách hàng/ship thì báo thiếu dữ liệu, không tự backfill theo voucher hiện tại.

### Kiểm tra phần 4

```powershell
dotnet test TechSalesBE/Tests/ModuleContracts.Tests/ModuleContracts.Tests.csproj --filter "FullyQualifiedName~ReturnRefundAllocation|FullyQualifiedName~ReviewReturnTicket|FullyQualifiedName~ReturnReviewPostgres|FullyQualifiedName~OrderReturnPricingSnapshot"
```

HTTP tests dùng DB SQLite tạm, adapter/contract/repository thật; test transaction SQLite chỉ dành
cho test, không chứng minh row lock PostgreSQL. ReturnReviewPostgresTests dùng cùng
TECHSALES_TEST_POSTGRES và database test riêng như phần 3: kiểm tra hai review đồng thời
(cùng nội dung/khác nội dung), rollback sau SQL và hủy request chờ khóa. Thiếu cấu hình thì skip;
không dùng DB nghiệp vụ để chạy các test này.

## Nhận kho và bàn giao hàng bị từ chối (phần 5–6)

Hai API chỉ dành cho Staff, Business Admin, Technical Admin:

| HTTP | Route | Đầu vào |
|---|---|---|
| POST | `/api/after-sale/returns/management/{ticketId}/inventory` | Không cần body |
| POST | `/api/after-sale/returns/management/{ticketId}/deliver-rejected` | `{ "itemIds": ["guid-cua-item-da-thuc-giao"] }` |

Nhận kho lấy các chiếc ACCEPTED và hướng kho đã chốt từ DB, không nhận hướng mới từ client.
Contract IReturnInventory của Inventory nhận ItemId làm OperationId; cùng mã/cùng payload
trả receipt cũ, cùng mã/khác payload trả xung đột. Receipt, SOLD→IN_STOCK/DAMAGED và thay đổi
Quantity được commit cùng transaction Inventory. Chỉ IN_STOCK tăng tồn bán được, ReservedQuantity
giữ nguyên. Receipt vẫn được giữ sau khi thiết bị bán lại, vì thế retry cũ không nhận hàng lần nữa.
PostgreSQL khóa mã thao tác, dòng tồn rồi dòng thiết bị; không dùng OrderReservation.Release
và không sửa lịch sử serial Ordering.

AfterSale xử lý từng chiếc trong transaction khóa phiếu riêng. Chỉ khi provider xác nhận mới
ghi InventoryProcessedAt. HTTP 200 trả Items gồm ItemId, InventoryProcessedAt, ErrorCode,
ErrorMessage: phải kiểm tra từng item, không coi HTTP 200 là tất cả thành công. Chiếc lỗi để
timestamp null và thử lại cùng phiếu; các chiếc đã xác nhận được bỏ qua. Provider thành công
nhưng mất phản hồi hoặc AfterSale rollback thì receipt chống cộng kho lần hai khi retry.
Hai module không có transaction phân tán; tiến độ có thể tạm lệch và được phục hồi bằng retry.

Bàn giao kiểm tra toàn bộ ItemIds trước khi ghi: không rỗng/trùng/ngoài phiếu hoặc chứa chiếc
ACCEPTED/PENDING. Chỉ ghi ReturnedToCustomerAt cho chiếc REJECTED đã thực giao; response
chứa tất cả chiếc REJECTED với timestamp null nếu còn chờ. Có thể giao từng đợt; gửi lại giữ
nguyên mốc cũ. Hai thao tác không tạo Refund và không tự hoàn tất phiếu.

Trước khi chạy bản này cần áp migration Inventory `AddReturnStockOperations` vào DB đích.
Migration Up chỉ thêm bảng ReturnStockOperation; không chỉnh/xóa dữ liệu cũ. Không có migration
nào được tự áp vào DB nghiệp vụ trong quá trình triển khai phần 5–6.

ReturnProgressHttpTests kiểm tra API với contract/adapter/store thật trên SQLite tạm, bao gồm
mất phản hồi sau commit, lỗi ghi AfterSale/Inventory và partial retry. ReturnStockPostgresTests
kiểm tra gọi đồng thời cùng mã và cùng sản phẩm khác mã, dùng TECHSALES_TEST_POSTGRES trên
DB test riêng như phần trước; thiếu cấu hình thì skip. SQLite không chứng minh khóa PostgreSQL.

## Hủy, dữ liệu bàn giao Refund và hoàn tất (phần 7–9)

Các API quản lý cùng yêu cầu Staff, Business Admin hoặc Technical Admin:

| HTTP | Route | Body |
|---|---|---|
| POST | `/api/after-sale/returns/management/{ticketId}/cancel` | `{ "cancellationReason": "Khách đổi ý", "allItemsReturned": true }` |
| POST | `/api/after-sale/returns/management/{ticketId}/complete` | Không cần body |

Chỉ hủy khi CHECKING và staff đã thực trả đủ hàng. Lý do bắt buộc; AllItemsReturned phải true.
Backend lấy CancelledBy từ token, CancelledAt từ giờ server, ghi cùng mốc bàn giao toàn bộ items
và Status=CANCELLED dưới khóa phiếu. Không xóa phiếu, không đổi kho hoặc tiền. Gọi lại cùng lý do
đã trim giữ nguyên audit và mốc; đổi lịch sử sau hủy trả 409. PROCESSING không được hủy để đảo
kết quả duyệt. API chi tiết management/my bổ sung CancellationReason, CancelledBy, CancelledAt,
giữ nguyên phạm vi xem theo token. Serial đã trả khi hủy có thể được tiếp nhận lại theo lookup.

Complete chỉ xử lý PROCESSING hoặc trả nguyên kết quả COMPLETED khi retry. Mọi ACCEPTED phải
có InventoryProcessedAt, mọi REJECTED phải có ReturnedToCustomerAt, không còn PENDING và tổng
được duyệt phải bằng 0 mới ghi COMPLETED/CompletedAt. Còn việc hoặc tổng tiền dương thì HTTP 200
giữ PROCESSING và trả RemainingSteps; phải đọc status/remainingSteps để biết đã đóng hay chưa.
Boolean đã hoàn tiền, RefundStatus=SUCCESS hay số tiền do client gửi không được dùng để đóng phiếu.

Contract nội bộ công khai: `AfterSaleModule.Contracts.IReturnRefundSummary.GetAsync(ticketId, ct)`.
Contract gọi UC qua MediatR, chỉ đọc repository AfterSale; không có HTTP endpoint riêng và không
gọi Payment/Refund. TicketId không tồn tại trả null; Guid rỗng bị validation chặn. Caller tại Refund
cần tự kiểm tra quyền/ownership cho API của mình trước khi dùng contract nội bộ này.

```csharp
ReturnRefundSummary? summary = await returnRefundSummary.GetAsync(ticketId, cancellationToken);
```

Kết quả gồm TicketId/OrderId/CustomerId, contact, Status, ApprovedRefundAmount, ReadyForRefund,
Items (tiền từng chiếc và mốc kho/bàn giao) cùng RemainingSteps. ReadyForRefund nói dữ liệu hàng
đã sẵn sàng: phiếu đã chốt, không hủy, mọi ACCEPTED đã nhập kho; không có nghĩa đã chi tiền hoặc
đủ hạn mức thực thu. Tổng bằng 0 không cần tạo Refund. Các chiếc REJECTED còn chờ giao vẫn được
liệt kê riêng, có thể ReadyForRefund=true nhưng chưa đủ điều kiện Complete.

| RemainingSteps.Code | Ý nghĩa |
|---|---|
| REVIEW_REQUIRED | Chưa chốt đầy đủ kiểm tra và tiền |
| INVENTORY_REQUIRED | ItemId còn chờ nhận kho |
| HANDOVER_REQUIRED | ItemId bị từ chối còn chờ trả khách |
| REFUND_INTEGRATION_REQUIRED | Tổng dương, chờ chủ dự án nối xử lý Refund thực tế |
| CANCELLED | Phiếu đã hủy, không sẵn sàng cho Refund |

Không sinh RefundStatus hoặc cờ chi tiền giả. Nhánh đóng phiếu sau hoàn tiền thật do chủ dự án
ghép tiếp; phạm vi Task 04 ở đây kết thúc ở dữ liệu bàn giao và đóng nhánh không cần chi tiền.

Migration `AddReturnCancellationAudit` chỉ thêm ba cột nullable vào ReturnTicket. Cần áp migration
này vào DB đích trước khi chạy bản mới; không migration nào được áp vào DB nghiệp vụ khi làm task.
Các migration bắt buộc của cả luồng: Ordering `AddOrderProductDiscountSnapshot`, Inventory
`AddReturnStockOperations`, AfterSale `AddReturnCancellationAudit`. Không chạy lại hoặc sửa các
migration lịch sử để thay thế; kiểm tra lịch sử migration của DB đích khi triển khai.

### Kiểm thử và luồng chạy mẫu

```powershell
dotnet test TechSalesBE/Tests/ModuleContracts.Tests/ModuleContracts.Tests.csproj
```

Luồng không cần chi tiền: lookup → tạo → review REJECTED → deliver-rejected → complete.
Luồng có tiền dương: lookup → tạo → review ACCEPTED → inventory → đọc IReturnRefundSummary;
gọi complete vẫn PROCESSING và báo REFUND_INTEGRATION_REQUIRED.
Nhánh hủy: tạo → trả thực tế toàn bộ hàng → cancel → xem chi tiết giữ audit; có thể tạo phiếu mới.

ReturnClosureHttpTests kiểm tra ba role quản lý, chặn customer/anonymous, rollback sau SQL,
retry giữ audit/CompletedAt, giao từng phần, zero-price accepted cần nhập kho và client không
được đóng phiếu có tiền bằng cờ giả. Contract được kiểm tra chỉ đọc dưới interceptor cấm ghi.
ReturnCancellationMigrationTests kiểm tra chỉ ba AddColumn nullable và model khớp snapshot.
ReturnClosurePostgresTests kiểm tra tranh chấp cancel/review dưới khóa phiếu, dùng cùng
TECHSALES_TEST_POSTGRES và DB test riêng; thiếu cấu hình thì skip. SQLite không thay thế xác minh
khóa PostgreSQL và các kiểm thử không chứng minh việc hoàn tiền thật (ngoài phạm vi Task 04).
