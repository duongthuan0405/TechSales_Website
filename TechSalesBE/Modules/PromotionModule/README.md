# Promotion — quản trị voucher

Các API quản trị dưới đây chỉ cho Business Admin và Technical Admin truy cập, khai báo trực tiếp `[Authorize(Roles = RoleAccess.Administrators)]` tại Controller. Không dùng policy nhóm role. Ordering đọc và ghi nhận sử dụng voucher qua contract IOrderVouchers, nối bằng OrderingPromotionsAdapter tại WebAPI.

| Method | Route | Chức năng |
|---|---|---|
| GET | `/api/admin/vouchers?pageNumber=1&pageSize=20` | Danh sách phân trang, gồm cả voucher đã ngừng |
| GET | `/api/admin/vouchers/{id}` | Chi tiết voucher |
| POST | `/api/admin/vouchers` | Tạo voucher, trả 201 và Location tới API chi tiết |
| PUT | `/api/admin/vouchers/{id}` | Thay toàn bộ cấu hình voucher |
| DELETE | `/api/admin/vouchers/{id}` | Ngừng sử dụng: IsActive = false, không xóa bản ghi |

Body tạo/sửa:

```json
{
  "code": "SALE10",
  "type": "PERCENT",
  "value": 10,
  "maxUsage": 100,
  "minOrderAmount": 500000,
  "maximumDiscountAmount": 200000,
  "startDate": "2026-12-01T00:00:00Z",
  "endDate": "2026-12-31T23:59:59Z"
}
```

Code, Type và Value bắt buộc xuất hiện trong JSON. Code được trim và viết hoa, duy nhất không phân biệt hoa/thường, tối đa PromotionLimits.VoucherCodeMaxLength. Type là FIXED hoặc PERCENT, không phân biệt hoa/thường; Value là số nguyên dương theo schema bigint, phần trăm không vượt PromotionLimits.MaximumPercent.

`MaximumDiscountAmount` là mức tiền giảm tối đa cho PERCENT, phải lớn hơn 0 nếu được cấu hình; null nghĩa là không giới hạn. FIXED phải để trường này null. API tạo/sửa và danh sách/chi tiết đều hỗ trợ trường này. PUT bỏ trường này hoặc gửi null sẽ xóa mức giới hạn hiện tại.

Ví dụ trên: tổng tiền hàng trước giảm giá phải đạt 500.000đ, không cộng phí giao hàng. Tiền giảm = min(floor(tiền hàng × 10 / 100), 200.000). Đơn 1.000.000đ giảm 100.000đ; đơn 5.000.000đ giảm 200.000đ. Order preview/tạo đơn và Promotion ghi nhận lượt dùng áp dụng cùng mức giới hạn; không thay đổi giá trị đã chốt của đơn cũ.

Đã thêm migration `ADD_cl_MaximumDiscountAmount_tb_Voucher`, chỉ thêm cột bigint nullable; voucher cũ giữ null. Chưa chạy migration lên database. Từ thư mục gốc dự án:

```powershell
dotnet ef database update --project TechSalesBE/Modules/PromotionModule -- --environment Development
```

Các trường nullable vẫn được lưu null nếu bỏ trống, không tự điền dữ liệu. Nếu cấu hình MaxUsage thì phải dương và không thấp hơn UsedCount; MinOrderAmount không âm. Nếu có cả hai ngày thì EndDate phải sau StartDate. Thời điểm được đổi về UTC trước khi ghi PostgreSQL. Khi áp dụng voucher, MinOrderAmount null tương đương 0; MaximumDiscountAmount null nghĩa là không giới hạn mức giảm.

Sửa cấu hình giữ nguyên Id, CreatedAt, UsedCount, IsActive và các liên kết OrderVoucher. Sửa voucher đã ngừng không tự kích hoạt lại. Ngừng voucher có thể gọi lại; không xóa dữ liệu, không giảm lượt đã dùng và không thay đổi đơn hàng.

Rule nhỏ và rule tổ hợp nằm tại Domain/Rules, không chứa message. Entity gọi rule trước khi thay đổi trạng thái; validator tái sử dụng predicate. Code/message lỗi Domain đặt tại Domain/Exceptions, message lỗi ứng dụng tại Application/Exceptions và message thành công tại Application/Messages. Toàn bộ message phản hồi bằng tiếng Việt.

Handler dùng IExecuteAtomically tại Application/Services; implementation Infrastructure/Services sở hữu transaction, SaveChanges, commit/rollback. Repository ánh xạ Entity ↔ DbModel, query thường dùng LINQ. Ghi theo mã dùng PostgreSQL advisory transaction lock; sửa/ngừng khóa dòng voucher để tuần tự hóa cập nhật. Test SQLite bỏ qua khóa PostgreSQL, không chứng minh được concurrency trên database thật.

```powershell
dotnet test TechSalesBE/Tests/PromotionModule.Tests/PromotionModule.Tests.csproj
```

Test dùng database trong bộ nhớ, không kết nối database thật. Bộ ModuleContracts.Tests bổ sung kiểm tra lưu mức giới hạn, contract/adapter sang Order và công thức ghi nhận sử dụng voucher. Chưa chạy migration lên database thật.
