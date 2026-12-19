# PaymentRefund — bảo vệ checkout đồng thời

## Hoàn tiền khi hủy đơn

Sau khi transaction hủy Order đã commit, hai UC hủy gọi contract `IOrderCancellationPayments.ReconcileAsync` qua port/adapter tại WebAPI. PaymentRefund kiểm tra Order thật sự CANCELLED qua contract đọc của Order. Không gọi ngược khi Order còn giữ transaction/khóa để tránh phụ thuộc commit chéo.

- Mọi Payment ORDER/PENDING của đơn đã hủy, gồm CASH và online đã có URL: khóa/đọc lại rồi lưu CANCELLED trong transaction riêng trước khi query gateway. Không tạo Refund cho khoản chưa xác nhận thu tiền; không thay đổi Payment SUCCESS.
- Online có URL vẫn được query sau khi hủy tại hệ thống. SUCCESS ghi nhận thực thu và lập Refund; PENDING/Unknown/lỗi kết nối giữ CANCELLED và thử lại. Hủy bản ghi cục bộ không vô hiệu hóa URL đã phát hành tại VNPay. Callback thành công đến muộn vẫn được tiếp nhận.
- Payment SUCCESS giữ SUCCESS. Khoản hoàn ORDER_CANCELATION được tạo PENDING, OrderId là đơn hủy, ReturnTicketId=null. Số tiền = tổng Payment SUCCESS − Refund SUCCESS − Refund PENDING của đơn. Không tạo khoản 0/âm; thao tác khóa cùng reference ORDER để retry/nhiều instance không tạo trùng.
- Tác vụ nền quét các đơn có Payment mỗi phút và kiểm tra đơn đã hủy để thử lại sau mất phản hồi/restart/thu tiền muộn. Đây là quét phân trang toàn bộ reference hiện có, chưa tối ưu cho lượng dữ liệu lớn; lỗi một đơn không chặn đơn tiếp theo.
- Callback đã xác thực vẫn ghi SUCCESS cho khoản thực thu của đơn hủy kể cả Payment từng FAILED/CANCELLED; worker sẽ tạo khoản hoàn phần còn thiếu. Checkout theo PaymentId cũng kiểm tra đơn còn nhận thanh toán, không trả lại link qua API cho đơn đã hủy. Link VNPay phát hành trước đó không được hệ thống này tuyên bố đã hủy tại gateway.

### API quản trị Refund

Chỉ Staff, Business Admin, Technical Admin:

```http
GET /api/admin/refunds?pageNumber=1&pageSize=20&orderId=<guid>&status=PENDING
POST /api/admin/refunds/<refundId>/confirm-manual
Content-Type: application/json

{ "reference": "MA-CHUNG-TU-THUC-CHI" }
```

POST chỉ dùng SAU KHI staff thực tế hoàn tiền thủ công. API không chuyển tiền qua VNPay. Nhận khoản hoàn hủy đơn hoặc trả hàng PENDING, kiểm tra lại hạn mức dưới khóa, lưu SUCCESS, mã chứng từ, ConfirmedBy từ token và CompletedAt từ server. Retry cùng RefundId/mã chứng từ trả kết quả cũ; mã khác sau SUCCESS trả xung đột. Không nhận số tiền/status/người xác nhận từ FE. Với ORDER_RETURN, phải kiểm tra lại phiếu nguồn, số tiền được duyệt, tiến độ nhận kho và không có khoản hoàn trùng cùng phiếu.

Migration mới `ADD_cl_ConfirmedBy_tb_Refund` chỉ thêm nullable Guid lưu người xác nhận, chưa áp dụng vào DB. Từ thư mục PaymentRefundModule chạy `dotnet ef database update -- --environment Development`; từ gốc repo thêm `--project TechSalesBE/Modules/PaymentRefundModule`.

Tests dùng SQLite kiểm tra nghiệp vụ/transaction, gateway giả lập và HTTP role; không chứng minh kết nối VNPay thật hoặc cạnh tranh PostgreSQL. Không tự áp migration lên DB khi chạy tác vụ triển khai.

## Hoàn tiền khi trả hàng

PaymentRefund đọc phiếu nguồn qua port `IReturnRefundSource`; adapter tại WebAPI gọi `IReturnRefundSummary` và `IReturnRefundCandidates` của AfterSale. Mỗi module chỉ truy cập DB của mình.

`ReturnRefundWorker` quét phân trang các phiếu PROCESSING có hàng ACCEPTED mỗi phút. Khi contract xác nhận đã chốt và nhận kho xong, worker lập Refund ORDER_RETURN/PENDING. Không chờ FE gửi số tiền hoặc cờ đã thu. Staff có thể yêu cầu tạo ngay/thử lại qua:

```http
POST /api/admin/refunds/returns/<returnTicketId>
```

Chỉ Staff, Business Admin, Technical Admin; không cần body. Response gồm ReturnTicketId, OrderId, RefundId, Amount, Status, Created. Số tiền bằng đúng ApprovedRefundAmount nguồn; 0 thì không tạo giao dịch. Thiếu nguồn trả 404; chưa xong kho/chưa chốt hoặc thiếu hạn mức trả 409, không tự giảm số tiền được duyệt để hoàn một phần.

Hạn mức = tổng Payment ORDER SUCCESS − tất cả Refund SUCCESS/PENDING cùng OrderId, gồm cả hai loại hoàn. Giữ reference lock ORDER giống luồng hủy đơn và xác nhận thực chi. Retry cùng phiếu trả về khoản PENDING/SUCCESS đã có, không tạo thêm. Tiền/đơn nguồn đổi, nhiều khoản cùng phiếu hoặc khoản cũ FAILED/CANCELLED thì yêu cầu đối soát, không tự tạo giao dịch mới.

Sau khi thực chi, gọi `POST /api/admin/refunds/<id>/confirm-manual` với mã chứng từ. Endpoint dùng chung cho ORDER_RETURN và ORDER_CANCELATION. Sau đó staff gọi API hoàn tất Return; BE kiểm tra hoàn đủ tiền thành công và xử lý xong hàng trước khi đóng phiếu. Không thêm bước APPROVED/REJECTED.

Thay đổi nối Return này không thêm bảng/cột hoặc migration. Lỗi nguồn hoặc gián đoạn tiến trình được worker thử lại từ dữ liệu lưu thật ở chu kỳ sau; chưa thử trên gateway hoặc PostgreSQL thật.

## Checkout

Mở lại VNPay khi đã đóng tab: strategy `CanReuseCheckoutUrl` xác minh URL đã lưu (HTTPS, đúng endpoint, merchant, PaymentId, số tiền, chữ ký và `vnp_ExpireDate`). Nếu URL còn hạn và Payment vẫn PENDING sau khi đọc lại dưới khóa, trả cùng PaymentId/URL; không gọi QueryDr và không tạo giao dịch mới. Không lưu thêm trường hết hạn. Trước đó vẫn kiểm tra quyền sở hữu, nguồn chưa hủy và lịch sử chưa SUCCESS. Link hết hạn/không xác minh được tiếp tục qua nhánh đối soát; Unknown không được coi là Failed. Đổi phương thức vẫn phải đối soát URL cũ, không dùng điều kiện còn hạn để cho phép thay thế.

### API quản trị dùng chung ORDER và REPAIR

Cùng cấu trúc với API customer, phân quyền Staff, Business Admin, Technical Admin:

```http
POST /api/admin/payments/replace
Authorization: Bearer <token-quan-tri>
Content-Type: application/json

{
  "type": "REPAIR",
  "refId": "<RepairTicketId>",
  "transactionMethodId": "<id-CASH-hoac-VNPAY>"
}
```

Với đơn hàng dùng type=ORDER, refId=OrderId. Response có PaymentId và ReplacedPaymentId. BE tự xác định chủ nguồn và tiền phải thu qua contract Order/AfterSale; không nhận CustomerId hoặc số tiền từ client. Áp dụng chung chống trùng, chặn đã thu, kiểm tra nguồn còn được thanh toán và đối soát link online trước khi thay thế. Đổi phương thức chỉ tạo Payment PENDING, chưa tạo URL hoặc ghi đã thu.

Mở thanh toán online từ quản trị:

```http
POST /api/admin/payments/checkout/by-ref
Authorization: Bearer <token-quan-tri>
Content-Type: application/json

{ "type": "ORDER", "refId": "<OrderId>" }
```

Có thể thêm transactionMethodId của VNPay để chủ động tạo/đổi phương thức trước checkout nếu cần. Bỏ trường này thì dùng Payment PENDING hiện tại. Không tạo URL cho CASH; Repair chưa đủ điều kiện thu hoặc miễn phí bị chặn. Response PaymentId và PaymentUrl dùng để FE mở trang VNPay.

Order lấy nguồn qua IOrderManagementPaymentQuery; Repair tái sử dụng IRepairPaymentQuery. Adapter tách theo Type ngay cả khi hai nguồn có cùng GUID. API customer vẫn bắt buộc là chủ nguồn; client không có cờ tự khai quyền quản trị.

Staff tạo phiên thu tiền bằng `POST /api/admin/payments`, body gồm type, refId và transactionMethodId như trên; response có PaymentId. BE lấy số tiền từ nguồn, tạo PENDING, chặn tạo trùng; không tự tạo phiên khi sửa xong. Với Repair có phí, mọi máy không hủy phải sửa xong, chốt phí và được khách đồng ý. WARRANTY có phí 0; REPAIR có phí dương.

Hai route cũ orders/{orderId}/replace và orders/{orderId}/checkout đã được thay bằng cấu trúc chung trên. Không cần migration. Phần FE chưa được nối trong tác vụ này.

AfterSale đọc kết quả tài chính qua IAfterSaleFinancialStatus, adapter tại WebAPI nối IAfterSalePaymentStatusQuery của PaymentRefund. Return chỉ tính Refund ORDER_RETURN/SUCCESS đúng phiếu và đơn; tổng phải đủ tiền duyệt. Repair có phí chỉ bàn giao khi có một Payment REPAIR/SUCCESS đúng phiếu và đúng toàn bộ số tiền; không cộng các lần thu một phần. Lỗi truy vấn không cho đóng phiếu hoặc bàn giao có phí.

### Đổi phương thức thanh toán, gồm online

`POST /api/payments/replace` giữ nguyên body `type`, `refId`, `transactionMethodId` và kiểm tra tài khoản chủ nguồn. Không tự tạo URL cho Payment mới; dùng checkout riêng sau khi đổi.

| Payment cũ | Xử lý |
|---|---|
| CASH PENDING | Chuyển CANCELLED, tạo Payment mới PENDING |
| Online PENDING chưa có URL | Chuyển CANCELLED, tạo Payment mới PENDING, không cần query |
| Online có URL, query xác nhận Failed | Ghi FAILED cho giao dịch cũ nếu còn PENDING, tạo Payment mới PENDING |
| Query Success hoặc callback vừa ghi SUCCESS | Giữ/lưu SUCCESS rồi trả 409, không tạo giao dịch mới |
| Query Pending, Unknown hoặc lỗi kết nối/xác minh | Trả 409, không tạo giao dịch thay thế |

Phương thức mới có thể là CASH hoặc VNPay được hỗ trợ, áp dụng cho cả ORDER và REPAIR. Nhiều PENDING bị chặn; sai chủ/nguồn không còn nhận thanh toán/phương thức mới không hợp lệ đều bị chặn. Kiểm tra lại số tiền/điều kiện nguồn trước khi tạo mới vì đơn có thể bị hủy lúc query.

Giữ reference lock xuyên suốt, chỉ lấy row lock SAU network query để callback vẫn cập nhật được. Đọc lại các Payment trước khi quyết định; callback SUCCESS được ưu tiên. Nếu query phát hiện SUCCESS, transaction phải commit kết quả đó trước khi trả lỗi 409 ra ngoài; không rollback về PENDING vì báo “đã thanh toán”.

Query là tra trạng thái, không phải API vô hiệu hóa URL gateway. Kết quả không tìm thấy/không rõ không được coi là thất bại. VNPay hiện ánh xạ chỉ mã trạng thái giao dịch `02` thành Failed; mã phản hồi query khác thành công trả Unknown. Tham khảo [tài liệu querydr của VNPay](https://sandbox.vnpayment.vn/apis/docs/truy-van-hoan-tien/querydr%26refund.html).

Không thêm migration. Luồng Repair đã áp dụng điều kiện phí, hoàn tất sửa và xác nhận thực thu nêu trên.

`POST /api/payments/{id}/checkout` xác minh chủ payment, sau đó mở transaction và gọi
`IPaymentLockService.TryLockReferenceAsync(Type, RefId)` trước khi đọc lại trạng thái/URL và gọi gateway.

- Dùng PostgreSQL `pg_try_advisory_xact_lock` với cùng key `payment:{Type}:{RefId}` như tạo/replace payment.
- Nếu key đang bị giữ, checkout trả 409 ngay với thông báo tiếng Việt; không xếp hàng chờ khóa, không gọi gateway.
- Request lấy được khóa phải đọc lại payment. Nếu còn PENDING và đã có URL thì trả URL đã lưu; không tạo checkout mới.
- Nếu chưa có URL, request giữ reference lock qua bước gọi gateway và lưu URL; commit/rollback tự giải phóng khóa.
- Chỉ lấy row lock payment tại bước lưu kết quả để đọc trạng thái mới nhất. Không giữ row lock đó trong lúc gọi gateway, cho phép callback cập nhật payment.
- Khóa nằm ở database, áp dụng giữa các API instance dùng cùng database; không dựa vào FE hoặc khóa RAM.

Không cần migration cho thay đổi này. Transaction và kết nối được giữ trong lúc gọi gateway;
khi timeout/lỗi thì rollback và nhả khóa. Bảo vệ request đồng thời không thay thế đối soát trường hợp
gateway đã tạo giao dịch nhưng BE chưa nhận/lưu được kết quả.

## Kiểm tra

`CheckoutPaymentUrlTests` kiểm tra request thứ hai nhận conflict trong khi request đầu còn chờ gateway,
gateway chỉ được gọi một lần, URL được tái sử dụng sau khi hoàn tất và khóa được nhả khi gateway lỗi.

`PaymentLockPostgresTests` dùng hai kết nối PostgreSQL thật để kiểm tra cùng khóa với create/replace,
thử khóa không chờ và giải phóng khi commit/rollback. Cấu hình `PAYMENTREFUND_TEST_DB_CONNECTION` để chạy;
không có biến này thì test được skip. Test chỉ lấy/nhả advisory lock, không sửa bảng dữ liệu.
