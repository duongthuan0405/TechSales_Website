# ReportingModule — Báo cáo thống kê

Module BE dành cho các use case báo cáo và thống kê, theo cấu trúc Modular Monolith hiện tại.

- Domain: quy tắc tính chỉ tiêu và enum nghiệp vụ.
- Application/UseCases: mỗi báo cáo có UCInput, UCOutput, UCHandler, UCInput_Validator.
- Application/Ports: nhu cầu đọc dữ liệu từ các module cung cấp.
- Infrastructure: xử lý I/O của chính module khi có nhu cầu thực tế.
- Presentation: controller/DTO và entrypoint RegisterModule.
- Contracts: khả năng công khai của module khi cần cung cấp cho bên khác.

Adapter đọc dữ liệu liên module đặt tại TechSalesBE.WebAPI/Integration, gọi contract của provider; Reporting không tham chiếu module nghiệp vụ khác hoặc đọc DbContext của module khác.

Hiện mới có khung module và đăng ký WebAPI. Chưa có báo cáo, API, dữ liệu giả, DbContext, bảng hoặc migration. Bổ sung các thành phần này theo từng feature được giao, không tạo sẵn bảng lưu tổng hợp khi chưa có nhu cầu.
