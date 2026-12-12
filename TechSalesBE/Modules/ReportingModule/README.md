# ReportingModule — Báo cáo thống kê

Module BE dành cho các use case báo cáo và thống kê, theo cấu trúc Modular Monolith hiện tại.

- Domain: quy tắc tính chỉ tiêu và enum nghiệp vụ.
- Application/UseCases: mỗi báo cáo có UCInput, UCOutput, UCHandler, UCInput_Validator.
- Application/Ports: nhu cầu đọc dữ liệu từ các module cung cấp.
- Infrastructure: xử lý I/O của chính module khi có nhu cầu thực tế.
- Presentation: controller/DTO và entrypoint RegisterModule.
- Contracts: khả năng công khai của module khi cần cung cấp cho bên khác.

Adapter đọc dữ liệu liên module đặt tại TechSalesBE.WebAPI/Integration, gọi contract của provider; Reporting không tham chiếu module nghiệp vụ khác hoặc đọc DbContext của module khác.

API `GET /api/admin/reports/cash-flow` đọc qua port `ICashFlowTransactions`. Khi PaymentRefund công bố contract đọc theo kỳ, WebAPI đăng ký adapter cho port này. Trước khi có adapter, endpoint trả `503` cho yêu cầu hợp lệ. Reporting hiện không có DbContext, bảng hoặc migration.

API `GET /api/admin/reports/orders` đọc qua port `IOrderStatisticsSource`. Adapter WebAPI cần contract Ordering đọc đơn theo ngày tạo và contract PaymentRefund đọc các khoản thu thành công theo lô ID đơn. Trước khi có adapter, endpoint trả `503` cho yêu cầu hợp lệ.

API `GET /api/admin/reports/overview` đọc qua port `IRevenueSource`. Adapter WebAPI cần dữ liệu giao đơn, phí và bàn giao từng máy, Payment/Refund thành công và liên kết lịch sử. Trước khi có adapter, endpoint trả `503` cho yêu cầu hợp lệ.

API `GET /api/admin/reports/revenue-trend` dùng cùng nguồn và quy tắc ghi nhận với `overview`, sau đó nhóm theo ngày, tháng hoặc năm theo giờ Việt Nam.

API `GET /api/admin/reports/refunds` dùng port `IRefundStatisticsSource` để tách khoản hoàn thành công theo ngày hoàn và khoản chưa thành công theo ngày tạo. Adapter nguồn thật vẫn chờ contract; endpoint trả `503` cho yêu cầu hợp lệ trong lúc chờ.

API `GET /api/admin/reports/top-products` dùng port `IProductSalesSource` để đọc đơn, dòng hàng và thanh toán. Adapter tên sản phẩm dùng contract Catalog hiện có. Endpoint trả `503` cho yêu cầu hợp lệ trong lúc chờ adapter dữ liệu bán hàng.

API `GET /api/admin/reports/category-sales` dùng cùng phép tính tiền hàng cấp dòng. Danh mục lúc bán được ưu tiên, các dòng chưa có snapshot dùng danh mục hiện tại qua adapter Catalog.

API `GET /api/admin/reports/brand-sales` tổng hợp độc lập theo hãng. Hãng lúc bán được ưu tiên, các dòng chưa có snapshot dùng hãng hiện tại qua adapter Catalog.
