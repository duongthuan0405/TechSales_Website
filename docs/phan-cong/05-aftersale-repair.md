# Người 2 — Sửa chữa và bảo hành

## Phạm vi công việc

Khách hoặc đại diện mang máy tới cửa hàng. Staff tra serial, lập phiếu nhiều máy, kiểm tra/báo giá từng máy, ghi nhận khách đồng ý, sửa và bàn giao. WARRANTY và REPAIR dùng chung luồng.

**Bạn làm nghiệp vụ Repair và dữ liệu phí trong AfterSale. Chủ dự án làm phần Payment.** Không sửa PaymentRefundModule, không tạo port đọc Payment, adapter thu tiền hoặc UC tạo/xác nhận Payment. Giữ IRepairPaymentQuery hiện có và hoàn thiện dữ liệu phí để chủ dự án ghép.

Không làm FE, ảnh, thông báo, chi tiết gửi hãng, máy ngoài hệ thống, thu riêng từng máy hoặc nhiều đợt. Không tự đặt hạn bảo hành chưa có dữ liệu chính sách; staff chốt WARRANTY/REPAIR sau kiểm tra.

| Dữ liệu | Ý nghĩa |
|---|---|
| CustomerId | Chủ hàng do BE xác định từ đơn mua |
| ContactName / ContactPhone / ContactNote | Người mang máy/người liên lạc, có thể khác chủ |
| RepairTicket | Một phiếu nhiều máy cùng chủ, có thể khác đơn |
| RepairTicketItem.OrderId | Đơn gốc của chiếc tương ứng |
| TotalAmount của item | Phí máy đó: null chưa chốt, 0 miễn phí, dương có thu |
| DeliveredToCustomerAt | Đã thực giao lại chiếc đó, không phải chỉ sửa xong |

Contact không làm đổi chủ hoặc tự mở quyền xem/thanh toán. ContactName bắt buộc tối đa 150, ContactPhone bắt buộc tối đa 30; trim và chặn chuỗi trắng. Note tùy chọn. Danh sách máy cố định sau tạo trong bản này.

## Các API cần làm

Các mục trong bảng này là API HTTP cho FE gọi; controller đặt route theo quy ước dự án. Mỗi UC có đủ Input, Output, Handler, Validator. Thao tác ghi chỉ Staff, Business Admin, Technical Admin; khách chỉ xem phiếu mình. Actor lấy từ token, timestamp từ server.

| Tính năng | Mục đích |
|---|---|
| LookupAfterSaleSerial (dùng chung) | Tìm đơn/chủ hàng từ serial, người Return sở hữu |
| CreateRepairTicket | Tiếp nhận một hoặc nhiều máy |
| ReviewRepairItem | Kiểm tra, chọn WARRANTY/REPAIR, báo giá |
| ApproveRepairQuote | Ghi nhận khách đồng ý phương án từng máy |
| StartRepairItem | Bắt đầu sửa máy đã được đồng ý |
| FinishRepairItem | Ghi nhận sửa xong, chờ khách nhận |
| GetRepairBilling | API HTTP để staff xem phí từng máy, tổng phí và điều kiện thanh toán |
| DeliverRepairItems | Bàn giao máy sửa xong; đợt này chạy nhánh miễn phí |
| CancelRepairItem | Hủy tiếp nhận một máy trước chấp thuận/sửa |
| DeliverCancelledRepairItems | Trả lại máy đã hủy nhưng còn tại cửa hàng |
| GetRepairTickets / GetRepairTicketById | Xem danh sách và chi tiết |

## Contract nội bộ cần cung cấp

| Contract | Bên cung cấp | Bên gọi | Người thực hiện |
|---|---|---|---|
| IRepairPaymentQuery.GetAsync (đã có) | AfterSale | Payment qua tích hợp WebAPI | Người Repair hoàn thiện implementation trong AfterSale; chủ dự án phụ trách phần Payment/tích hợp |

Contract là interface công khai tại `AfterSaleModule/Contracts`, được module khác gọi qua tích hợp nội bộ; không phải route HTTP và không cần controller riêng. API GetRepairBilling phục vụ màn hình staff; contract IRepairPaymentQuery phục vụ Payment. Hai bên dùng chung rule tính phí nhưng output khác nhau: API có chi tiết/lý do, contract hiện trả CustomerId và Amount. Không tạo thêm contract trùng hoặc port/adapter gọi Payment trong task này.

## 1. LookupAfterSaleSerial — Dùng tra cứu chung

**Mô tả:** staff tra serial trên máy để xác định đúng sản phẩm, đơn mua và chủ hiện tại trước khi nhận sửa.

**Đầu vào:** SerialNumber; ProductId khi cần phân biệt nhiều sản phẩm trùng chuỗi serial.

**Logic nghiệp vụ:**

1. Dùng lookup do người Return triển khai, thống nhất output để tái sử dụng; không viết bộ tra cứu hoặc contract trùng.
2. Dùng lần bán hiện tại đã giao, không lấy người mua đầu tiên khi hàng đã trả rồi bán lại. Lần bán mới chưa giao không được quay lại nhận chủ cũ.
3. Chặn máy đã nhận trả, đang ở Return/Repair hoặc đã hủy sửa nhưng chưa giao lại. Contact không được thay làm chủ; staff vẫn đối chiếu người mang máy.
4. Không tìm thấy trả danh sách rỗng; nhiều ứng viên thì staff chọn đúng ProductId. CanRepair chỉ là điều kiện hệ thống, chưa quyết định loại bảo hành.
5. Lookup không tăng tồn hoặc gọi Payment.

**Đầu ra:** ProductId, SerialNumber, OrderId, CustomerId, CanRepair, lý do chặn và phiếu đang giữ máy nếu có.

## 2. CreateRepairTicket — Nhận nhiều máy

**Mô tả:** lập một phiếu tiếp nhận máy của cùng chủ, ghi tình trạng khi nhận để kiểm tra sau.

**Đầu vào:** ContactName, ContactPhone, ContactNote?, Note?; Items gồm ProductId, SerialNumber, ProblemDescription, ReceivedCondition. Ít nhất một máy.

**Logic nghiệp vụ:**

1. BE tra lại từng serial và tự xác định OrderId/CustomerId. Không để FE quyết định chủ/đơn, giá, RepairType, Status hoặc CreatedBy.
2. Tất cả máy cùng CustomerId nhưng có thể thuộc các đơn DELIVERED khác nhau. Khác chủ thì tách phiếu. Mỗi item phải là serial đã bán trong đơn xác định.
3. Chặn máy trùng input và đang được phiếu khác giữ, kể cả CANCELLED chưa có DeliveredToCustomerAt. Khóa serial và kiểm tra lại khi ghi; filtered index active chỉ hỗ trợ, không thay kiểm tra máy hủy chưa trả.
4. Tạo header và toàn bộ items trong một transaction; một máy lỗi thì không tạo một phần. Từng máy CHECKING; RepairType, kết quả, phương án, phí và mốc chấp thuận/bàn giao chưa có để null.
5. Không thêm/bớt máy sau tạo trong bản tối thiểu. Máy vẫn SOLD, không đưa vào tồn bán được hoặc dùng OrderReservation để nhận sửa.

**Đầu ra:** 201, TicketId, CustomerId, contact, từng máy với OrderId gốc và trạng thái CHECKING.

**Ví dụ:** A có hai máy mua ở hai đơn khác nhau → được chung một phiếu Repair. Một máy của A và một máy của B → phải tách.

## 3. ReviewRepairItem — Kiểm tra và báo giá

**Mô tả:** staff ghi kết quả kiểm tra, chọn sửa chữa/bảo hành và phí cho từng máy. Nhập báo giá chưa có nghĩa được phép sửa hoặc đã thu tiền.

**Đầu vào:** RepairTicketId, RepairTicketItemId, RepairType, CheckingResult, SolutionDescription, TotalAmount.

**Logic nghiệp vụ:**

1. Item đúng phiếu, còn CHECKING, chưa CustomerApprovedAt. Chặn sửa báo giá khi đã chấp thuận, IN_PROGRESS, READY_FOR_PICKUP, COMPLETED hoặc CANCELLED.
2. RepairType chỉ WARRANTY hoặc REPAIR. Bắt buộc kết quả kiểm tra và phương án rõ ràng. Staff quyết định loại dựa trên kiểm tra/chính sách, không suy đoán thời hạn bảo hành chưa có dữ liệu.
3. TotalAmount bắt buộc khi chốt báo giá: WARRANTY bắt buộc bằng 0, REPAIR bắt buộc lớn hơn 0. Null nghĩa là chưa chốt, không tự đổi thành 0. Máy hủy hợp lệ trước sửa có phí 0 và được xử lý riêng theo trạng thái CANCELLED.
4. Lưu báo giá, giữ trạng thái CHECKING; chưa ghi chấp thuận, bắt đầu sửa hoặc đã thanh toán. Cho phép cập nhật báo giá trước chấp thuận, sau chấp thuận phải khóa phí/phương án.

**Đầu ra:** item có loại sửa, kết quả, phương án, phí; trạng thái CHECKING và tổng tạm tính phiếu.

**Ví dụ:** máy A bảo hành miễn phí ghi 0; máy B chưa kiểm tra để null → tổng phiếu chưa đủ điều kiện thu, không được coi chỉ có phí A là 0.

## 4. ApproveRepairQuote — Ghi nhận khách đồng ý

**Mô tả:** staff ghi nhận chủ hoặc đại diện được chủ đồng ý đã chấp thuận phương án/giá máy đó.

**Đầu vào:** RepairTicketId, RepairTicketItemId. Không nhận lại giá để thay báo giá.

**Logic nghiệp vụ:**

1. Item CHECKING, đã có RepairType, CheckingResult, SolutionDescription và TotalAmount không null/âm. Máy miễn phí vẫn cần đồng ý phương án.
2. Staff phải xác nhận thực tế việc đồng ý trước khi gọi. Chỉ có contact trong phiếu không chứng minh chủ đã ủy quyền hoặc đã đồng ý.
3. Server ghi CustomerApprovedAt và CustomerApprovalRecordedBy từ token. Từ đây không cho ReviewRepairItem đổi phí/phương án, không cho hủy trước sửa để xóa phí chốt.
4. Request lặp cùng item đã chấp thuận giữ mốc/người ghi nhận cũ. Chưa tự chuyển IN_PROGRESS và chưa xác nhận đã thanh toán.

**Đầu ra:** item, phương án/phí đã khóa, thời điểm và người ghi nhận chấp thuận.

## 5. StartRepairItem — Bắt đầu sửa

**Mô tả:** đưa một máy đã được chấp thuận vào sửa thực tế, độc lập với các máy khác cùng phiếu.

**Đầu vào:** RepairTicketId, RepairTicketItemId.

**Logic nghiệp vụ:**

1. Item đúng phiếu, CHECKING, báo giá đầy đủ và CustomerApprovedAt khác null. Thiếu chấp thuận thì chặn kể cả phí 0.
2. Chuyển IN_PROGRESS; không sửa phí/phương án đã khóa. Bản này không bắt buộc thu tiền trước khi bắt đầu sửa.
3. Không nhảy ngược từ READY_FOR_PICKUP/COMPLETED/CANCELLED. Gọi lặp khi đã IN_PROGRESS trả kết quả hiện tại, không lặp tác động.

**Đầu ra:** item IN_PROGRESS và trạng thái chung tính lại từ toàn bộ máy.

## 6. FinishRepairItem — Sửa xong, chờ nhận

**Mô tả:** ghi nhận đã hoàn thành công việc sửa máy, nhưng máy vẫn ở cửa hàng chờ bàn giao.

**Đầu vào:** RepairTicketId, RepairTicketItemId, SolutionDescription mô tả kết quả thực hiện.

**Logic nghiệp vụ:**

1. Chỉ item IN_PROGRESS; ghi kết quả thực hiện, chuyển READY_FOR_PICKUP, ghi RepairFinishedAt bằng server.
2. Không đổi TotalAmount đã chấp thuận và không ghi DeliveredToCustomerAt/COMPLETED ở bước này. Sửa xong khác với khách đã nhận máy.
3. Request lặp cùng kết quả giữ RepairFinishedAt cũ. Nội dung khác sau đã hoàn thành không âm thầm ghi đè bằng API này.

**Đầu ra:** item READY_FOR_PICKUP, kết quả thực hiện, mốc sửa xong và trạng thái chung.

## 7. GetRepairBilling — API xem phí sửa chữa

**Loại:** API HTTP cho staff xem phí; không phải contract Payment gọi.

**Mô tả:** trả phí từng máy, tổng phí và lý do chưa đủ điều kiện thanh toán. API chỉ đọc, không tạo hoặc xác nhận thu tiền.

**Đầu vào:** RepairTicketId.

**Logic nghiệp vụ và cách tính:**

1. Đọc đầy đủ items, không tính trên một trang hoặc chỉ máy khớp bộ lọc. Phiếu rỗng, còn máy TotalAmount=null hoặc âm thì AmountPayable=null, ReadyToPay=false và trả lý do.
2. Máy không hủy cần phương án hợp lệ và CustomerApprovedAt. Máy hủy hợp lệ trước chấp thuận/sửa có phí 0; không yêu cầu chấp thuận phương án của máy đã hủy.
3. Khi mọi máy đã chốt hợp lệ: AmountPayable = tổng TotalAmount từng máy. Không cộng header và chi tiết hai lần, không lấy tổng FE gửi lên. Dùng cộng có kiểm tra tràn số.
4. Tổng dương chỉ ReadyToPay=true khi mọi máy không hủy đã READY_FOR_PICKUP/COMPLETED và có RepairFinishedAt; còn máy đang sửa thì AmountPayable=null, trả lý do RepairNotFinished. Tổng 0 hợp lệ là miễn phí, ReadyToPay=false, AmountPayable=0, không cần Payment giả.
5. Dùng chung rule với contract IRepairPaymentQuery mô tả ngay bên dưới, tránh API báo chưa được thu nhưng contract lại trả số tiền đủ điều kiện.
6. Hiện RepairTicketBillingRules chỉ kiểm tra rỗng/null/âm và cộng phí; cần bổ sung kiểm tra điều kiện chấp thuận trong nghiệp vụ khi triển khai, không khẳng định query hiện tại đã đầy đủ.
7. Chủ dự án dùng type=REPAIR, refId=RepairTicketId để ghép Payment. Người Repair không tạo contract trong Payment, port đọc Payment hoặc API tạo/xác nhận thu.

**Đầu ra:** phí từng máy, tổng tạm tính, ReadyToPay, AmountPayable hoặc null và lý do chưa đủ điều kiện.

**Ví dụ:** A bảo hành miễn phí đã sửa xong; B sửa 200.000 đã sửa xong; cả hai đã đồng ý; C hủy hợp lệ phí 0 → AmountPayable=200.000. Nếu A/B còn đang sửa, chưa đồng ý hoặc chưa chốt phí thì chưa được thu.

**Staff khởi tạo thu tiền:** gọi POST /api/admin/payments với type=REPAIR, refId=RepairTicketId và transactionMethodId của CASH/VNPay. BE lấy phí/chủ từ contract, không nhận lại số tiền. Không tự tạo Payment; request tạo lặp khi đã có PENDING bị chặn. CASH xác nhận sau thực thu; VNPay gọi API checkout quản trị dùng chung để mở link.

### Contract: IRepairPaymentQuery.GetAsync — Dữ liệu cho Payment

**Loại:** contract đọc nội bộ đã có tại AfterSaleModule/Contracts. Không tạo API HTTP cho chức năng contract này. Người Repair hoàn thiện RepairPaymentQuery trong AfterSale; chủ dự án sử dụng/tích hợp từ Payment.

**Đầu vào:** repairId, chính là RepairTicketId.

**Logic nghiệp vụ:** đọc đầy đủ máy và áp dụng cùng điều kiện phí/chấp thuận tại GetRepairBilling: mọi máy có phí chốt không âm; máy không hủy phải được chấp thuận; máy hủy hợp lệ phí 0. Không nhận số tiền từ caller, không đọc DB Payment hoặc tự ghi đã thu.

**Đầu ra:** không có phiếu trả null; có phiếu trả CustomerId và Amount. Amount=null nếu chưa đủ điều kiện, Amount=0 nếu toàn phiếu miễn phí hợp lệ, Amount dương bằng tổng phí hợp lệ. Giữ chữ ký contract hiện có, không thay bằng DTO HTTP của GetRepairBilling.

## 8. DeliverRepairItems — Bàn giao máy sửa xong

**Mô tả:** staff giao thực tế máy sửa xong; phiếu miễn phí bỏ qua Payment, phiếu có phí phải xác minh đã thu đủ tiền.

**Đầu vào:** RepairTicketId, danh sách RepairTicketItemId thực giao. Danh sách không rỗng, không trùng.

**Logic nghiệp vụ:**

1. Kiểm tra toàn bộ danh sách trước khi ghi: đúng phiếu, items READY_FOR_PICKUP. Các item đã COMPLETED và có mốc giao được coi là gọi lặp, giữ nguyên dữ liệu.
2. Toàn phiếu chốt phí hợp lệ. Nếu tổng dương, phải sửa xong toàn bộ máy không hủy và gọi IAfterSaleFinancialStatus để kiểm tra Payment REPAIR/SUCCESS đúng RepairTicketId, đúng tổng phí. Thiếu/sai tiền, còn PENDING hoặc provider lỗi thì không bàn giao. Không nhận boolean đã trả tiền từ FE.
3. Staff đối chiếu người nhận, server ghi DeliveredToCustomerAt và chuyển items được giao thành COMPLETED. Có thể giao các máy sẵn sàng ở những ngày khác nhau nếu toàn phiếu đã chốt miễn phí; máy chưa sửa xong vẫn giữ tiến độ riêng.
4. Không đổi tồn kho. Chỉ ghi CompletedAt header khi tất cả máy đã kết thúc và bàn giao, không ghi ngay khi máy đầu tiên xong.
5. Kiểm tra toàn phiếu: Items không rỗng và mọi item có DeliveredToCustomerAt, Status là COMPLETED hoặc CANCELLED. Nếu tất cả đều CANCELLED thì trạng thái chung CANCELLED; nếu có máy COMPLETED thì chung COMPLETED. Lần bàn giao cuối dùng làm mốc hoàn tất toàn phiếu, retry không ghi mốc mới.
6. Tích hợp tài chính qua port AfterSale, adapter WebAPI và contract đọc PaymentRefund; không đọc DB Payment trực tiếp hoặc tự xác nhận đã thu tiền.

**Đầu ra:** máy đã giao, máy còn giữ, mốc bàn giao và trạng thái chung.

**Ví dụ:** A/B đều bảo hành miễn phí, A xong trước thì có thể giao A, phiếu chưa COMPLETED. Phiếu có tổng phí 200.000 thì cần sửa xong toàn bộ, thu đủ 200.000 rồi mới bàn giao; giao hết mới hoàn tất.

## 9. CancelRepairItem — Hủy một máy trước sửa

**Mô tả:** khách không tiếp tục một máy khi chưa chấp thuận phương án, không ảnh hưởng các máy khác.

**Đầu vào:** RepairTicketId, RepairTicketItemId, CancellationReason, xác nhận đã thực trả máy hay chưa.

**Logic nghiệp vụ:**

1. Chỉ CHECKING, chưa CustomerApprovedAt, chưa bắt đầu sửa. Không cho hủy từ IN_PROGRESS/READY_FOR_PICKUP/COMPLETED hoặc dùng hủy để xóa phí đã chấp thuận.
2. Ghi Status=CANCELLED, TotalAmount=0, CancellationReason, CancelledBy, CancelledAt. Bổ sung các trường dấu vết còn thiếu trên item khi triển khai; không xóa item khỏi phiếu.
3. Nếu đã thực trả thì ghi DeliveredToCustomerAt bằng server. Chưa trả để null; máy vẫn đang được cửa hàng giữ và bị chặn nhận vào phiếu mới.
4. Máy khác không đổi trạng thái/phí. Request lặp giữ dấu vết hủy; việc trả máy sau đó dùng DeliverCancelledRepairItems.

**Đầu ra:** item CANCELLED, lý do/người/thời điểm hủy, đã/chưa trả máy và trạng thái chung.

## 10. DeliverCancelledRepairItems — Trả máy đã hủy

**Mô tả:** ghi nhận thực trả những máy đã hủy sửa nhưng còn tại cửa hàng.

**Đầu vào:** RepairTicketId, danh sách RepairTicketItemId đã thực trả. Danh sách không rỗng, không trùng.

**Logic nghiệp vụ:**

1. Mọi item đúng phiếu và CANCELLED. Không dùng API này cho máy đang sửa hoặc chờ nhận sau sửa; kiểm tra cả danh sách trước ghi.
2. Ghi DeliveredToCustomerAt cho item chưa trả; giữ Status=CANCELLED và phí 0. Request lặp giữ mốc cũ.
3. Không thu tiền, không tăng tồn. Máy hủy chưa giao vẫn giữ quyền chiếm serial trong nghiệp vụ dù không nằm trong filtered index active.
4. Tính trạng thái chung trên toàn bộ máy: tất cả hủy và đã trả thì CANCELLED; còn máy sửa thì theo tiến độ của toàn phiếu. Nếu đây là lần bàn giao cuối cùng, cập nhật mốc hoàn tất header theo quy tắc kết thúc toàn phiếu.

**Đầu ra:** máy đã trả, máy hủy còn chờ và trạng thái chung.

## 11. GetRepairTickets / GetRepairTicketById — Xem phiếu

**Mô tả:** quản lý tìm kiếm/theo dõi tiến độ, khách xem máy của mình đang ở bước nào.

**Đầu vào:** chi tiết nhận TicketId; danh sách nhận pageNumber/pageSize, trạng thái chung/từng máy, customerId, contactPhone, serialNumber và khoảng CreatedAt.

**Logic nghiệp vụ:**

1. Quản lý xem theo role; API khách lọc CustomerId từ token, không mở quyền bằng customerId nhập lên hoặc số điện thoại contact.
2. Filter trước count và phân trang. Khi lọc trạng thái từng máy/serial, chọn các phiếu có máy phù hợp nhưng trạng thái chung vẫn phải tính từ TOÀN BỘ items, không chỉ phần máy khớp bộ lọc.
3. Sắp CreatedAt giảm dần, Id làm khóa phụ. Chi tiết trả đầy đủ máy/đơn/phương án/phí/chấp thuận/bàn giao; phí null hiển thị chưa chốt, không đổi thành miễn phí.
4. RepairTicket.Status hiện là thuộc tính tính từ items, không phải cột DB. Phải thiết kế truy vấn lọc trước phân trang đúng với rule, không tải một trang rồi mới lọc hoặc thêm cột trạng thái chung để né bài toán.
5. Áp dụng RepairTicketStatusRules đúng thứ tự trên toàn bộ máy:

   | Điều kiện, xét theo thứ tự | Status chung |
   |---|---|
   | Không có máy (trường hợp dữ liệu cần xử lý, tạo mới không cho phép) | CHECKING |
   | Tất cả CANCELLED và có mốc trả khách | CANCELLED |
   | Tất cả COMPLETED/CANCELLED và có mốc trả khách | COMPLETED |
   | Mỗi máy đã kết thúc và giao, hoặc READY_FOR_PICKUP, hoặc CANCELLED chờ trả | READY_FOR_PICKUP |
   | Tất cả CHECKING | CHECKING |
   | Các trường hợp còn lại | IN_PROGRESS |

6. Không đọc DB Payment hoặc trả cờ đã thu tiền giả. Contact chỉ là thông tin liên lạc, không mở quyền xem.

**Đầu ra:** danh sách phân trang với totalCount; hoặc chi tiết header/contact và đầy đủ items, đơn gốc, tình trạng tiếp nhận, phương án, phí, chấp thuận, kết quả sửa, mốc bàn giao/hủy và trạng thái chung.

**Ví dụ:** A COMPLETED đã giao, B CANCELLED chưa trả → chung READY_FOR_PICKUP, chưa COMPLETED. Trả B xong → chung COMPLETED. Nếu cả A/B đều hủy và trả hết → chung CANCELLED.

## Cách triển khai và bàn giao

Đọc RepairTicketDbModel, RepairTicketItemDbModel, RepairTicketStatusRules, RepairTicketBillingRules và IRepairPaymentQuery hiện có, không dựng lại Request/Result. Rule ở Domain/Rules; lưu header/items trong transaction, khóa và kiểm tra lại trạng thái khi cập nhật. Thống nhất phần lookup với người Return, không sửa Return* ngoài phần đã phối hợp.

Port mô tả nhu cầu bên gọi tại AfterSale/Application/Ports; contract là khả năng công khai của module cung cấp. Adapter tại TechSalesBE.WebAPI/Integration nối port với contract và được đăng ký DI tại IntegrationRegistration.cs. Người làm luồng gọi sở hữu adapter. Chủ dự án đã nối IAfterSaleFinancialStatus với contract PaymentRefund để kiểm tra thực thu; người Repair tái sử dụng, không sửa nghiệp vụ thu tiền.

Ưu tiên tạo/xem → báo giá/chấp thuận → sửa xong → query phí → staff khởi tạo thu tiền → bàn giao/hủy. Kiểm tra ít nhất: nhiều máy cùng khách khác đơn, khác chủ, trùng serial đồng thời, null/0/phí dương, khóa báo giá, chặn thu khi chưa chấp thuận hoặc chưa sửa xong, bàn giao từng phần, hủy chưa trả, trạng thái chung và lọc trước phân trang. Phiếu miễn phí phải chạy hết vòng đời; phiếu có phí chỉ bàn giao sau khi kiểm tra Payment SUCCESS đúng phiếu và toàn bộ số tiền. Bàn giao request/response mẫu, contract phí, lỗi và test đã chạy; không áp migration làm mất dữ liệu cũ.
