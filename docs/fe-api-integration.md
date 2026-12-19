# FE nối API BE hiện tại

Ứng dụng chạy từ `TechSalesFE/src/main.tsx` → `src/app/App.tsx`. Các màn vận hành mới nằm tại `src/app/pages/operations`; API tương ứng nằm trong `src/services/operationsService.ts`. Không dùng request/response của luồng hậu mãi cũ trong các trang chưa được định tuyến.

## Chức năng và đường vào

| Nhóm | Màn hình | API và thao tác |
| --- | --- | --- |
| Đặt hàng | `/customer/checkout` | POST `/api/orders/checkout/preview`, POST `/api/orders`; gửi sản phẩm/số lượng, địa chỉ, mã voucher, phương thức. Giá, phí giao hàng và giảm giá do BE chốt. |
| Đơn của khách | `/customer/orders`, `/customer/orders/:id` | GET `/api/orders/my`, `/api/orders/my/{id}`; phân trang, lọc trạng thái, xem tiền, địa chỉ và serial. |
| Quản trị đơn | `/{sales,business,technical}/orders`, `/orders/:id` | GET `/api/orders/management`, GET chi tiết, GET `serial-suggestions`, POST `approve`, `ship`, `deliver`, `cancel`. Serial phải nhập đủ từng máy; lấy gợi ý chỉ điền vào form, không tự duyệt. |
| Thanh toán tại đơn/phiếu sửa | Chi tiết đơn hoặc phiếu sửa | GET `/api/payments` hoặc `/api/admin/payments` với type/refId; POST tạo phiên, `replace`, `checkout/by-ref`. Dùng chung ORDER/REPAIR; không nhận giá hoặc chủ sở hữu từ FE. |
| Sổ thu tiền | `/{sales,business,technical}/payments` | GET `/api/admin/payments` với type/status/refId; POST `/{id}/confirm-cash` sau khi thực thu. Có liên kết về đúng đơn/phiếu sửa. |
| Hoàn tiền | `/{sales,business,technical}/refunds` | GET `/api/admin/refunds`; lọc mã đơn/trạng thái, phân trang, phân biệt hoàn do hủy đơn và trả hàng. POST `/{id}/confirm-manual` với mã chứng từ sau khi thực chi. |
| Tra serial / tiếp nhận | Nút tiếp nhận trong trang trả hàng/sửa chữa của quản trị | GET `/api/after-sale/serials/lookup`; chọn kết quả đúng sản phẩm. POST `/api/after-sale/returns` hoặc `/repairs`. Nhiều máy; trả hàng cùng đơn, sửa chữa cùng chủ; BE xác định chủ và đơn nguồn. Có người liên hệ riêng. |
| Trả hàng của khách | `/customer/returns`, `/customer/returns/:id` | GET `/api/after-sale/returns/my` và chi tiết; chỉ đọc phiếu thuộc chủ đơn, xem kết luận từng máy và tiền được duyệt. |
| Xử lý trả hàng | `/{sales,business,technical}/returns`, `/returns/:id` | Danh sách/chi tiết quản trị; PUT `/{id}/review` toàn phiếu; POST `inventory`, `deliver-rejected`, `cancel`, `complete`. Hiện các bước còn thiếu từ response hoàn tất, không giả định đã đóng phiếu. |
| Hoàn do trả hàng | Trong chi tiết phiếu trả | POST `/api/admin/refunds/returns/{id}` để tạo/lấy phiếu khi đủ điều kiện; liên kết đến sổ hoàn tiền để xác nhận thực chi. Không tự chuyển Refund thành SUCCESS. |
| Sửa chữa của khách | `/customer/repairs`, `/customer/repairs/:id` | GET `/api/after-sale/repairs/my` và chi tiết; xem nhiều máy, phí từng máy, tiến độ và Payment. Khách không lập phiếu hoặc tự ghi nhận đồng ý báo giá. |
| Xử lý sửa chữa | `/{sales,business,technical}/repairs`, `/repairs/:id` | PUT từng item: `review`, `approve-quote`, `start`, `finish`, `cancel`. POST nhiều item: `items/deliver`, `items/deliver-cancelled`. GET `billing` hiển thị điều kiện và lý do chưa được thu. |
| Loại sửa chữa / phí | Từng item trong chi tiết sửa chữa | WARRANTY khóa phí 0; REPAIR nhập số nguyên dương. Ghi nhận khách đồng ý rồi mới bắt đầu. Staff chủ động tạo phiên thu; phiếu miễn phí không tạo Payment giả. |
| Đánh giá public | Chi tiết sản phẩm và đơn đã giao | GET `/api/reviews/product/{id}`, POST `/api/reviews`, PUT `/api/reviews/{id}`; phân trang, giữ thứ tự BE, nhận biết đánh giá của mình qua `isMine`, sửa đúng đánh giá thay vì tạo trùng. |
| Kiểm duyệt đánh giá | `/{sales,business,technical}/reviews`, chi tiết sản phẩm của quản trị | Chọn/tìm sản phẩm; GET `/api/reviews/management/product/{id}` với trạng thái/sao; PUT `hide`, `show`; DELETE; POST `responses`. |
| Báo cáo | `/{business,technical}/reports` và tổng quan admin | Chỉ Business Admin/Technical Admin. GET đủ 8 route `/api/admin/reports`: `overview`, `revenue-trend`, `orders`, `top-products`, `category-sales`, `brand-sales`, `refunds`, `cash-flow`. Staff bị BE trả 403, không có menu hoặc route FE. |
| Phân quyền vai trò | `/technical/permissions` | GET roles/permissions tại `/api/admin/rbac`; PUT `roles/{id}/permissions` gửi toàn bộ tập quyền đã chọn. Gán vai trò tài khoản vẫn qua màn quản lý người dùng hiện có. |
| Voucher | `/business/vouchers` cho Business/Technical Admin | Danh sách/chi tiết/tạo/sửa/ngừng; MinOrderAmount, MaximumDiscountAmount, lượt dùng và thời hạn. |
| Các nhóm đã nối trước | Sản phẩm/danh mục/hãng, kho, tài khoản, giỏ hàng, địa chỉ/phí giao hàng | Giữ các màn/API hiện có; ô tìm nhanh trên thanh đầu trang chuyển vào danh sách sản phẩm với keyword. |

## Các điều kiện cần giữ khi kiểm tra

Tổng quan Staff tại `/sales` chỉ gọi `GET /api/reports/staff-work-overview` trong ReportingModule. API này cho Staff/Business Admin/Technical Admin; 8 API báo cáo tài chính vẫn chỉ dành cho admin. Response chỉ gồm số lượng theo nhóm `orders`, `returns`, `repairs`, `payments`, `refunds`, không trả hồ sơ hoặc tiền. Các module cung cấp contract đếm trực tiếp tại database; adapter WebAPI nối vào port Reporting. Trạng thái Repair dùng chung điều kiện với danh sách quản trị. Lỗi nguồn không trả số 0 giả. UI tải lại mỗi phút và khi bấm nút; từng mục dẫn đến danh sách có `status` tương ứng. Không cần migration.

- Customer chỉ có route đọc đơn/phiếu của mình. Quyền thực tế do JWT và BE kiểm tra, không do ID chủ gửi lên từ FE.
- Chỉ nhánh PENDING mới duyệt đơn, APPROVED mới giao, SHIPPING mới xác nhận đã giao. Hủy quản trị ở PENDING/APPROVED; đối soát và hoàn tiền do BE điều phối.
- Tạo đơn không gọi xóa giỏ từ FE. Giữ và hiển thị `Warning`/`PaymentWarning`; nếu khởi tạo Payment lỗi thì đơn vẫn tồn tại và có thể tạo lại phiên tại chi tiết đơn.
- Đổi phương thức online phải qua BE đối soát; 409/422/503 phải hiện lỗi, không tự coi pending là thất bại, không tự đánh dấu đã trả tiền.
- Chỉ nút xác nhận CASH ghi nhận thực thu. Thu online qua callback BE, FE đọc lại lịch sử; không tin query string quay về từ gateway để ghi SUCCESS.
- Refund PENDING chỉ thành SUCCESS qua staff xác nhận thực chi với chứng từ; không thêm bước APPROVED. Hoàn tất Return vẫn kiểm tra hàng/kho và thực hoàn qua BE.
- Thu Repair chỉ khi billing đủ điều kiện; bàn giao do BE kiểm tra thực thu đúng phiếu và số tiền. Bàn giao máy hủy là thao tác riêng, không gộp với máy sửa xong.
- Report có lỗi nguồn phải hiện lỗi/thử lại, không thay bằng doanh thu 0. Doanh thu và thu/chi là hai loại báo cáo khác nhau, có giải thích trên từng màn.

## Phần BE chưa có endpoint

- Thông báo: chưa có API danh sách/đánh dấu đã đọc. Chuông thông báo nêu rõ hiện trạng, không dùng dữ liệu giả.
- Nhật ký hệ thống: chưa có API audit log. Route hiện thông báo thiếu hỗ trợ thay vì bảng rỗng giả.
- Tạo yêu cầu trả/sửa từ xa, xóa danh mục/chuyển sản phẩm sang danh mục thay thế: không có API trong BE hiện tại nên không tạo thao tác giả trên FE. Phiếu hậu mãi do staff tiếp nhận theo serial.

Customer tự hủy bằng `POST /api/orders/my/{orderId}/cancel`, không có body. Chỉ role Customer, chủ đơn từ JWT, chỉ trạng thái PENDING; kiểm tra dưới khóa dòng để tránh hủy sau khi staff duyệt. API trả OrderId/Status; gọi lại với đơn của mình đã CANCELLED không lặp giải phóng kho/hoàn voucher. Đối soát thanh toán sau khi hủy đã lưu; nếu lỗi, worker hiện có thử lại. Đã thực thu thì dùng luồng tạo Refund hủy đơn; staff xác nhận thực chi, không tự đánh dấu hoàn tiền thành công. FE chỉ hiện nút hủy trong chi tiết đơn PENDING. Không cần migration.

Danh sách đơn customer/quản trị trả thêm `items: [{ productId, price, quantity }]` cho từng đơn trên trang, không trả serial trong danh sách. FE hiển thị thẻ đơn có ảnh/tên từ Catalog (dùng chung cache theo ProductId), số lượng và giá mua từ Order; không gọi API chi tiết cho từng đơn. Dropdown trạng thái lọc trên BE và lưu trong URL. Chi tiết có tiến trình dựa trên trạng thái thực, địa chỉ snapshot, tổng tiền và serial; các bước chưa có timestamp không hiển thị ngày giả. Thay đổi này không cần migration mới.

## Kiểm thử

Tại `TechSalesFE`:

```powershell
npm.cmd run build
node --test tests/*.test.mjs
```

Các test transport dùng response giả để kiểm tra đường dẫn, HTTP method, body, phân trang và lan truyền lỗi. Các test giao diện dùng React server rendering để kiểm tra hiển thị/khóa thao tác và route theo vai trò; chưa thay thế kiểm thử trình duyệt với BE/database/gateway thật.

BE chỉ thêm `IsMine` vào output public của Review, được tính bằng ViewerId từ JWT; không thêm cột hoặc migration cho cờ này. Test BE xác nhận khách khác/khách chưa đăng nhập không nhận cờ sở hữu sai.

Migration voucher `ADD_cl_MaximumDiscountAmount_tb_Voucher` từ tác vụ trước cần được áp dụng vào môi trường chạy nếu chưa có cột. Tác vụ nối FE không tự cập nhật database hoặc thực hiện giao dịch thanh toán/hoàn tiền thật.
