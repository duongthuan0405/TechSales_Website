# ReportingModule — Báo cáo thống kê

Module BE dành cho các use case báo cáo và thống kê, theo cấu trúc Modular Monolith hiện tại.

- Domain: quy tắc tính chỉ tiêu và enum nghiệp vụ.
- Application/UseCases: mỗi báo cáo có UCInput, UCOutput, UCHandler, UCInput_Validator.
- Application/Ports: nhu cầu đọc dữ liệu từ các module cung cấp.
- Infrastructure: xử lý I/O của chính module khi có nhu cầu thực tế.
- Presentation: controller/DTO và entrypoint RegisterModule.
- Contracts: khả năng công khai của module khi cần cung cấp cho bên khác.

Adapter đọc dữ liệu liên module đặt tại TechSalesBE.WebAPI/Integration, gọi contract của provider; Reporting không tham chiếu module nghiệp vụ khác hoặc đọc DbContext của module khác.

API `GET /api/admin/reports/cash-flow` đọc Payment/Refund qua adapter `ICashFlowTransactions` và contract PaymentRefund. Các báo cáo hiện vẫn đọc dữ liệu qua adapter; DbContext của Reporting chỉ sở hữu bảng `reporting.ActivityLog` cho nhật ký hoạt động.

Nhật ký dùng `REPORTING__DbConnectionString` và migration `ADD_tb_ActivityLog`. Từ thư mục `TechSalesBE.WebAPI`, chạy `dotnet ef database update --project ../Modules/ReportingModule -- --environment Development` khi cần áp dụng migration. Contract `IActivityLogWriter` ghi nhật ký; API `GET /api/admin/activity-logs` chỉ dành cho Technical Admin, có lọc và phân trang. WebAPI ghi các thao tác có thay đổi thành công qua `ActivityAuditFilter`. PaymentRefund gọi port `IPaymentActivityLog` cho callback cổng, hủy payment và tạo refund tự động; adapter tại WebAPI nối port vào contract Reporting. Ghi nhật ký thất bại được báo bằng log lỗi kỹ thuật sau khi nghiệp vụ đã commit, không đổi kết quả nghiệp vụ.

API `GET /api/admin/reports/orders` đọc đơn từ Ordering và tra Payment ORDER SUCCESS kèm số tiền theo lô ID qua PaymentRefund.

API `GET /api/admin/reports/overview` đọc Ordering, AfterSale và PaymentRefund qua adapter `IRevenueSource`. Thiếu mốc giao thật của đơn đã giao và thu đủ sẽ trả lỗi dữ liệu.

API `GET /api/admin/reports/revenue-trend` dùng cùng nguồn và quy tắc ghi nhận với `overview`, sau đó nhóm theo ngày, tháng hoặc năm theo giờ Việt Nam.

API `GET /api/admin/reports/refunds` đọc hai tập Refund theo ngày hoàn và ngày tạo, rồi dùng dữ liệu Ordering và AfterSale để đối chiếu liên kết nguồn.

API `GET /api/admin/reports/top-products` dùng adapter `IProductSalesSource` để đọc đơn, dòng hàng và thanh toán. Adapter tên sản phẩm dùng contract Catalog hiện có.

API `GET /api/admin/reports/category-sales` dùng cùng phép tính tiền hàng cấp dòng. Danh mục lúc bán được ưu tiên, các dòng chưa có snapshot dùng danh mục hiện tại qua adapter Catalog.

API `GET /api/admin/reports/brand-sales` tổng hợp độc lập theo hãng. Hãng lúc bán được ưu tiên, các dòng chưa có snapshot dùng hãng hiện tại qua adapter Catalog.

Ordering hiện chưa cung cấp `DeliveredAt` thật. Ba API mặt hàng lấy giảm giá hàng từ bản ghi voucher đã áp dụng của Promotion và đối chiếu với số giảm đã chốt của đơn. Nếu chưa đối chiếu được giảm giá hoặc thiếu ngày giao thật, API trả lỗi dữ liệu. Truy vấn ứng viên giao hàng tạm lọc theo trạng thái hiện tại và ngày tạo trước cuối kỳ, nên có thể phải đọc nhiều đơn lịch sử.
