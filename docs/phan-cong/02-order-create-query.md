# Người 2 — Tạo đơn, tra cứu và contract đọc Order

## Bảng tiến độ — cập nhật 05/12/2026

**Cách đọc:** ✅ đã làm xong phần ghi ở cột; ⬜ chưa làm/chưa chốt; ◐ mới kiểm chứng một phần; — chưa cần hoặc ngoài phạm vi. Cột **Code** tính cả code đang nằm trong working tree. Cột **Commit riêng** xác nhận section đã được tách, kiểm tra độc lập và commit. Hai commit tạm trước đây đã được gỡ để người dùng tự tách commit. Các feature 1–6 và contract Review → Order đã commit. Theo yêu cầu mới, contract Payment → Order, phần khóa/cập nhật trạng thái Order, ràng buộc serial và toàn bộ tài liệu/test Ordering còn lại được gom vào một lần stage để người dùng tự commit.

### Theo các feature trong tài liệu

| Mục | Nhiệm vụ người 2 | Code | Test nội bộ | Commit riêng | Cụ thể đã làm |
|---|---|---|---|---|---|
| 1 | PreviewCheckout | ✅ | ✅ Snapshot riêng 16/16 | ✅ `ff66901` | Chuẩn hóa sản phẩm lặp, tính tiền, kiểm tra giá/trạng thái/địa chỉ/voucher; preview không phát sinh side effect. |
| 2 | CreateOrder | ✅ | ✅ Snapshot riêng 37/37, gồm cả Preview và test có sẵn | ✅ `98e46c2` | Lấy giá mới, lưu PENDING và snapshot; giữ kho/dùng voucher qua mock; trừ đúng phần giỏ sau khi lưu thành công; có test thất bại/rollback. |
| 3 | GetMyOrders | ✅ | ✅ Snapshot riêng 49/49, gồm các section đã commit | ✅ `0401ca8` | Actor từ JWT, lọc trạng thái trước count/phân trang, thứ tự ổn định, danh sách không có serial. |
| 4 | GetMyOrderById | ✅ | ✅ Snapshot riêng 69/69, gồm các section đã commit | ✅ `beb2eb2` | Kiểm tra ownership, trả snapshot; serial chỉ hiện cho khách ở SHIPPING/DELIVERED, chưa gán trả `[]`. |
| 5 | GetOrdersForManagement | ✅ | ✅ Snapshot riêng 88/88, gồm các section đã commit | ✅ `4e62dcb` | Kiểm tra role, lọc ID/khách/thời gian/trạng thái trước phân trang, danh sách không có serial. |
| 6 | GetOrderByIdForManagement | ✅ | ✅ Snapshot riêng 103/103, gồm các section đã commit | ✅ `5f1562e` | Kiểm tra role, trả dữ liệu lịch sử và mọi serial đã gán; chưa gán trả `[]`. |
| 7a | Contract Review → Order | ✅ | ✅ Snapshot riêng 118/118, gồm các section đã commit | ✅ `e4a7b4e` | IOrderReviewEligibility, implementation đọc thật, đủ bốn lớp UC, validation, DI và test; adapter bên gọi do người 1 ghép. |
| 7b | Contract Payment → Order | ✅ | ✅ Contract/pipeline | ⬜ | IOrderPaymentQuery phân biệt không tồn tại/không thuộc khách/tìm thấy; trả chủ sở hữu, số tiền và trạng thái, không trả serial. |
| 7c | Contract IOrderQuery tổng quát | — | — | — | Chưa tạo vì chưa có consumer/nhu cầu cụ thể, đúng phạm vi tài liệu. |

### Nền Ordering và các câu hỏi phối hợp người 3

| Phần việc | Code | Kiểm chứng | Commit riêng | Trạng thái hiện tại |
|---|---|---|---|---|
| Order/OrderItem và Domain Rules | ✅ | ✅ Qua test tạo/đọc/snapshot/tính tiền | ✅ `98e46c2` | Entity class, tách DbModel; phần nền đã commit cùng CreateOrder. |
| C1 — Repository dùng chung | ✅ | ✅ Mapping/lọc/phân trang trên SQLite | ◐ Ghi/đọc đã commit; khóa/cập nhật chờ commit chung | AddAsync/SaveChangesAsync đã commit tại `98e46c2`; GetPageAsync tại `0401ca8`; GetByIdAsync/GetItemsByOrderIdAsync tại `beb2eb2`. Khóa/cập nhật được gom cùng phần Ordering còn lại. |
| C2 — Khóa và cập nhật trạng thái Order | ✅ | ◐ Chưa chạy PostgreSQL thật | ⬜ | FOR UPDATE trong transaction; UpdateAsync yêu cầu đã khóa cùng transaction, chỉ sửa Status/UpdatedAt, giữ snapshot. |
| C3 — Chống trùng serial còn hiệu lực | ✅ | ◐ SQLite/index + model/snapshot + sinh SQL; chưa chạy trigger PostgreSQL | ⬜ | Đã có migration/Designer/ModelSnapshot: IsActive + unique có điều kiện, giữ lịch sử đơn hủy; chưa áp migration lên DB. |
| C4 — Registration và transaction service | ✅ | ✅ HTTP + rollback | ◐ DI core/Review đã commit; Payment chờ commit chung | Transaction service và DI core đã commit tại `98e46c2`; DI contract Review tại `e4a7b4e`; DI contract Payment được gom cùng phần Ordering còn lại. |
| Ghép thay đổi vòng đời/serial của người 3 | ⬜ | ⬜ | ⬜ | Chờ code/chữ ký cuối từ người 3; chưa coi việc ghép của cả hai người đã hoàn tất. |

### Port và adapter phục vụ feature người 2

| Luồng | Port + adapter mock + DI | Commit riêng | Tích hợp provider thật |
|---|---|---|---|
| Order → Catalog | ✅ | ✅ `ff66901` | ⬜ |
| Order → Shipping | ✅ | ✅ `ff66901` | ⬜ |
| Order → Promotion, gồm dùng/hoàn lượt | ✅ | ✅ Đọc tại `ff66901`, dùng/hoàn tại `98e46c2` | ⬜ |
| Order → Cart | ✅ | ✅ `98e46c2` | ⬜ |
| Order → Inventory, phần giữ/giải phóng số lượng lúc tạo | ✅ Chữ ký và mock phục vụ CreateOrder | ✅ `98e46c2` | ⬜ Cần ghép cùng bộ Inventory do người 3 sở hữu |
| Order → Auth | — Response hiện dùng snapshot, chưa cần dữ liệu Auth hiện tại | — | — |

**Bằng chứng kiểm tra mới nhất:** snapshot lấy đúng code trong index của lần stage chung phần Ordering còn lại đã build/test bằng .NET 10: **142 test đạt, 0 thất bại, 4 test PostgreSQL bỏ qua** do chưa có cấu hình DB thử nghiệm riêng. Bao gồm các section đã commit và phần Payment/repository/serial/test bổ sung. Kết quả lưu tại `TechSalesBE/Modules/OrderingModule/obj/commit-ordering-final-section/snapshot/test-results/ordering-final.trx` (artifact cục bộ, không đưa vào commit). Chưa áp migration lên DB dùng chung.

Các section đang tách theo thứ tự feature: PreviewCheckout đạt **16/16** trước commit `ff66901`; CreateOrder đạt **37/37** trước commit `98e46c2`; GetMyOrders đạt **49/49** trước commit `0401ca8`; GetMyOrderById đạt **69/69** trước commit `beb2eb2`; GetOrdersForManagement đạt **88/88** trước commit `4e62dcb`; GetOrderByIdForManagement đạt **103/103** trước commit `5f1562e`; contract Review → Order đạt **118/118** trước commit `e4a7b4e` (gồm 103 case đã có và 15 case kiểm tra điều kiện đánh giá, lọc đúng khách/sản phẩm, validation, dữ liệu thật và lỗi hạ tầng/cancellation). Các lần kiểm tra này dùng mock/SQLite/TestServer, không áp migration lên DB thật.

**Phần đang chờ:** người dùng tự review và commit chung phần Ordering còn lại đã stage; kiểm chứng PostgreSQL thật; ghép code người 3; tích hợp provider thật và phục hồi side effect liên module theo kế hoạch tuần sau. Chưa áp migration vào DB dùng chung.

## Phạm vi sở hữu

BE trong `OrderingModule`: nền Order/OrderItem, repository chung, tạo/tra cứu đơn và contract đọc Order. Người 2 ghép migration và registration Ordering. Người 3 sở hữu vòng đời/serial; cùng thống nhất interface trước khi sửa file chung.

## Contract, Port và Adapter

| Thành phần | Công dụng | Người thực hiện | Nơi đặt |
|---|---|---|---|
| Port | Interface mô tả khả năng module gọi cần từ bên ngoài; handler dùng interface này | Người phụ trách bên gọi | Application/Ports của module gọi |
| Contract | Interface và DTO công khai mô tả khả năng module cung cấp; implementation nằm trong module đó | Người phụ trách bên cung cấp | Theo cấu trúc contract hiện có của module cung cấp |
| Adapter | Lớp implement port; khi ghép thật sẽ gọi contract và chuyển đổi dữ liệu/lỗi | Người phụ trách bên gọi | TechSalesBE/TechSalesBE.WebAPI/Integration |

```text
Handler của bên gọi → Port → Adapter tại WebAPI → Contract → Logic bên cung cấp
```

**Host chính là project `TechSalesBE/TechSalesBE.WebAPI`**, khởi động ở `Program.cs`. Adapter đặt trong thư mục `Integration`, đăng ký DI trong `Integration/IntegrationRegistration.cs`. Không có người riêng phụ trách “Host”; mỗi người implement và đăng ký adapter thuộc luồng của mình.

Module nghiệp vụ không reference trực tiếp nhau. Host reference các module để nối port với contract. Adapter không chứa rule nghiệp vụ và không truy cập repository/DbContext của provider. Contract không xuất entity, repository, DbContext hoặc use case nội bộ của module cho bên khác gọi.

Repo chưa thống nhất hậu tố tên. Không quy định một mẫu tên mới bắt buộc; giữ thành phần đã có, không tạo trùng chức năng. Tên mới trong tài liệu chỉ là gợi ý để các bên thống nhất, không phải type đã tồn tại.

### Phạm vi tuần này và tuần sau

- **Tuần này:** làm feature và dữ liệu nội bộ của module; port gọi ra được implement bằng adapter trả dữ liệu ảo. Dữ liệu ảo đặt trong adapter, không đặt trong interface hoặc handler. Ghi rõ TODO và các tình huống mock.
- **Bên cung cấp:** tạo contract và DTO của module mình. Logic nội bộ Review/Order vẫn thuộc người phụ trách feature; không bắt buộc ghép liên module thật tuần này.
- **Contract/implementation module khác** như Auth, Catalog, Inventory, Shipping, Promotion, Cart, Payment do người phụ trách module đó làm. Caller chỉ nêu nhu cầu, không phải viết code provider.
- **Tuần sau:** bên cung cấp hoàn thiện implementation thật; bên gọi tự sửa adapter để nối contract và kiểm tra tích hợp. Provider không cần sửa adapter của caller.
- Không thay adapter thật đang có bằng mock chỉ vì tài liệu mô tả mock cho luồng mới; giữ code hiện có ngoài phạm vi và chưa ghép mới trong đợt này.
- Bàn giao tuần này phải phân biệt “feature nội bộ chạy với mock” và “tích hợp thật đã kiểm chứng”. Test nghiệp vụ nội bộ vẫn cần làm; kiểm tra side effect liên module thật để tuần sau.

### Người phụ trách theo luồng

| Luồng | Port và adapter tại WebAPI | Contract và implementation phía cung cấp |
|---|---|---|
| Review → Order: điều kiện đánh giá | Người 1 | Người 2 |
| Review → Auth: tên/avatar tác giả | Người 1 | Người phụ trách Auth |
| Review → Catalog nếu có nhu cầu kiểm tra độc lập | Người 1 | Người phụ trách Catalog |
| Catalog → Review: điểm và lượt đánh giá | Người phụ trách Catalog, adapter đã có | Người 1 |
| Order → Catalog/Shipping/Cart/Auth khi feature cần | Người 2 | Người phụ trách module tương ứng |
| Order → Promotion: dùng/hoàn voucher | Người 2 sở hữu bộ port/adapter chung; người 3 gọi khi hủy | Người phụ trách Promotion |
| Order → Inventory: giữ hàng, serial, xuất/giải phóng | Người 3 sở hữu bộ port/adapter chung; người 2 gọi khi tạo đơn | Người phụ trách Inventory |
| Order → Payment: phương thức/trạng thái để duyệt | Người 3 | Người phụ trách Payment |
| Payment → Order: chủ sở hữu và số tiền đơn | Người phụ trách Payment | Người 2 |

Không làm FE, Notification, gateway, callback hoặc hoàn tiền trong phân công này. Không sửa PaymentRefundModule hoặc adapter do Payment sở hữu. Giao tiếp Order → Payment chỉ làm port/adapter phía Order.

## Feature và quy tắc nghiệp vụ

### 1. Xem trước checkout — PreviewCheckout

**Input:** danh sách ProductId + Quantity, địa chỉ giao hàng, voucher nếu có; khách lấy từ JWT.

**Quy tắc nghiệp vụ:**

- Danh sách không rỗng, số lượng dương; chuẩn hóa sản phẩm lặp và kiểm tra tràn số.
- Đọc giá/trạng thái hiện tại từ port Catalog; từ chối sản phẩm không tồn tại, ngừng bán hoặc chưa có giá.
- Địa chỉ thuộc khách; phí giao hàng lấy qua port Shipping.
- Voucher qua port Promotion: còn hoạt động, đúng thời gian, còn lượt và đạt điều kiện giá trị đơn.
- BE tính: tiền hàng = tổng đơn giá × số lượng; tổng tiền = tiền hàng + phí vận chuyển − giảm giá. Giảm giá đúng phạm vi chính sách, không làm tổng âm.
- Preview không tạo đơn, giữ kho, dùng lượt voucher hoặc xóa giỏ.

**Tích hợp tuần này:** adapter sản phẩm/địa chỉ/phí/voucher trả dữ liệu ảo; có cả dữ liệu hợp lệ và lỗi điều kiện.

### 2. Tạo đơn — CreateOrder

**Quy tắc nghiệp vụ:**

- Tính lại như preview bằng giá mới nhất tại thời điểm xử lý, kể cả khác preview; không bắt khách xác nhận lại theo phương án đã chọn.
- UserId từ JWT; không tin tổng tiền/trạng thái/thời gian client gửi.
- Lưu OrderItem.Price tại thời điểm mua và snapshot địa chỉ; lưu đủ tiền hàng, phí giao hàng, giảm giá, tổng tiền. Đơn mới PENDING.
- Giữ số lượng kho khi tạo đơn; chưa gán serial. Dùng bộ port Inventory do người 3 sở hữu.
- Ghi nhận lượt dùng voucher khi tạo đơn. Không có voucher thì không gọi sử dụng voucher.
- Sau khi tạo thành công, xóa các mặt hàng đã mua khỏi giỏ, giữ phần còn lại. Tạo thất bại không xóa giỏ.
- Chưa làm idempotency key chống tạo đơn trùng: không yêu cầu FE gửi mã, không lưu mã yêu cầu và không cam kết request tạo đơn gửi lại sẽ trả cùng một đơn.
- Không tạo Payment/gọi gateway trong phạm vi người 2.

**Tích hợp tuần này:** giữ hàng, dùng voucher, xóa giỏ thực hiện qua adapter mock. Có kịch bản thành công/thất bại để test điều phối. Tuần sau kiểm tra phục hồi side effect khi một module thành công nhưng lưu đơn thất bại; transaction Order không tự bao phủ module khác.

### 3. Khách xem danh sách đơn — GetMyOrders

**Quy tắc nghiệp vụ:**

- Chỉ xem đơn của người đang đăng nhập, UserId từ JWT.
- Lọc trạng thái trước count/phân trang; mới nhất trước, thêm Id để ổn định thứ tự.
- Không có đơn trả danh sách rỗng; danh sách không cần serial.

### 4. Khách xem chi tiết đơn — GetMyOrderById

**Quy tắc nghiệp vụ:**

- Đơn phải tồn tại và thuộc actor từ JWT; đổi ID không được xem đơn người khác.
- Trả mặt hàng, giá mua, số lượng, snapshot địa chỉ, các khoản tiền và trạng thái. Giá/địa chỉ đơn cũ không thay đổi theo dữ liệu hiện tại.
- Mỗi mặt hàng có danh sách SerialNumbers lấy từ OrderItemUnit.
- Chỉ trả serial cho khách sở hữu khi đơn SHIPPING hoặc DELIVERED. PENDING/APPROVED/CANCELLED trả danh sách rỗng.
- Chưa gán serial trả rỗng, không null hoặc serial mẫu. Áp dụng tại BE/UCOutput, không chỉ ẩn ở FE.

### 5. Danh sách quản lý đơn — GetOrdersForManagement

**Quy tắc nghiệp vụ:**

- Staff, Business Admin, Technical Admin được tra cứu.
- Tìm/lọc theo ID đơn, khách hàng, khoảng thời gian, trạng thái; lọc trước count/phân trang, thứ tự ổn định.
- Không tự thêm mã đơn riêng khi schema hiện chưa có; dùng ID đơn hiện tại.
- Không cần trả serial trong danh sách.

### 6. Chi tiết quản lý đơn — GetOrderByIdForManagement

**Quy tắc nghiệp vụ:**

- Staff, Business Admin, Technical Admin được đọc; đơn phải tồn tại.
- Trả dữ liệu đơn, các khoản tiền, snapshot và mặt hàng phục vụ xử lý.
- Nhân viên/Admin có quyền xem các serial đã gán ở mọi trạng thái mà họ được truy cập; chưa gán trả danh sách rỗng.
- Một sản phẩm nhiều chiếc có nhiều serial. Người 3 gán/ghi, người 2 đọc và map output.
- Nếu cần dữ liệu tên/điện thoại hiện tại từ Auth, dùng port/adapter mock, không join bảng Auth. Phân biệt thông tin hiện tại với snapshot lịch sử khi thiết kế response.

### 7. Contract đọc Order cho module khác

**Quy tắc nghiệp vụ:**

| Nhu cầu | Contract gợi ý | Kết quả |
|---|---|---|
| Review kiểm tra khách nhận sản phẩm | IOrderReviewEligibility | Khách có đơn DELIVERED chứa ProductId hay không |
| Payment kiểm tra sở hữu và số tiền | IOrderPaymentQuery | Đơn có tồn tại, chủ sở hữu, TotalAmount và trạng thái cần thiết |
| Module khác đọc snapshot nếu có nhu cầu thật | IOrderQuery | Snapshot đơn/mặt hàng, chỉ phần consumer cần |

- Người 2 tạo contract và DTO phía Order tuần này; không tạo contract chưa có consumer/nhu cầu rõ ràng.
- Contract thật phải phân biệt không tồn tại, không thuộc khách và không đủ điều kiện; không dùng giá thử nghiệm làm implementation thật. Mock chỉ ở adapter của caller.
- Contract không xuất entity/repository/DbContext/UC nội bộ hoặc enum internal. DTO phía port/contract độc lập, adapter chuyển đổi.
- Contract Payment không cần serial. Contract khác nếu trả serial phải có mục đích/quyền rõ ràng, không tạo đường đọc bỏ qua chính sách chi tiết đơn.
- Người phụ trách Review/Payment tự implement adapter bên họ, dùng mock tuần này và ghép tuần sau.

## Port và adapter người 2 chịu trách nhiệm

| Khả năng | Tên port/adapter gợi ý | Provider tạo contract |
|---|---|---|
| Sản phẩm, giá, trạng thái | IOrderingProducts / OrderingProductsAdapter | Catalog |
| Địa chỉ thuộc khách, phí vận chuyển | IOrderingShipping / OrderingShippingAdapter | Shipping |
| Kiểm tra/dùng/hoàn lượt voucher | IOrderingPromotions / OrderingPromotionsAdapter | Promotion |
| Giỏ hàng, xóa mặt hàng đã mua | IOrderingCart / OrderingCartAdapter | Cart |
| Thông tin khách nếu response cần | IOrderingUsers / OrderingUsersAdapter | Auth |

Người 2 tạo port/adapter mock và DI, không làm contract/implementation của các provider trên. Người 3 dùng chung port Promotion khi hủy: báo nhu cầu hoàn lượt, người 2 bổ sung vào bộ port/adapter chung. Với kho, người 2 báo nhu cầu giữ số lượng cho người 3 và dùng port Inventory do người 3 tạo.

## Bàn giao và kiểm tra

- Order/OrderItem class, IOrderRepository và implementation, rule tính tiền/tạo/đọc trong Domain/Rules, API/use case đầy đủ.
- Ghép migration/ModelSnapshot và registration Ordering cho cả hai người; không tự áp migration lên DB dùng chung.
- Test tính tiền, giá thay đổi dùng giá mới, snapshot, quyền sở hữu, lọc/phân trang, giữ hàng lúc tạo, dùng voucher, xóa đúng mặt hàng và thất bại không xóa giỏ.
- Test serial: khách chỉ thấy ở SHIPPING/DELIVERED, khách khác không xem được; quản lý thấy serial đã gán; chưa gán trả rỗng. Rà soát response/contract để không lộ serial qua đường khác.
- Chưa yêu cầu cơ chế/test idempotency key tạo đơn. Quy tắc không lặp side effect duyệt/giao/hủy thuộc người 3 vẫn làm.
- Build/test nội bộ với mock, bàn giao contract/DTO và tình huống mock; tuần sau test tích hợp, transaction/compensation thật.

## Quy ước code

Mỗi use case đủ UCInput, UCOutput, UCHandler, UCInput_Validator; validator chạy qua pipeline. ControllerBase và Authorize(Roles = hằng số) cho quyền API; ownership/rule trong use case. Entity class, rule trong Domain/Rules, I/O trong Infrastructure; danh sách List<T>/Task<List<T>>, Items là List<T>. Constructor truyền thống, private readonly dependency; if/else/vòng lặp có ngoặc. Message tiếng Việt theo catalog, dùng response/middleware hiện có. Các bên tự thống nhất tên/type/chữ ký kỹ thuật.
