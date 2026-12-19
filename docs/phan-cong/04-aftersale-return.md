# Người 1 — Tiếp nhận và xử lý trả hàng

## Phạm vi công việc

Khách hoặc người đại diện mang hàng tới cửa hàng. Staff tra serial, xác định đơn và chủ hàng, lập phiếu, kiểm tra từng chiếc, duyệt tiền theo hàng và nhận lại kho hoặc trả hàng bị từ chối.

**Bạn làm nghiệp vụ hàng hóa của Return. Refund do chủ dự án làm.** Không sửa PaymentRefundModule; không tạo port/adapter gọi Refund, API tạo khoản hoàn hoặc xác nhận đã hoàn tiền. Không nhận cờ “đã hoàn tiền” từ FE để đóng phiếu.

Không làm FE, ảnh, thông báo; không tự đặt chính sách 7/15/30 ngày. Staff đánh giá chính sách khi kiểm tra. Tiền được duyệt không gồm phí ship; không tự khôi phục voucher.

| Dữ liệu | Ý nghĩa |
|---|---|
| CustomerId | Chủ hàng xác định từ đơn đã mua, BE tự tìm |
| ContactName / ContactPhone / ContactNote | Người mang hàng/người liên lạc, có thể khác chủ hàng |
| ReturnTicket | Một phiếu thuộc một đơn, một chủ hàng |
| ReturnTicketItem | Một chiếc cụ thể, xác định bằng ProductId và SerialNumber |
| RefundAmount của item | Tiền được duyệt cho chiếc đó, chưa chứng minh đã hoàn tiền |

Contact không làm đổi chủ hàng, không tự được quyền xem online hoặc nhận tiền hoàn. ContactName bắt buộc, tối đa 150 ký tự; ContactPhone bắt buộc, tối đa 30; trim và chặn chuỗi trắng. Note tùy chọn.

## Các API cần làm

Các mục trong bảng này là API HTTP cho FE gọi; controller đặt route theo quy ước dự án. Mỗi UC có đủ Input, Output, Handler, Validator. Các thao tác ghi chỉ Staff, Business Admin, Technical Admin thực hiện; khách chỉ được xem phiếu của chính mình. Actor lấy từ token, timestamp lấy từ server.

| Tính năng | Mục đích |
|---|---|
| LookupAfterSaleSerial | Tra serial, đơn mua và chủ hàng; dùng chung với Repair |
| CreateReturnTicket | Tiếp nhận hàng, lập phiếu kiểm tra |
| ReviewReturnTicket | Chấp nhận/từ chối từng chiếc, tính tiền được duyệt |
| ProcessReturnInventory | Nhận hàng được chấp nhận về kho |
| DeliverRejectedReturnItems | Trả hàng bị từ chối cho người mang tới |
| CancelReturnTicket | Hủy tiếp nhận trước khi chốt kiểm tra |
| GetReturnTickets / GetReturnTicketById | Xem danh sách và chi tiết |
| CompleteReturnTicket | Đóng phiếu không còn việc hàng hóa và không phải chi tiền |

## Contract nội bộ cần cung cấp

| Contract/chức năng | Bên cung cấp | Bên gọi | Người thực hiện |
|---|---|---|---|
| GetReturnRefundSummary | AfterSale | Refund | Người Return tạo contract và implementation trong AfterSale; chủ dự án nối bên Refund |

Contract là interface công khai tại `AfterSaleModule/Contracts`, được module khác gọi qua tích hợp nội bộ; không phải route HTTP và không cần controller riêng. `GetReturnRefundSummary` là tên chức năng, không bắt buộc tên interface phải giống vậy. Logic đọc có thể dùng chung với chi tiết phiếu nhưng output contract phải rõ và độc lập với DTO HTTP. Người Return không tạo port/adapter gọi Refund hoặc sửa PaymentRefundModule.

## 1. LookupAfterSaleSerial — Tra serial

**Mô tả:** staff nhập serial đang cầm trên máy để biết sản phẩm nào, thuộc đơn nào và ai là chủ hàng.

**Đầu vào:** SerialNumber bắt buộc; ProductId tùy chọn để phân biệt khi nhiều sản phẩm trùng chuỗi serial.

**Logic nghiệp vụ:**

1. Chuẩn hóa serial theo quy tắc Inventory; tra sản phẩm, lịch sử bán và serial đã gán trong đơn qua contract Order/Inventory. Không đọc trực tiếp DB module khác.
2. Xác định lần bán hiện tại. Nếu hàng đã trả rồi bán lại thì dùng đơn/chủ của lần bán mới; không chọn người mua đầu tiên. Nếu lần bán mới chưa giao thì không lấy lại chủ cũ để cho trả.
3. Đối chiếu phiếu Return/Repair đang giữ chiếc đó, kể cả máy đã hủy sửa nhưng chưa trả khách. ProductUnit.Status một mình không đủ xác định quyền sở hữu hoặc tình trạng giữ hàng.
4. Không tìm thấy trả danh sách rỗng. Nếu còn nhiều ứng viên, trả danh sách để staff chọn ProductId và tra lại; không tự lấy bản ghi đầu tiên.
5. CanReturn/CanRepair biểu diễn điều kiện hệ thống kiểm tra được, không khẳng định đã được duyệt chính sách. Staff vẫn phải đối chiếu người mang hàng; contact không tự chứng minh quyền đại diện.

**Đầu ra:** các ứng viên gồm ProductId, SerialNumber, OrderId, CustomerId, trạng thái đơn, CanReturn, CanRepair, lý do chặn và mã phiếu đang giữ máy nếu có.

**Ví dụ:** serial S1 bán cho A, được trả về rồi bán/giao cho B → chủ hiện tại là B, không phải A.

**Người sở hữu:** người Return làm lookup chung, port AfterSale, adapter WebAPI và phối hợp bổ sung contract Order/Inventory cần thiết. Người Repair dùng lại, không viết bộ tra cứu thứ hai. Không gọi Payment để tra serial.

## 2. CreateReturnTicket — Lập phiếu trả hàng

**Mô tả:** ghi nhận cửa hàng đã nhận các chiếc hàng để kiểm tra; chưa đồng nghĩa chấp nhận trả hoặc hoàn tiền.

**Đầu vào:** ReasonDescription, ContactName, ContactPhone, ContactNote?; Items gồm ProductId, SerialNumber. Ít nhất một item.

**Logic nghiệp vụ:**

1. BE tra lại từng serial, không tin kết quả lookup cũ từ FE. Tự xác định OrderId và CustomerId; không cho FE quyết định chủ/đơn, giá, CreatedBy hoặc Status.
2. Tất cả item phải thuộc cùng một đơn DELIVERED và đúng serial đã bán trong OrderItemUnit. Khác đơn dù cùng chủ cũng phải tách phiếu Return.
3. Chặn item trùng input, đã trả thành công ở cùng lần bán hoặc đang có Return/Repair giữ hàng. Hàng bị từ chối và đã trả khách không được hiểu là đã nhận lại kho thành công.
4. Khóa và kiểm tra lại serial khi tạo để hai request không cùng tiếp nhận một chiếc. Nếu bất kỳ item không hợp lệ thì không tạo một phần.
5. Lưu header và toàn bộ items trong một transaction: phiếu CHECKING, từng item PENDING; RefundAmount, StockDisposition và mốc xử lý để null.
6. Chưa gọi Inventory tăng kho, chưa tạo Refund. Hàng đang chờ kiểm tra không trở thành tồn có thể bán.

**Đầu ra:** 201, TicketId, OrderId, CustomerId, contact, trạng thái CHECKING và danh sách items.

**Ví dụ:** mang hai máy từ hai đơn khác nhau → báo phải tách phiếu, không gộp và không tự bỏ một máy.

## 3. ReviewReturnTicket — Chốt kết quả và tiền được duyệt

**Mô tả:** staff kiểm tra thực tế từng chiếc, quyết định nhận trả hay từ chối. BE tính tiền theo giá mua gốc.

**Đầu vào:** ReturnTicketId; đầy đủ Items gồm ReturnTicketItemId, Decision, CheckingDescription, StockDisposition?. Không nhận RefundAmount từ client.

**Logic nghiệp vụ:**

1. Phiếu phải CHECKING; mỗi item đúng phiếu, xuất hiện đúng một lần, không thiếu/trùng. Khi chốt, Decision chỉ ACCEPTED hoặc REJECTED, không còn PENDING.
2. ACCEPTED bắt buộc chọn StockDisposition=IN_STOCK hoặc DAMAGED theo kiểm tra thực tế. REJECTED bắt buộc có lý do, RefundAmount=0 và StockDisposition=null.
3. BE tính RefundAmount cho từng chiếc ACCEPTED theo tiền hàng thực trả, không lấy giá hiện tại hoặc số tiền staff/FE tự nhập.
4. Ghi ReviewedBy, ReviewedAt; lưu toàn bộ quyết định và chuyển PROCESSING trong một transaction, kể cả toàn bộ bị từ chối. Chuyển PROCESSING chỉ có nghĩa đang xử lý kết quả, chưa phải đã nhập kho/chi tiền.
5. Sau chốt không tùy ý đổi quyết định, tiền hoặc hướng kho. Request lặp cùng nội dung trả kết quả cũ, không cập nhật lại mốc; nội dung khác trả xung đột.

**Cách tính tiền ngay tại bước này:**

1. Đọc snapshot giá bán, số lượng và giảm giá của đơn. Chỉ dùng giảm TIỀN HÀNG, không hoàn ship hoặc phần giảm ship.
2. Nếu đơn có giảm hàng chung chưa phân bổ, chia theo tỷ lệ giá trị từng dòng trước giảm trên tổng tiền hàng trước giảm. Làm tròn xuống VNĐ; phần dư chia theo phần lẻ giảm dần, hòa theo ProductId/ID dòng. Tổng phân bổ phải đúng số giảm hàng.
3. Tiền thực trả dòng = giá bán snapshot × số lượng − giảm hàng được phân bổ. Nếu snapshot đã có giá trị sau giảm thì dùng trực tiếp, không trừ thêm lần nữa.
4. Chia tiền thực trả dòng cho TOÀN BỘ serial đã giao của dòng đó: mỗi chiếc nhận phần nguyên; phần VNĐ dư chia theo serial sắp xếp ổn định. Không chia lại chỉ trên số chiếc khách đang trả, tránh trả một chiếc mà nhận tiền cả dòng.
5. RefundAmount của chiếc ACCEPTED bằng phần tiền hàng đã phân bổ cho chiếc đó; chiếc REJECTED bằng 0. Tổng được duyệt = tổng RefundAmount các items. Thiếu snapshot hoặc không tách được giảm hàng/ship phải báo thiếu dữ liệu, không đoán.
6. Đây là tiền được duyệt theo hàng. Kiểm tra thực thu, đã/đang hoàn, hạn mức còn hoàn, người nhận và xác nhận chi do chủ dự án xử lý trong Refund; người Return không gọi Payment để tính các phần đó.

**Đầu ra:** quyết định, ghi chú kiểm tra, hướng kho và tiền được duyệt từng chiếc; ApprovedRefundAmount tổng phiếu; trạng thái PROCESSING.

**Ví dụ:** hai máy cùng dòng tổng 2.000.000, giảm hàng 200.000, ship 30.000 → tiền hàng còn 1.800.000, mỗi máy 900.000. Chấp nhận một máy thì duyệt 900.000, không phải 1.800.000 hoặc 915.000.

## 4. ProcessReturnInventory — Nhận hàng vào kho

**Mô tả:** thực hiện hướng xử lý kho đã chốt cho các chiếc được nhận trả.

**Đầu vào:** ReturnTicketId. BE tự lấy items ACCEPTED và StockDisposition đã chốt, không nhận hướng kho mới từ FE.

**Logic nghiệp vụ:**

1. Chỉ phiếu PROCESSING đã chốt; không xử lý item PENDING/REJECTED.
2. Gọi contract Inventory để đổi SOLD→IN_STOCK nếu hàng bán lại được, tăng tồn bán được tương ứng; SOLD→DAMAGED nếu hàng lỗi, không tăng tồn bán được.
3. Dùng ReturnTicketItem.Id làm mã thao tác chống trùng. Inventory phải lưu mã/kết quả cùng transaction đổi trạng thái và số lượng. Cùng mã/cùng payload trả kết quả cũ; cùng mã/khác payload trả xung đột.
4. Chỉ sau Inventory xác nhận thành công mới ghi InventoryProcessedAt. Mất phản hồi phải retry cùng mã, không sinh mã mới; Inventory không được cộng kho lần hai.
5. Nhiều item có thể thành công/lỗi riêng; lưu tiến độ từng chiếc và trả lỗi rõ để thử lại phần thiếu. Không rollback giả những item provider đã xử lý thành công.
6. Không dùng Release của OrderReservation cho hàng đã bán; không sửa lịch sử serial của đơn gốc. Chỉ cờ timestamp trong AfterSale không đủ chống trùng ở Inventory.

**Đầu ra:** từng item đã xử lý/chưa xử lý, InventoryProcessedAt, lỗi cần thử lại. Không trả “đã hoàn tiền”.

**Ví dụ:** Inventory đã nhận S1 nhưng phản hồi bị mất → gọi lại cùng ItemId trả kết quả cũ, tồn chỉ tăng một lần.

## 5. DeliverRejectedReturnItems — Trả hàng bị từ chối

**Mô tả:** ghi nhận staff thực tế giao lại cho khách những chiếc không nhận trả.

**Đầu vào:** ReturnTicketId, danh sách ReturnTicketItemId đã thực giao. Danh sách không rỗng, không trùng.

**Logic nghiệp vụ:**

1. Phiếu PROCESSING; mọi item phải đúng phiếu và Decision=REJECTED. Kiểm tra cả danh sách trước khi ghi, không giao nhầm chiếc ACCEPTED bằng API này.
2. Staff đối chiếu người nhận rồi server ghi ReturnedToCustomerAt. Cho phép trả các chiếc bị từ chối ở các lần khác nhau.
3. Request lặp giữ mốc cũ, không tạo thêm lần giao. Không đổi kho/giá hoặc phát sinh tiền.

**Đầu ra:** items đã giao, mốc bàn giao và các items REJECTED còn chờ.

## 6. CancelReturnTicket — Hủy tiếp nhận

**Mô tả:** kết thúc phiếu khi chưa chốt kiểm tra và cửa hàng đã trả lại toàn bộ hàng.

**Đầu vào:** ReturnTicketId, CancellationReason, xác nhận staff đã thực trả toàn bộ hàng.

**Logic nghiệp vụ:**

1. Chỉ CHECKING, chưa nhập kho hoặc xử lý tiền. Không cho hủy PROCESSING để đảo ngược kết quả đã chốt.
2. Staff phải trả thực tế toàn bộ hàng trước khi xác nhận. Server ghi mốc trả của items, CancellationReason, CancelledBy, CancelledAt và chuyển CANCELLED trong một transaction.
3. Bổ sung các trường dấu vết hủy còn thiếu trên ReturnTicket khi triển khai; không xóa phiếu/items để coi là hủy.
4. Gọi lặp cùng thao tác không ghi lại mốc; yêu cầu đổi lịch sử sau hủy phải chặn. Không gọi Inventory hoặc Refund để “bù trừ” từ API này.

**Đầu ra:** phiếu CANCELLED, lý do, người/thời điểm hủy và dấu vết đã trả hàng.

## 7. GetReturnTickets / GetReturnTicketById — Xem phiếu

**Mô tả:** quản lý tìm phiếu, khách theo dõi phiếu của mình.

**Đầu vào:** chi tiết nhận TicketId; danh sách nhận pageNumber/pageSize, status, orderId, customerId, contactPhone và khoảng CreatedAt.

**Logic nghiệp vụ:**

1. Staff/admin xem trong phạm vi quản lý. API khách luôn lọc CustomerId theo token, không tin customerId truyền lên; contact không tự có quyền xem phiếu.
2. Lọc trước count và phân trang; sắp CreatedAt giảm dần, Id làm khóa phụ ổn định. Chi tiết đọc toàn bộ items.
3. Trả tiến độ kiểm tra, kho và giao lại từ AfterSale. RefundAmount là tiền được duyệt, phải ghi rõ ý nghĩa, không gắn nhãn “đã hoàn”.
4. Không đọc DB Payment hoặc tự tạo RefundStatus giả. Thiếu quyền xem không được làm lộ dữ liệu chủ hàng khác.

**Đầu ra:** danh sách phân trang gồm totalCount và dữ liệu tóm tắt; chi tiết gồm đơn/chủ/contact, trạng thái, items, tiền được duyệt, mốc kiểm tra/kho/bàn giao/hủy.

## Contract: GetReturnRefundSummary — Dữ liệu cho chủ dự án làm Refund

**Loại:** contract đọc nội bộ của AfterSale, không tạo API HTTP/controller riêng. Người Return cung cấp, chủ dự án gọi từ phần Refund.

**Mô tả:** trả số tiền được duyệt hoàn, đơn/chủ hàng và tình trạng nhận lại hàng để Refund xử lý tiếp. Gọi contract không tạo Refund, không chuyển tiền và không đánh dấu đã hoàn tiền.

**Đầu vào:** ReturnTicketId.

**Logic nghiệp vụ:**

1. Đọc quyết định đã chốt, ApprovedRefundAmount và từng item. Không nhận tiền tổng từ FE.
2. ReadyForRefund=true khi phiếu đã chốt, không bị hủy và tất cả items ACCEPTED đều có InventoryProcessedAt. Nếu chưa chốt hoặc còn item nhận kho chưa xong thì false, trả rõ việc thiếu.
3. ReadyForRefund chỉ nói dữ liệu hàng hóa đã sẵn sàng, không có nghĩa đã đủ hạn mức thực thu hoặc đã chi tiền. Tổng duyệt 0 không yêu cầu tạo giao dịch hoàn.
4. Tạo contract công khai và implementation đọc trong AfterSale. Có thể dùng chung logic truy vấn với chi tiết phiếu; không trả trực tiếp DbModel. Không tạo port/adapter gọi Refund. Việc nối từ bên Refund do chủ dự án làm.

**Đầu ra:** TicketId, OrderId, CustomerId, contact, ApprovedRefundAmount, tiền từng item, ReadyForRefund, các bước hàng/kho chưa xong.

## 8. CompleteReturnTicket — Hoàn tất phiếu

**Mô tả:** đóng phiếu sau khi đã hoàn thành các nghĩa vụ; trong phạm vi người Return chỉ đóng nhánh không cần chi tiền.

**Đầu vào:** ReturnTicketId.

**Logic nghiệp vụ:**

1. Phiếu PROCESSING, không còn item PENDING. Mọi ACCEPTED có InventoryProcessedAt; mọi REJECTED có ReturnedToCustomerAt.
2. Tổng RefundAmount đã duyệt bằng 0 thì chuyển COMPLETED, ghi CompletedAt bằng server. Request lặp giữ mốc cũ.
3. Tổng dương: gọi IAfterSaleFinancialStatus qua adapter/contract PaymentRefund, cộng Refund ORDER_RETURN/SUCCESS đúng ReturnTicketId và OrderId. Hoàn đủ tiền và xong toàn bộ hàng mới chuyển COMPLETED; chưa đủ giữ PROCESSING và trả việc còn thiếu.
4. Lỗi nguồn tài chính không được suy thành đã hoàn hoặc tự đóng. Không nhận boolean đã hoàn từ FE. Retry giữ nguyên CompletedAt. Phần tạo/xác nhận Refund vẫn thuộc PaymentRefund, Return chỉ đọc kết quả.

**Đầu ra:** phiếu COMPLETED hoặc trạng thái hiện tại cùng các việc chưa xong.

**Ví dụ:** một chiếc ACCEPTED cần hoàn 900.000 đã nhập kho, một chiếc REJECTED đã trả khách → giữ PROCESSING nếu khoản hoàn còn PENDING; khi Refund đúng phiếu đã SUCCESS đủ 900.000, staff gọi complete thì chuyển COMPLETED.

## Cách triển khai và bàn giao

Đọc ReturnTicketDbModel, ReturnTicketItemDbModel và enum/mapping hiện có; không dựng lại Request/Result. Rule ở Domain/Rules, controller chỉ map và gọi MediatR. Lưu header/items trong transaction; kiểm tra lại trạng thái dưới khóa khi ghi để chống hai thao tác đồng thời.

Port mô tả nhu cầu bên gọi tại AfterSale/Application/Ports; contract là khả năng công khai của module cung cấp. Adapter tại TechSalesBE.WebAPI/Integration nối port với contract và được đăng ký DI tại IntegrationRegistration.cs. Người làm luồng gọi sở hữu adapter. Chủ dự án đã nối IAfterSaleFinancialStatus với contract PaymentRefund để kiểm tra kết quả thực hoàn; người Return tái sử dụng, không sửa nghiệp vụ chi tiền.

Ưu tiên lookup → tạo/xem → chốt kiểm tra/tính tiền → kho → bàn giao/hủy/hoàn tất. Kiểm tra ít nhất: sai chủ/đơn/serial, nhận trùng đồng thời, trả rồi bán lại, chấp nhận một phần/toàn bộ từ chối, phân bổ giảm giá/phần lẻ, retry kho mất phản hồi, quyền xem và chặn đóng phiếu có tiền chưa ghép Refund. Bàn giao request/response mẫu, các lỗi và test đã chạy; không áp migration làm mất dữ liệu cũ.
