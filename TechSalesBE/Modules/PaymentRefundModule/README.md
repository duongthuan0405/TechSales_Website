# PaymentRefund — bảo vệ checkout đồng thời

## Hoàn tiền khi hủy đơn

Sau khi transaction hủy Order đã commit, hai UC hủy gọi contract `IOrderCancellationPayments.ReconcileAsync` qua port/adapter tại WebAPI. PaymentRefund kiểm tra Order thật sự CANCELLED qua contract đọc của Order. Không gọi ngược khi Order còn giữ transaction/khóa để tránh phụ thuộc commit chéo.

- CASH PENDING hoặc online PENDING chưa lưu URL: đánh dấu CANCELLED khi đã khóa/đọc lại Payment; chưa thu nên không tạo Refund.
- Online có URL: query gateway. SUCCESS ghi nhận thực thu; FAILED ghi thất bại; PENDING/Unknown/lỗi kết nối giữ nguyên trạng thái và thử lại, không giả vờ đã vô hiệu hóa URL ở VNPay.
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

POST chỉ dùng SAU KHI staff thực tế hoàn tiền thủ công. API không chuyển tiền qua VNPay. Chỉ nhận khoản hoàn hủy đơn PENDING, kiểm tra lại hạn mức dưới khóa, lưu SUCCESS, mã chứng từ, ConfirmedBy từ token và CompletedAt từ server. Retry cùng RefundId/mã chứng từ trả kết quả cũ; mã khác sau SUCCESS trả xung đột. Không nhận số tiền/status/người xác nhận từ FE. Danh sách có thể xem các loại Refund nhưng xác nhận trả hàng chưa thuộc endpoint này.

Migration mới `ADD_cl_ConfirmedBy_tb_Refund` chỉ thêm nullable Guid lưu người xác nhận, chưa áp dụng vào DB. Từ thư mục PaymentRefundModule chạy `dotnet ef database update -- --environment Development`; từ gốc repo thêm `--project TechSalesBE/Modules/PaymentRefundModule`.

Tests dùng SQLite kiểm tra nghiệp vụ/transaction, gateway giả lập và HTTP role; không chứng minh kết nối VNPay thật hoặc cạnh tranh PostgreSQL. Không tự áp migration lên DB khi chạy tác vụ triển khai.

## Checkout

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
