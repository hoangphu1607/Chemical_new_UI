# Thiết kế Outlist từ yêu cầu SQL — bản để duyệt

Ngày: 09/12/2026. Trạng thái: **DỰ THẢO; chưa cho phép triển khai**.
Kế hoạch đi kèm: [implementation plan](../plans/2026-12-09-outlist-sql-requests.md).

## Mục tiêu và hiện trạng

Tách rõ Inlist (kế hoạch hiện tại) và Outlist (yêu cầu cân thêm do người đăng ký tạo). Outlist mới đọc SQL dùng chung, thay thao tác scan hợp chất rồi nhập định mức trên máy cân. Giữ bộ xử lý cân đã kiểm chứng cho scan, đơn vị, Min–Max, ổn định, chia tua/mẻ, lưu và báo lỗi.

Source khảo sát: nhánh `outlist_scan`, HEAD `9fb24bf`, phiên bản 27.5.0.5; working tree sạch trước khi viết tài liệu. Outlist hiện dùng `ExtraWeighing` + `ExtraWeighPlan` trong SQLite; thực cân nằm `Weigh_Chemical`, marker `Is_Extra=1`. Dữ liệu cũ chưa có liên kết với yêu cầu SQL, không được tự đoán ghép lại theo mã hóa chất/ngày/giờ.

## Những quy tắc đã thống nhất trong hội thoại

1. Nguồn đăng ký là `dbo.QIP_Chemical_outlist`, với cấu trúc người dùng cung cấp: `ID int IDENTITY`, `ReportID int`, `Qty int`, `ChemicalID varchar(30)`, `Standard decimal(18,6)`, `ChemicalQty decimal(18,6)`, `IsLock bit`, `UserID varchar(10)`, `UserDate datetime`. Chưa kiểm tra schema thực tế; tên `IsLock` trong ảnh cần xác minh, không tự đổi thành `is_lock`.
2. Join `ReportID` với `QIP_Chemical_report.ReportID` lấy ngày, xưởng, giờ, chuyền, lệnh, Article. Định mức lấy **trực tiếp `ChemicalQty`**, không tính lại `Standard*Qty`.
3. Các yêu cầu cùng hợp chất, cùng ngày/xưởng/giờ, chưa nhận cân được cộng thành một định mức. Ví dụ 2 kg + 3 kg → một lượt 5 kg. Giữ toàn bộ ID nguồn, không xóa/gộp vật lý các dòng đăng ký.
4. Không khóa khi tải danh sách, chọn dòng hoặc quét mã thùng. Chỉ khóa khi scan đúng đơn chất đầu tiên và chuẩn bị bắt đầu cân; phải khóa đủ mọi dòng nguồn trong một transaction.
5. Nếu sau lúc tải xuất hiện yêu cầu mới cùng nhóm, hỏi Yes/No ở lần scan đơn chất đầu tiên sau mã thùng, **trước khi bắt đầu cân**. Yes nhận thêm các dòng đã hiển thị trong câu hỏi; No giữ định mức và tập ID ban đầu. Ví dụ 5 + 1 kg: Yes=6 kg, No=5 kg, dòng 1 kg chờ lượt sau.
6. Không hỏi/nhập thêm yêu cầu sau khi đã bắt đầu cân, có tua tạm hoặc đã lưu bất kỳ đơn chất nào. Không âm thầm tăng định mức khi đang đổ keo hoặc khi scan chất phụ.
7. Khi Hủy một lượt chưa có thực cân SQL và không còn tua tạm cần giữ, trả các dòng của lượt đó về `IsLock=0`. Đã có phần lưu thành công thì giữ khóa; không để sửa định mức của hợp chất đang cân dở. Nếu kết quả ghi chưa rõ, xác minh trước khi mở khóa.
8. Chưa cân: đen; đang cân/cân dở: cam; đủ mọi đơn chất và mọi mẻ đã commit: xanh như bình thường (`Color.Blue`). `IsLock` là khóa chỉnh sửa, không phải cờ hoàn tất.
9. Inlist/Outlist quản lý riêng kế hoạch, trạng thái và khóa; giữ thực cân chung trong `Weigh_Chemical` là phương án đề xuất từ hội thoại.

## Phương án kiến trúc đề xuất để duyệt

### Các cách đã cân nhắc

- Chỉ thêm `OutlistRequestID` vào thực cân: phù hợp một yêu cầu/lượt nhưng không biểu diễn được một lượt gộp nhiều ID; không chọn cho thiết kế hiện tại.
- Tạo bảng thực cân Outlist riêng: tách vật lý rõ, nhưng phải duy trì song song báo cáo và luồng lưu/chia mẻ; không khuyến nghị.
- **Đề xuất chọn:** nhóm cân SQL gồm header, thành viên nguồn và định mức từng mẻ; thực cân vẫn lưu một lần trong `Weigh_Chemical`, liên kết bằng `OutlistGroupID`. Không nhân bản thực cân 5 kg thành hai bản ghi 5 kg cho hai yêu cầu.

### Dữ liệu bổ sung cần được duyệt, chưa có trong bảng người dùng tạo

Các tên sau là dự kiến trong migration thủ công:

| Đối tượng | Vai trò và dữ liệu chính |
|---|---|
| `QIP_Chemical_outlist` | Yêu cầu đăng ký, giữ các cột hiện có; xác minh ID duy nhất/PK, FK ReportID và nullability trước khi quyết định ràng buộc. Không dùng UserID/UserDate của người đăng ký làm trường chủ khóa. |
| `Weigh_Chemical_OutlistGroup` | `ID bigint IDENTITY PK`, `ClaimToken uniqueidentifier UNIQUE`, nhà máy hệ thống, ngày, xưởng, giờ, hợp chất, `TargetKg decimal(28,6)`, trạng thái Locked/Partial/Complete/Cancelled, người cân/máy/thùng, thời điểm; `PlanSnapshotXml nvarchar(max)` lưu công thức và cấu hình chia đã chốt. |
| `Weigh_Chemical_OutlistGroupItem` | `(GroupID,OutlistID)` PK, snapshot ReportID/ChemicalQty và thông tin nguồn dùng để giải thích yêu cầu; `Active bit`. Unique filtered index trên OutlistID khi Active=1 chặn một yêu cầu thuộc hai nhóm có hiệu lực. Complete vẫn Active=1; hủy trước cân chuyển Active=0. |
| `Weigh_Chemical_OutlistGroupBatch` | `(GroupID,BatchNo)` PK; thứ tự mẻ, định mức kg, nhãn và IsFullBatch. Có cả một mẻ khi không chia. BatchNo cấp không trùng các lượt cũ/reservation trong cùng scope. |
| `Weigh_Chemical.OutlistGroupID bigint NULL` | Liên kết thực cân mới với nhóm; dữ liệu Inlist/MERGE/Outlist cũ giữ NULL. Index theo GroupID, cột mẻ vật lý và đơn chất; unique có lọc cho GroupID khác NULL nếu đối chiếu schema cho phép. |

SQL LVL dùng `SplitBatchNo`; nơi khác vẫn `BatchNo`. Alias giao diện là `BatchNo`. Không thay PK hiện có hoặc đổi tên cột để phục vụ tính năng. `Is_Extra` giữ tinyint, 0/NULL=Inlist, 1=Outlist, 2=MERGE. Đề xuất ban đầu coi `ChemicalQty` là kg như luồng cân hiện tại; phải xác nhận đơn vị từ bảng đăng ký trước triển khai.

`PlanSnapshotXml` dùng DataSet/XML với schema/version kiểm tra được trong .NET4.8.1, không cần SQL JSON hay tính năng mới hơn SQL Server 2008. GroupBatch là định mức đã đóng băng; không chia lại lịch sử theo cấu hình trừ bì vừa thay đổi. SQLite chỉ giữ tua me-15 và thông tin hỗ trợ phiên, không còn là nguồn duy nhất cho định mức Outlist mới.

GroupItem/GroupBatch có FK tới Group; không đặt FK từ lịch sử GroupItem tới dòng đăng ký nếu FK đó ngăn người đăng ký xóa một yêu cầu đã được hủy và mở khóa. Giữ snapshot nguồn trong GroupItem để đọc được lịch sử hủy; dòng nguồn đang khóa được bảo vệ bởi contract UPDATE/DELETE của chương trình đăng ký. Không cascade delete dữ liệu cân.

### Tải và thông báo — các lựa chọn đang đề xuất

- Nút vẫn ở màn hình hiện tại; nhãn rõ Inlist/Hệ thống và Outlist/Cân thêm. Đề xuất badge đếm **nhóm/lượt chưa hoàn tất trong cả ngày của xưởng**, không đếm số dòng đăng ký thô. Ví dụ hai yêu cầu 2+3 kg chưa nhận cân là một nhóm chờ; một nhóm dở và một nhóm yêu cầu mới cùng chất là hai lượt cần xử lý.
- Đề xuất khi mở Outlist xem cả ngày/xưởng, có cột Khung giờ; không gộp định mức qua các giờ. Giờ của dòng được chọn là context cân và lưu. Combo giờ thể hiện giờ của dòng, không để sự kiện đổi giờ xóa nhóm đang cân. Đây là đề xuất UI cần duyệt, không phải quyết định đã được người dùng nói rõ.
- Chưa cân và lịch sử hoàn tất cùng xuất hiện để đối chiếu. Grid2 là chi tiết nguồn từ đúng ID Outlist, không dùng `QIP_Chemical_report_detail` để thay `ChemicalQty`. Tránh join làm nhân bản yêu cầu hoặc `SUM(DISTINCT ChemicalQty)` làm mất hai dòng có định mức bằng nhau.
- Kiểm tra badge khi tải/đổi scope, sau scan, sau lưu/hủy, và timer 30s. Một truy vấn nhỏ, chỉ bảng cục bộ, không join ERP. Không chờ badge trước scan, không bật hộp thoại theo timer, không tải lại grid đang cân, không cập nhật từ callback scope cũ.
- Badge đỏ cố định có số, không nhấp nháy. Nếu đọc thất bại giữ giá trị cuối kèm dấu chưa cập nhật; không đổi thành 0. Máy khác đang giữ một nhóm vẫn thấy người/máy giữ khóa, không được nhận cân.

### Nhận cân, Yes/No và chống tranh chấp

1. Xác minh mã thùng, mã/tên đơn chất, công thức, cấu hình sai số và thứ tự cân bằng luồng hiện có. Không khóa khi scan sai. Đọc ERP ngoài transaction ghi cục bộ.
2. Giữ snapshot ID/định mức/context lúc hiển thị. Nếu có ID mới cùng scope, hỏi một lần về đúng phần mới nhìn thấy; đóng dialog trước khi bắt đầu transaction SQL.
3. Yes chọn ID cũ + ID mới được trình bày; No chỉ chọn ID cũ. Các ID xuất hiện sau câu hỏi không tự nhận vào. Nếu dòng được chọn bị sửa/xóa/khóa, từ chối nhận và yêu cầu đọc lại; không thay tổng âm thầm.
4. Transaction ngắn dùng UPDLOCK/HOLDLOCK, kiểm tra snapshot/context và IsLock=0 từng ID theo thứ tự, tạo header/items/batches, cấp batch, update đủ IsLock=1 và commit. Một lỗi rollback hết. Dùng ClaimToken cho idempotency/xác minh khi trả kết quả nhận cân bị mất; không tự tạo nhóm thứ hai.
5. Chỉ arm cân sau khi xác nhận claim thành công. Định mức, Min–Max, công thức và ID nhóm đóng băng; tiếp tục cùng nhóm không hỏi gộp lại.

### Lưu, hoàn tất, hủy và khởi động lại

- `_Insert_Can` nhận context Outlist tùy chọn; nhánh context=NULL giữ hành vi cũ. Kiểm tra chủ nhóm, token, scope, batch và snapshot trước ghi. Mọi bản ghi cân + InputSource LVL + cập nhật trạng thái nhóm phải cùng transaction hiện có. Không gọi một hàm đã tự commit rồi giả vờ bọc transaction bên ngoài.
- Thực cân được ghi một lần cho từng đơn chất/mẻ, `Is_Extra=1` và GroupID. Không phân bổ/nhân bản actual vào từng request. Khi cần giải thích theo ReportID, truy qua GroupItem; báo cáo join phải tổng theo ID cân duy nhất trước để không nhân số cân. Phân bổ thực cân chính thức theo từng lệnh không nằm trong yêu cầu hiện tại.
- Nhóm Complete chỉ khi tất cả thành phần của mọi GroupBatch có bản ghi hợp lệ; GroupItem dùng chung kết quả hoàn tất đó. Sau Complete các dòng nguồn vẫn IsLock=1 để ngăn sửa. Bản ghi mới cùng mã có ID khác là nhóm chờ khác.
- Hủy không có actual và không có tua tạm cần giữ: kiểm tra token/quyền, transaction chuyển Cancelled, Active=0, IsLock=0 đúng các ID nguồn. Nếu có SQL actual thì nhóm giữ Partial/IsLock=1; không giải phóng một vài request trong nhóm chia sẻ cùng actual. Nếu có tua tạm, chỉ mở sau quy trình hủy tua được người dùng xác nhận và xác minh không có actual/unknown.
- Mất phản hồi claim/save: giữ token/receipt, xác minh theo token/GroupID; không tự claim hay INSERT lại. Commit rồi refresh lỗi: chỉ đọc lại đúng nhóm, không full ERP reload. Không mở khóa do timeout.
- App crash sau khóa nhưng chưa lưu: đề xuất khi cùng máy/người/thùng mở lại thì khôi phục nhóm bằng token và cho tiếp tục/hủy. Không tự nhả khóa theo thời gian hoặc cho máy khác chiếm nếu còn actual/tua tạm. Đổi máy/quản trị mở khóa là quy trình riêng cần duyệt, chưa tự xây màn hình takeover.
- Yêu cầu IsLock=1 không có nhóm liên kết: trạng thái khóa không xác định, báo quản lý; không tự coi hoàn tất hay reset=0.

## Phần đăng ký bắt buộc phối hợp

Khóa trong app cân không ngăn người khác sửa trực tiếp SQL. Chương trình đăng ký phải UPDATE/DELETE có điều kiện `ISNULL(IsLock,0)=0`, kiểm tra số dòng ảnh hưởng; không dùng đọc trước rồi update vô điều kiện. Một statement sửa phải có hiệu lực trước hoặc sau claim, không chen qua snapshot đã khóa. Bản kế hoạch chỉ cung cấp contract và test SQL cạnh tranh; vị trí source chương trình đăng ký chưa được cung cấp nên không tự nhận đã sửa nó.

## Ranh giới bảo toàn và triển khai

- Giữ Inlist, combine-time, me-15, me-n, scan chất thứ hai/thùng kế tiếp, công thức ERP LVL, cấu hình sai số/ổn định, g1 số lẻ/kg3 số lẻ và No tăng dần.
- Cân thêm không gộp giờ; cùng hợp chất khác ReportTime không cộng chung. Khóa chỉ theo ID nguồn thuộc Outlist, không dùng khóa chuyền Inlist.
- Đề xuất feature flag `OutlistSource=LegacyLocal|SqlRequests`, mặc định LegacyLocal khi nâng binary; bật SqlRequests sau migration và nghiệm thu. Cả hai mode đều đọc được actual marker1, nhưng không được ghép legacy target vào nhóm SQL. Lượt legacy đang dở phải hoàn tất trên máy gốc hoặc dùng đường tiếp tục legacy trước chuyển nguồn; không xóa SQLite để chuyển.
- Rollback phần cân dùng bộ binary có khả năng nhận diện nhóm SQL/không cho thao tác bằng bản cũ không hiểu GroupID; tắt nhận yêu cầu mới và giữ lịch sử/tua dở. Raw binary cũ không tự biết khóa/nhóm mới, nên không hứa đổi EXE là rollback đủ. App đăng ký cũng phải giữ kiểm tra IsLock khi quay lui.
- Chưa chạy migration/ghi thử production, chưa đổi version/commit/push/run app. Tạo mốc backup trước triển khai sau khi duyệt. SQL và kế hoạch bổ sung đều cần người dùng duyệt; không tự tạo bảng thật.
- Lỗi crash combine-time trên máy 192.168.164.180 chưa có Windows crash log để xác định nguyên nhân; kế hoạch Outlist không coi lỗi đó đã được giải quyết.

## Các quyết định người dùng cần xem khi duyệt

1. Dùng chung thực cân + GroupID và ba bảng hỗ trợ nhóm/thành viên/mẻ, thay liên kết một request duy nhất.
2. Xác nhận ChemicalQty là kg; nguồn phạm vi nhà máy LVL thực tế và schema IsLock/ID/ReportID.
3. Badge cả ngày và danh sách Outlist cả ngày/xưởng có cột giờ; mỗi nhóm chỉ thuộc một giờ.
4. Giữ IsLock=1 sau Partial/Complete; hủy trước cân mới giải phóng; phục hồi cùng máy, chưa tự takeover.
5. Cách phối hợp sửa chương trình đăng ký và xử lý lượt legacy đang dở trước bật SqlRequests.

Đây là các đề xuất có ghi rõ để duyệt, không phải những yêu cầu được suy là đã chốt. Chưa chuyển sang triển khai khi chỉ có tài liệu này.
