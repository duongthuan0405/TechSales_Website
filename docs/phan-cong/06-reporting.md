# Người 3 — Các API báo cáo thống kê

Làm BE trong ReportingModule. Đây là các API cần triển khai, hiện module mới có khung. Mỗi phần dưới đây ghi đầy đủ điều kiện và cách tính ngay tại API đó.

Tất cả API dùng GET, nhận query `FromDate`, `ToDate` bắt buộc, định dạng `yyyy-MM-dd`, bao gồm cả hai ngày theo giờ Việt Nam. Ví dụ 01–31/12 là từ 01/12 00:00 đến trước 01/01 00:00. Chuyển khoảng lọc sang UTC khi truy vấn timestamp, nhóm ngày theo giờ Việt Nam. FromDate > ToDate hoặc tham số sai trả 400. Chỉ Business Admin và Technical Admin được gọi; Staff không có quyền xem báo cáo. Thiếu đăng nhập trả 401, thiếu quyền trả 403.

Tổng quan của nhân viên bán hàng chỉ hiển thị công việc cần xử lý, lấy từ API nghiệp vụ Order/AfterSale/Payment/Refund theo trạng thái. Không dùng các API Reporting cho trang này.

Tiền dùng số nguyên VNĐ (`long`); không cộng tiền bằng float. Không phát sinh thật thì trả 0/danh sách rỗng; nguồn dữ liệu lỗi hoặc thiếu dữ liệu bắt buộc phải báo lỗi rõ, không giả thành báo cáo 0.

**PaymentRefundModule do chủ dự án phụ trách. Người 3 không sửa code, contract, bảng, migration hoặc gateway trong module đó.** Đọc dữ liệu qua contract do provider cung cấp, không đọc DbContext/repository module khác. Người 3 làm port Reporting và adapter kết nối tại WebAPI; không tự xác nhận đã thu/hoàn. Không làm FE, lợi nhuận, giá vốn hoặc xuất Excel/PDF.

| API | Thống kê gì? |
|---|---|
| GetReportOverview | Tổng doanh thu bán hàng, sửa chữa và sau hoàn |
| GetRevenueTrend | Doanh thu theo ngày/tháng/năm |
| GetOrderStatistics | Số đơn tạo trong kỳ và trạng thái hiện tại |
| GetTopSellingProducts | Sản phẩm bán nhiều nhất |
| GetCategorySales | Số lượng, tiền hàng và tỷ trọng theo danh mục |
| GetBrandSales | Số lượng, tiền hàng và tỷ trọng theo hãng |
| GetRefundStatistics | Hoàn trả hàng, hoàn hủy đơn và các khoản chưa hoàn thành |
| GetCashFlowStatistics | Tiền thực thu, thực hoàn và chênh lệch thu − hoàn |

## 1. GetReportOverview — Tổng quan doanh thu

**API:** `GET /api/admin/reports/overview`

**Mô tả:** cung cấp tổng doanh thu trong kỳ cho dashboard.

**Đầu vào:** FromDate, ToDate.

**Logic nghiệp vụ và cách tính doanh thu bán hàng:**

1. Chỉ lấy Order có Status=DELIVERED và Payment Type=ORDER, RefId=OrderId, Status=SUCCESS, Amount bằng đúng Order.TotalAmount đã chốt. CASH và VNPay cùng phải SUCCESS; CASH PENDING không được tính.
2. Ngày ghi nhận là `SalesRecognizedAt = max(DeliveredAt, PaidAt)`. Chỉ giữ đơn có mốc này trong kỳ. Trả tiền ngày 2, giao ngày 5 thì ghi ngày 5; giao ngày 5, thu CASH ngày 7 thì ghi ngày 7. Không dùng ngày tạo đơn hoặc UpdatedAt thay thế.
3. SalesRevenue = tổng Order.TotalAmount gốc của các đơn đủ điều kiện, mỗi OrderId cộng một lần. Tổng đơn đã gồm giảm giá và ship: không cộng ship/trừ giảm giá thêm. Không dùng giá Catalog hiện tại, không giảm tiền đơn gốc khi có trả hàng.
4. Đơn chưa giao hoặc hủy trước giao không có doanh thu ở đây dù Payment SUCCESS. Các giao dịch đó vẫn thống kê thu/hoàn ở API số 8.
5. Nhiều lần thử Payment không làm tăng doanh thu. Nhiều SUCCESS bất thường vẫn ghi đơn một lần, dùng mốc SUCCESS đủ tiền đầu tiên và báo chủ dự án đối soát. SUCCESS sai số tiền không tự coi là đủ tiền.

**Logic nghiệp vụ và cách tính doanh thu sửa chữa:**

1. Phiếu phải có ít nhất một máy, đọc đầy đủ Items. Với từng máy, đồng thời cần Status=COMPLETED hoặc CANCELLED và DeliveredToCustomerAt khác null. READY_FOR_PICKUP chưa phải bàn giao; máy hủy còn ở cửa hàng cũng chưa đủ.

   ```csharp
   bool allClosedAndDelivered = ticket.Items.Count > 0
       && ticket.Items.All(item =>
           item.DeliveredToCustomerAt.HasValue
           && (item.Status == RepairTicketItemStatus.COMPLETED
               || item.Status == RepairTicketItemStatus.CANCELLED));
   ```

   Đây là minh họa phía AfterSale; Reporting nhận dữ liệu qua contract, không tham chiếu DbModel/enum internal module khác. Không dùng riêng trạng thái chung COMPLETED: phiếu toàn máy hủy đã trả có trạng thái CANCELLED.
2. Mỗi máy có TotalAmount đã chốt, không null/âm. Máy miễn phí hoặc hủy không thu phí ghi 0. Tổng phí phiếu = tổng phí các máy; không cộng thêm tiền header. Không lấy báo giá khách chưa đồng ý hoặc phí bị sửa sau thanh toán.
3. Tổng phí > 0 cần Payment Type=REPAIR, RefId=RepairTicketId, Status=SUCCESS, Amount đúng tổng phí. Không cộng nhiều Payment thiếu tiền để coi là đủ; bản này không hỗ trợ thu nhiều đợt.
4. Ngày ghi nhận là `RepairRecognizedAt = max(lần bàn giao cuối cùng của tất cả máy, PaidAt)`. Chỉ cộng phiếu có mốc trong kỳ. RepairRevenue = tổng phí các phiếu đủ điều kiện, mỗi phiếu một lần.
5. Còn máy chưa trả, đang sửa hoặc chưa chốt phí thì chưa ghi nhận cả phiếu. Tổng phí 0 thì doanh thu 0, không tạo Payment SUCCESS giả. Bản này không ghi nhận riêng từng máy trước khi toàn phiếu hoàn tất.

**Logic nghiệp vụ và cách tính tiền hoàn giảm doanh thu:**

1. Lấy Refund SUCCESS có CompletedAt trong kỳ và gắn với đơn đã từng được ghi nhận doanh thu. RecognizedRevenueRefundAmount = tổng Refund.Amount đủ điều kiện, mỗi RefundId một lần dù có nhiều item trả.
2. Hoàn trả hàng ORDER_RETURN của đơn đã ghi doanh thu được trừ; hoàn một phần chỉ trừ phần thực hoàn. Đơn bán tháng trước, tháng này mới hoàn thì vẫn trừ tháng này.
3. Hoàn ORDER_CANCELATION cho đơn hủy trước giao không trừ doanh thu, vì tiền đơn chưa từng được cộng doanh thu. Khoản này vẫn thống kê ở API số 7 và 8.
4. PENDING/FAILED/CANCELLED chưa trừ. Tiền duyệt trên ReturnTicketItem chưa chứng minh đã chi tiền. Không vừa giảm tiền Order gốc vừa trừ Refund.
5. Loại hoàn/nguồn mâu thuẫn hoặc thiếu liên kết phải báo bất thường, không đoán. Hiện chưa có loại hoàn phí sửa chữa; không suy diễn OrderId=null là hoàn sửa chữa.

**Công thức tổng hợp:**

```text
GrossRevenue = SalesRevenue + RepairRevenue
NetRevenue = GrossRevenue - RecognizedRevenueRefundAmount
```

NetRevenue có thể âm khi hoàn nhiều hàng bán kỳ trước; không ép về 0. Chỉ tiêu này chưa phải lợi nhuận.

**Đầu ra:** SalesRevenue, RepairRevenue, GrossRevenue, RecognizedRevenueRefundAmount, NetRevenue, RecognizedOrderCount, RecognizedRepairCount. Hai trường Count đếm đơn/phiếu có doanh thu dương ghi nhận trong kỳ, không đếm Payment.

**Ví dụ:** bán hàng 2.000.000, sửa chữa 300.000, hoàn hàng đã bán 200.000, hoàn hủy trước giao 500.000 → GrossRevenue=2.300.000, NetRevenue=2.100.000. Khoản 500.000 không trừ doanh thu.

**Dữ liệu cần đọc:** Order cung cấp tiền snapshot, trạng thái và DeliveredAt lưu khi xác nhận giao hàng; AfterSale cung cấp đầy đủ máy, phí chốt và bàn giao; chủ dự án cung cấp Payment/Refund, số tiền, liên kết và mốc SUCCESS. Cần áp dụng migration `ADD_cl_DeliveredAt_tb_Order`: bổ sung ngày giao cho đơn DELIVERED cũ từ UpdatedAt hợp lệ, vì luồng cũ chỉ cập nhật mốc này khi chuyển trạng thái và DELIVERED là trạng thái cuối. Đơn cũ thiếu cả mốc chuyển trạng thái vẫn phải đối soát ngày giao thực tế. Không lấy CreatedAt thay thế. Khóa nguồn gồm Type+RefId; không JOIN Order × Items × Payments × Refunds rồi SUM vì nhân tiền.

## 2. GetRevenueTrend — Doanh thu theo thời gian

**API:** `GET /api/admin/reports/revenue-trend`

**Mô tả:** dữ liệu vẽ biểu đồ doanh thu theo ngày, tháng hoặc năm.

**Đầu vào:** FromDate, ToDate, GroupBy=DAY|MONTH|YEAR (mặc định DAY). Giá trị khác trả 400.

**Logic nghiệp vụ và cách tính:**

1. Tiền bán: chỉ Order DELIVERED có Payment ORDER SUCCESS đúng tổng đơn; cộng TotalAmount gốc mỗi đơn một lần vào mốc `max(DeliveredAt, PaidAt)`. CASH cũng cần SUCCESS, không dùng ngày tạo đơn.
2. Tiền sửa: phiếu có ít nhất một máy; toàn bộ máy COMPLETED/CANCELLED và đã bàn giao, phí từng máy đã chốt không âm, tổng phí dương, Payment REPAIR SUCCESS đúng tổng phí. Cộng mỗi phiếu một lần vào mốc `max(lần bàn giao cuối, PaidAt)`. Còn máy chưa trả/chưa chốt phí chưa ghi nhận; miễn phí đóng góp 0.
3. Tiền hoàn: Refund SUCCESS gắn với đơn đã ghi doanh thu, cộng Amount mỗi RefundId một lần vào CompletedAt. Bao gồm đơn bán kỳ trước; không trừ hoàn đơn hủy trước giao, không trừ khoản còn PENDING.
4. Lọc từng mốc trong FromDate–ToDate rồi nhóm ngày/tháng/năm theo giờ Việt Nam. Mỗi nhóm tính GrossRevenue=SalesRevenue+RepairRevenue và NetRevenue=GrossRevenue−RecognizedRevenueRefundAmount.
5. Điền 0 cho mốc không phát sinh, trả tăng dần thời gian. Nhóm tháng/năm ở đầu/cuối chỉ chứa dữ liệu trong khoảng ngày đã chọn, không mở rộng kỳ.
6. Tổng từng cột biểu đồ phải bằng tổng quan cùng kỳ. Dùng chung hàm nghiệp vụ với tổng quan để không lệch điều kiện, nhưng response là danh sách mốc thay vì một tổng.

**Đầu ra:** danh sách PeriodStart, SalesRevenue, RepairRevenue, GrossRevenue, RecognizedRevenueRefundAmount, NetRevenue.

**Ví dụ:** ngày 1 bán 1.000.000; ngày 2 chỉ hoàn hàng cũ 200.000 → NetRevenue lần lượt 1.000.000 và -200.000; tổng kỳ 800.000.

## 3. GetOrderStatistics — Thống kê đơn hàng

**API:** `GET /api/admin/reports/orders`

**Mô tả:** có bao nhiêu đơn được tạo trong kỳ, hiện các đơn đó ở trạng thái nào.

**Đầu vào:** FromDate, ToDate.

**Logic nghiệp vụ và cách tính:**

1. Lấy Order.CreatedAt trong kỳ, kể cả chưa thanh toán, đang giao và đã hủy. API này lọc ngày TẠO đơn.
2. TotalOrders = số OrderId khác nhau. Nhóm theo Status hiện tại thành OrdersByStatus; trả cả trạng thái có số lượng 0. Tổng Count các trạng thái bằng TotalOrders.
3. PendingOrderValue = tổng TotalAmount của đơn PENDING hoặc APPROVED trong tập này. Đây là giá trị đơn đang chờ, không phải doanh thu.
4. DeliveredAndPaidOrderCount = số đơn trong tập này có Status=DELIVERED và Payment ORDER SUCCESS đúng TotalAmount. Nhiều Payment không tăng số đơn.
5. Trạng thái là trạng thái hiện tại khi gọi, không phải lịch sử tại ToDate. Không lấy các Count này thay số đơn ghi nhận doanh thu ở tổng quan: hai thống kê dùng mốc khác nhau.

**Đầu ra:** TotalOrders, OrdersByStatus (Status, Count), PendingOrderValue, DeliveredAndPaidOrderCount.

**Ví dụ:** tạo 10 đơn, hiện 4 PENDING, 2 SHIPPING, 3 DELIVERED, 1 CANCELLED → TotalOrders=10. Chỉ 2/3 đơn DELIVERED có SUCCESS đủ tiền thì DeliveredAndPaidOrderCount=2.

## 4. GetTopSellingProducts — Sản phẩm bán chạy

**API:** `GET /api/admin/reports/top-products`

**Mô tả:** xếp hạng sản phẩm theo số lượng bán, kèm tiền hàng trước hoàn trả.

**Đầu vào:** FromDate, ToDate, Top (mặc định 5, từ 1 đến 50; ngoài khoảng trả 400).

**Logic nghiệp vụ và cách tính:**

1. Chỉ lấy đơn DELIVERED có Payment ORDER SUCCESS đúng TotalAmount; mốc `max(DeliveredAt, PaidAt)` trong kỳ. Mỗi đơn lấy một lần dù có nhiều lần thử thanh toán. Không lấy mọi đơn chưa hủy.
2. Lấy toàn bộ items, nhóm ProductId. QuantitySold = tổng Quantity, không phải số đơn/số dòng.
3. Tiền dòng = giá bán snapshot × số lượng − giảm giá tiền hàng phân bổ cho dòng. GoodsSalesBeforeRefund = tổng tiền dòng theo sản phẩm. Nếu provider đã cung cấp tiền dòng sau giảm thì dùng trực tiếp, không trừ giảm thêm.
4. Không cộng ship/phí sửa hoặc dùng giá Catalog hiện tại. Nếu cần phân bổ giảm HÀNG, chia theo tỷ lệ tiền dòng trước giảm; làm tròn xuống VNĐ, chia phần dư theo phần lẻ giảm dần, hòa theo ID dòng. Tổng giảm phân bổ phải khớp khoản giảm hàng. Không phân bổ phần giảm ship vào hàng; thiếu tách giảm hàng/ship thì yêu cầu provider, không đoán. Mẫu số 0 mà giảm giá dương là dữ liệu lỗi.
5. Xếp QuantitySold giảm dần, ProductId làm khóa phụ; lấy Top. Chưa trừ số lượng trả/Refund: đây là số bán và tiền hàng TRƯỚC HOÀN, không phải doanh thu ròng sản phẩm.
6. Catalog chỉ cấp tên. Sản phẩm đã xóa vẫn giữ ProductId và tiền dòng, thiếu tên dùng “Không xác định”; nguồn lỗi phải báo lỗi.

**Đầu ra:** ProductId, Name, QuantitySold, GoodsSalesBeforeRefund.

**Ví dụ:** A có số lượng 2 và 3 ở hai đơn đủ điều kiện → QuantitySold=5; B bán 4 chiếc dù nhiều tiền hơn vẫn xếp sau A. Tiền hàng 1.800.000, ship 30.000 → tiền sản phẩm chỉ cộng 1.800.000, dù doanh thu đơn 1.830.000.

## 5. GetCategorySales — Bán hàng theo danh mục

**API:** `GET /api/admin/reports/category-sales`

**Mô tả:** mỗi danh mục bán bao nhiêu sản phẩm, bao nhiêu tiền và chiếm bao nhiêu phần trăm tiền hàng.

**Đầu vào:** FromDate, ToDate.

**Logic nghiệp vụ và cách tính:**

1. Lấy đầy đủ items từ đơn DELIVERED có Payment ORDER SUCCESS đúng tổng đơn, mốc `max(DeliveredAt, PaidAt)` trong kỳ. Mỗi đơn/dòng một lần, không giới hạn Top.
2. Nhóm theo CategoryId của sản phẩm. Mỗi item vào một danh mục thống kê; không cộng lặp cả danh mục cha và con.
3. QuantitySold = tổng Quantity. GoodsSalesBeforeRefund = tổng tiền dòng sau giảm giá tiền hàng. Không cộng ship/phí sửa, không trừ Refund vào danh mục. Tiền dùng snapshot lúc bán, không giá Catalog hiện tại.
4. Nếu chưa có tiền dòng sau giảm, chỉ phân bổ giảm HÀNG theo tỷ lệ tiền dòng trước giảm; làm tròn xuống VNĐ, phần dư chia theo phần lẻ giảm dần, hòa theo ID dòng. Tổng phân bổ khớp giảm hàng. Không dùng giảm ship; thiếu tách giảm hàng/ship phải yêu cầu provider, không đoán.
5. SharePercentage = tiền hàng danh mục / tổng tiền hàng mọi danh mục × 100. Mẫu số 0 trả 0; làm tròn một chữ số thập phân, tổng sau làm tròn có thể lệch nhẹ 100%.
6. Ưu tiên danh mục snapshot lúc bán; nếu dùng Catalog hiện tại thì ghi rõ cơ sở này. Thiếu danh mục/sản phẩm đã xóa vẫn giữ tiền vào CategoryId=null, Name="Không xác định". Catalog lỗi phải báo lỗi nguồn.
7. Sắp tiền hàng giảm dần, CategoryId làm khóa phụ. Tổng tiền danh mục bằng tổng tiền hàng đủ điều kiện, không bắt bằng doanh thu đơn có ship. Đây là giá trị TRƯỚC HOÀN.

**Đầu ra:** CategoryId, Name, QuantitySold, GoodsSalesBeforeRefund, SharePercentage.

**Ví dụ:** Laptop 8.000.000, Phụ kiện 2.000.000 → 80% và 20%. Ship 100.000 không tham gia mẫu số 10.000.000.

## 6. GetBrandSales — Bán hàng theo hãng

**API:** `GET /api/admin/reports/brand-sales`

**Mô tả:** mỗi hãng bán bao nhiêu sản phẩm, bao nhiêu tiền và tỷ trọng tiền hàng. Nhóm riêng theo hãng, không nhóm đồng thời danh mục và hãng.

**Đầu vào:** FromDate, ToDate.

**Logic nghiệp vụ và cách tính:**

1. Lấy đầy đủ items từ đơn DELIVERED có Payment ORDER SUCCESS đúng tổng đơn, mốc `max(DeliveredAt, PaidAt)` trong kỳ. Mỗi đơn/dòng một lần, không giới hạn Top.
2. Nhóm theo BrandId; mỗi item một hãng. QuantitySold = tổng Quantity của nhóm.
3. GoodsSalesBeforeRefund = tổng tiền dòng sau giảm giá tiền hàng. Không cộng ship/phí sửa, không trừ Refund vào hãng, không dùng giá Catalog hiện tại.
4. Nếu chưa có tiền dòng sau giảm, chỉ phân bổ giảm HÀNG theo tỷ lệ tiền dòng trước giảm; làm tròn xuống VNĐ, phần dư chia theo phần lẻ giảm dần, hòa theo ID dòng. Tổng phân bổ khớp giảm hàng. Không dùng giảm ship; thiếu tách giảm hàng/ship phải yêu cầu provider, không đoán.
5. SharePercentage = tiền hàng hãng / tổng tiền hàng mọi hãng × 100. Mẫu số 0 trả 0; làm tròn một chữ số thập phân, tổng sau làm tròn có thể lệch nhẹ 100%.
6. Ưu tiên hãng snapshot lúc bán; nếu dùng Catalog hiện tại thì ghi rõ cơ sở này. Thiếu hãng/sản phẩm đã xóa vẫn giữ tiền vào BrandId=null, BrandName="Không xác định". Catalog lỗi phải báo lỗi nguồn.
7. Sắp tiền hàng giảm dần, BrandId làm khóa phụ. Tổng tiền hãng bằng tổng tiền hàng đủ điều kiện, không bắt bằng doanh thu đơn có ship. Đây là giá trị TRƯỚC HOÀN.

**Đầu ra:** BrandId, BrandName, QuantitySold, GoodsSalesBeforeRefund, SharePercentage.

**Ví dụ:** Samsung 3.000.000, Apple 2.000.000 → 60% và 40%. Ship 100.000 không tham gia mẫu số 5.000.000.

## 7. GetRefundStatistics — Thống kê hoàn tiền

**API:** `GET /api/admin/reports/refunds`

**Mô tả:** tiền đã hoàn do trả hàng, do hủy đơn, phần giảm doanh thu và các khoản chưa hoàn thành.

**Đầu vào:** FromDate, ToDate.

**Logic nghiệp vụ và cách tính:**

1. Lấy Refund SUCCESS có CompletedAt trong kỳ. Cộng Amount mỗi RefundId một lần dù phiếu trả nhiều item; không dùng tiền duyệt ReturnTicketItem để coi là đã hoàn.
2. ORDER_RETURN là hoàn trả hàng, liên kết ReturnTicketId và đơn nguồn; cộng thành SuccessfulReturnRefundAmount. ORDER_CANCELATION là hoàn hủy đơn, liên kết OrderId; cộng thành CancelledOrderRefundAmount. Tên enum giữ đúng cách viết hiện tại trong code.
3. TotalSuccessfulRefundAmount = SuccessfulReturnRefundAmount + CancelledOrderRefundAmount. Hoàn một phần cộng đúng phần thực hoàn.
4. RecognizedRevenueRefundAmount chỉ cộng khoản SUCCESS gắn với đơn đã ghi doanh thu: đã DELIVERED và Payment ORDER SUCCESS đủ tiền. Bao gồm đơn bán kỳ trước; không trừ hoàn đơn hủy trước giao. Khoản hoàn hủy vẫn nằm trong tổng thực hoàn ở bước 3.
5. Lấy riêng Refund PENDING/FAILED/CANCELLED có CreatedAt trong kỳ, nhóm theo Type/Status để trả Count/Amount. PendingRefundAmount = tổng Amount nhóm PENDING; chưa phải thực hoàn, không giảm doanh thu.
6. Response tách SuccessfulRefundsInPeriod (lọc ngày hoàn) và NonSuccessfulRefundsCreatedInPeriod (lọc ngày tạo, trạng thái hiện tại). Không cộng hai tập rồi gọi là số phiếu tạo trong kỳ; không phục dựng trạng thái tại ToDate.
7. Type null, thiếu CompletedAt ở SUCCESS, thiếu liên kết hoặc loại hoàn mâu thuẫn nguồn phải báo bất thường để đối soát, không bỏ âm thầm làm sai tổng. Chưa có loại hoàn sửa chữa, không suy diễn OrderId=null là hoàn sửa.
8. Chỉ đọc kết quả do chủ dự án cung cấp; không tạo/xác nhận Refund hoặc gọi gateway trong Reporting.

**Đầu ra:** SuccessfulReturnRefundAmount, CancelledOrderRefundAmount, TotalSuccessfulRefundAmount, RecognizedRevenueRefundAmount, PendingRefundAmount; hai danh sách nhóm ở bước 6 gồm Type, Status, Count, Amount.

**Ví dụ:** hoàn hàng đã bán SUCCESS 300.000; hoàn hủy trước giao SUCCESS 200.000; khoản PENDING 100.000 → tổng thực hoàn 500.000, tiền giảm doanh thu 300.000, chờ hoàn 100.000.

## 8. GetCashFlowStatistics — Thống kê thu và hoàn tiền

**API:** `GET /api/admin/reports/cash-flow`

**Mô tả:** đã thu bao nhiêu, đã hoàn bao nhiêu và chênh lệch trong kỳ. Bao gồm thu/hoàn của đơn hủy. Chênh lệch này không gọi là doanh thu/lợi nhuận; chỉ phản ánh Payment/Refund, không phải toàn bộ dòng tiền cửa hàng.

**Đầu vào:** FromDate, ToDate.

**Logic nghiệp vụ và cách tính:**

1. Lấy Payment SUCCESS có CompletedAt (mốc thu thành công) trong kỳ. CASH cũng cần SUCCESS; PENDING/FAILED/CANCELLED không tính. Không yêu cầu Order DELIVERED hoặc Repair đã bàn giao vì đây là thống kê thực thu.
2. Tổng Payment.Amount Type=ORDER thành OrderCollectedAmount, gồm đơn chưa giao hoặc sau đó hủy. Tổng Amount Type=REPAIR thành RepairCollectedAmount, gồm phiếu chưa bàn giao. Mỗi PaymentId cộng một lần, không nhân theo item.
3. Nếu thực tế có hai Payment SUCCESS thu tiền cùng một nguồn thì cộng cả hai giao dịch vào thực thu và báo bất thường cho chủ dự án. Khác doanh thu, không gộp theo OrderId để giấu khoản thu trùng; Reporting không tự hoàn tiền.
4. Lấy Refund SUCCESS có CompletedAt trong kỳ, không yêu cầu đơn đã ghi doanh thu. ORDER_RETURN cộng thành ReturnRefundAmount, ORDER_CANCELATION thành CancellationRefundAmount. Mỗi RefundId cộng Amount một lần; PENDING/FAILED/CANCELLED không phải thực hoàn.
5. Tính:

   ```text
   TotalCollectedAmount = OrderCollectedAmount + RepairCollectedAmount
   TotalRefundedAmount = ReturnRefundAmount + CancellationRefundAmount
   NetCollectedAmount = TotalCollectedAmount - TotalRefundedAmount
   ```

6. Lọc ngày thu và ngày hoàn độc lập. Tháng 11 thu, tháng 12 hoàn thì tháng 12 chỉ có khoản hoàn đó, không kéo tiền thu tháng 11 vào. NetCollectedAmount có thể âm, không ép về 0.
7. Thiếu mốc SUCCESS không dùng CreatedAt/UpdatedAt thay thế. Type không xác định phải báo bất thường, không bỏ giao dịch mà vẫn khẳng định tổng đầy đủ. Hiện Refund chỉ có hai loại đơn hàng; khi có hoàn phí sửa chữa cần chủ dự án cung cấp phân loại/contract tương ứng.

**Đầu ra:** OrderCollectedAmount, RepairCollectedAmount, TotalCollectedAmount, ReturnRefundAmount, CancellationRefundAmount, TotalRefundedAmount, NetCollectedAmount; SuccessfulPaymentCount và SuccessfulRefundCount đếm giao dịch tương ứng.

**Ví dụ:** đơn A thu 500.000 rồi hủy trước giao và hoàn đủ cùng kỳ → thực thu 500.000, thực hoàn hủy 500.000, chênh lệch 0. API doanh thu không cộng/trừ A, doanh thu A vẫn 0.

Ví dụ khác: thu trước 700.000 cho đơn SHIPPING → API này ghi thu 700.000, API doanh thu chưa ghi nhận. Giao thành công kỳ sau thì kỳ sau ghi doanh thu theo mốc giao, không ghi thu lần nữa nếu không có Payment mới.
