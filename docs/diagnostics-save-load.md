# Remark, kết quả lưu và kiểm tra trước debug

Áp dụng cho source sau commit7514b38; bộ build phải được xác nhận riêng. Xem AGENTS.md trước mọi lần sửa/debug.

## Nhận diện thông báo
- Mỗi thông báo ứng dụng qua DiagnosticMessageBox hoặc _Thong_Bao_Can có remark ở đầu. WC-UI-<tệp>-<dòng> chỉ chính xác nơi gọi trong source của build; mã WC-SAVE/WC-LOAD là mã nghiệp vụ ổn định.
- Popup có thêm phiên bản và buildId (MVID rút gọn). Lượt lưu có operationId sau dấu#. Chụp cả hộp thoại/thanh trạng thái và góc phiên bản; dùng operationId tra log.
- Log ở %LocalAppData%/Weigh_Chemical/Logs/weigh-yyyyMMdd.log: thời điểm, build, code, operation, phase, elapsedms, context/error. Không ghi password/connectionstring/rawQR/FaceID; không log liên tục từng số cân.

| Mã | Ý nghĩa | Xử lý |
|---|---|---|
| WC-SAVE-WAIT | Đang chuẩn bị/ổn định; chưa xác nhận commit | Chờ thông báo cuối |
| WC-SAVE-PARTIAL | Tua trung gian SQLite; chưa hoàn tất tổngSQL | Đưa cân về0 rồi cân tua sau |
| WC-SAVE-NOT-SAVED | Lỗi trước lệnh ghi, hoặc SQL trả về không ghi | Sửa nguyên nhân; giữ/đối chiếu tua tạm |
| WC-SAVE-REJECTED | SQL xác nhận từ chối lệnh ghi (trùng mẻ, điều kiện, schema/quyền hoặc deadlock) | Không tự cân lại; đối chiếu chi tiết và lịch sử |
| WC-SAVE-UNKNOWN | Lệnh ghi đã bắt đầu nhưng chưa có xác nhận commit | Không tự cân lại/hủy tua. Quản lý đối chiếu lịch sử, thùng và thực cân trước khi tiếp tục |
| WC-SAVE-COMMIT | SQL đã commit, đang đọc xác nhận/cập nhật UI | Đã lưu; chờ bước cập nhật, không ghi lại cùng lượt |
| WC-SAVE-REFRESH-<phase> | Đã commit nhưng đọc xác nhận/cập nhật UI lỗi | Không cân lại; bấm Tìm Kiếm để thử ĐỌC lại, không chạy INSERT |
| WC-SAVE-OK | Commit và cập nhật UI hoàn tất | Cân đơn chất còn lại hoặc hợp chất mới theo thông báo |
| WC-LOAD-REPORT | Lỗi đọc kế hoạch/chi tiết | Không tự kết luận lượt cân trước chưa lưu; kiểm tra kết nối rồi tải lại |
| WC-LOAD-PLAN-CHANGED | Danh sách chất thay đổi giữa hai bước đọc | Chưa áp dụng bảng thiếu công thức; tải lại |
| WC-MERGE-HISTORY | Đang chọn dòng giờ đã cân trong dải gộp | Chỉ xem; chọn dòng đen để cân phần còn thiếu. Muốn cân lại lịch sử, chọn Không gộp và đúng giờ đó |
| WC-MERGE-PLAN-CHANGED | Định mức nguồn của một hoặc nhiều giờ thay đổi so với lúc tải; thông báo ghi rõ hợp chất, ngày/xưởng, giờ, số cũ/mới và chênh lệch kg | Chưa cân: bấm Tìm Kiếm rồi quét lại. Đã có tua tạm hoặc đã lưu đơn chất: giữ dữ liệu, nhờ quản lý đối chiếu; không cân lại phần đã lưu |
| WC-CONFIG-PERCENT | Không đọc/convert được cấu hình sai số từ SQL | Dừng scan; kiểm tra cấu hình/kết nối, không lấy lỗi này làm tỷ lệ mặc định |
| WC-QUERY-SETUP | Đọc cấu hình máy/cân lỗi | Kiểm tra kết nối/bảng cấu hình, giữ lượt hiện tại để đối chiếu |
| WC-SCALE-INVALID | Số cân đang thiếu hoặc không hợp lệ | Dừng đếm; chờ số cân hợp lệ |
| WC-SCALE-UNSTABLE | Dao động quá1g hoặc ra khỏi Min–Max | Dừng đếm, chờ ổn định lại1s rồi đếm đủ thời gian cấu hình |
| WC-CONFIG-STABILITY | Thời gian chờ bị cấu hình âm | Sửa cấu hình; không bỏ qua kiểm tra ổn định |
| WC-SCAN-BUSY | Mã trước vẫn đang xử lý; chưa nhận mã mới | Chờ kết quả của lượt scan hiện tại rồi quét lại; giữ mã thùng |
| WC-SCAN-SLOW | Scan đang chờ quá15s, kèm phase/operation | Gửi ảnh hoặc log; không tự mở khóa hay ghi lại. Timer chỉ chạy khi UI còn xử lý sự kiện |
| WC-SCAN-NOT-READY | Báo cáo/chi tiết chưa sẵn sàng | Chờ tải xong; nếu đã commit nhưng refresh lỗi thì dùng Tìm Kiếm để đọc xác nhận |
| WC-SCAN-NOT-FOUND | Mã/tên không thuộc hợp chất đang chọn | Kiểm tra đúng mã trên nhãn; chưa bắt đầu cân |
| WC-SCAN-ERROR | Scan thất bại, kèm phase/operation/build | Đối chiếu log theo mã; không suy ra lượt cân trước chưa lưu |
| WC-SCAN-READY | Đã nhận đúng đơn chất và sẵn sàng cân | Cân bình thường; sau lưu chất chính scan thẳng chất phụ, không cần scan lại thùng |
| WC-SQL-READ-SESSION | Không khôi phục được chế độ đọc của kết nốiLVL mới mở | Dừng thao tác; kiểm tra kết nối/quyền SQL. Không tiếp tục truy vấnERP bằng trạng thái pool chưa được khởi tạo |

## Luồng nhanh và giữ dữ liệu
Sau commit không chạy TimKiemAsync/_Tong_Hoa_Chat toàn bảng. System/Extra đọc đúng ngày/giờ/xưởng/hợp chất/batch/mode từ Weigh_Chemical; không joinERP. Gộp giờ dùng snapshot actual vừa được đọc trong transaction. Recipe đang cân được giữ để tính lại chất phụ theo thực cân chính. Các dòng khác và kế hoạch không tự thay đổi.

Nếu refresh sau commit lỗi, giữ receipt, chặn serial/scan trên dữ liệu cũ và bật Tìm Kiếm cho đọc lại. Không tự retry INSERT. Chỉ xóa partial của đúngkey khi đã có xác nhậnSQL. Lỗi trước commit và lỗi kết quả không rõ phải được báo khác nhau.

Tải kế hoạch LVL đọc trước danh sách mã của khung giờ, lấy công thức/tênERP theo danh sách đó một lần trong request; không cache tỷ lệ cũ qua nhiều lượt. Bảng tạm chỉ thuộc query đọc. Đối chiếu đầy đủ schema/giá trị/số dòng/duplicate trước-sau và kiểm tra đổi danh sách khi đang tải. Nhà máy khác giữ nguồn cũ.

## Checklist bắt buộc trước debug/giao bản
- Xem diff, source/build đúng phiên bản, remark tra được nơi gọi và log có phase/timing.
- Test lỗi trước ghi, lỗi trong ghi không rõ, commit rồi refresh timeout, đọc lại không INSERT, double-scan/serial và hủy.
- Test trạng thái grid/counter, đơn chất phụ theo thực cân chính, me-15/me-n, g0.4/kg, Extra0/1/2, LVL SplitBatchNo, gộp nhiều giờ và rollback.
- Ghi thử chỉLocalDB/SQLite riêng. Đo live chỉSELECT; không tăng timeout để che truy vấn chậm hoặc sửaSQLserver/index/DDL sản xuất khi chưa được cho phép.
- Không hứa tốc độ tuyệt đối khi mạng/ERP/SQLserver lỗi. Đo và nêu phạm vi đã xác minh, giữ log để phân biệt kết nối/SQL/refresh.

## Kết quả kiểm chứng ngày 04/12/2026

- Build Debug .NET Framework4.8.1/x64, phiên bản27.5.0.5. Bộ kiểm tra nghiệp vụ liên quan đạt673 kiểm tra, gồm57 kiểm tra giao diện/lưu bằng form ẩn và LocalDB,16 kiểm tra outcome/remark. Không chạy ghi thử lên SQL vận hành.
- Ca LocalDB khóa dòng gây timeout thật: giao diện vẫn xử lý sự kiện; sau timeout giữ trạng thái ĐÃ LƯU và receipt, nút Tìm Kiếm chỉ đọc lại, không INSERT trùng. Đã kiểm tra hủy khi đang ghi, bấm đọc lại đồng thời và kết quả đọc cũ đến muộn.
- Đọc xác nhận riêng hợp chất trên server:74ms lần đầu,7ms hai lần sau. Đây là thời gian đọc xác nhận, không phải thời gian trọn lượt cân/lưu.
- Đối chiếu truy vấn tổng trước/sau: B5 ngày04/12/2026 giờ15h30–16h30 khớp17 dòng/374 ô; ba mẫu lịch sử/rỗng khớp726 ô, gồm schema/giá trị/số dòng/duplicate. Nguồn tỷ lệ LVL vẫn là LIY_ERP; nhà máy khác giữ nguồn cũ.
- Tải toàn bộ mẫu có dữ liệu khoảng1.0–1.7s khi đo, chưa chứng minh nhanh hơn bản gốc. Cải thiện chính là bỏ tải toàn bảng/ERP sau mỗi lần lưu đơn chất và giới hạn công thức theo các mã của báo cáo. Chưa tái hiện lại timeout sản xuất30–60s để quy hết cho mạng hay server.
- Chưa nghiệm thu bằng cân/camera và thao tác người vận hành thật. Không tăng version, push hoặc mở app trong nhiệm vụ này; cần triển khai bộ build đã kiểm tra để các remark mới xuất hiện trên máy chạy.
Phase refresh: READ_COMMITTED=đọc/xác nhận SQL; PROJECT_DETAILS=tính chi tiết; LOCAL_CLEANUP=dọn tua tạm đúng key; APPLY_UI/COMPLETE_UI=cập nhật/mở khóa giao diện. WC-SCAN-RECIPE-CHANGED báo snapshot công thức/định mức không khớp khi scan; chưa bắt đầu cân, cần tải lại.

Phase scan: CHECK_INPUT, CHECK_BOX, READ_RECIPE_NAME/CODE, CHECK_RECIPE, READ_TARE, READ_HARDENER, READ_TOLERANCE, USER_INPUT (dialog chủ động, không cảnh báo chậm), ARM_WEIGHING. WC-SCAN-PHASE/END trong log dùng operation riêng của scan, không dùng lại operation của lần lưu trước. Không ghi rawQR. Cảnh báo15s không hủy tác vụ SQL hoặc cho phép tác vụ cũ ghi đè lượt mới. Xem [kiểm tra scan đơn chất thứ hai](second-component-scan-2026-12-07.md) cho kết quả và giới hạn.

PhaseLOCK_REPORT bổ sung trong build4d1a262b: chờ đăng ký khóa báo cáo trướcCHECK_BOX. Đã sửa raceasync void/_Insert_ScanLock đóng nhầm kết nối của kiểm tra thùng. LỗiCHECK_BOX không phải lỗi tài khoản; nhãn cũ_Check_UserID trong helper này đã đổi về_Check_Qrcode_Box. Xem [báo cáo và kiểm tra quét thùng kế tiếp](box-scan-connection-2026-12-08.md).

Bản váa0f155ec: đã tái hiện serverLVL giữSerializable trong pool sau commit khiếnREAD_RECIPE_NAME timeout. OpenConnect khôi phụcRead Committed khi mới mởLVL; không reset kết nối đang mở hoặc hạtransaction ghi. Kiểm traPooledReadIsolationTests6 + caWP01000109 thực cân1299.0g/chất phụ64.9g. Xem [bằng chứng và phạm vi](scan-pooled-isolation-2026-12-07.md).

Các dòng khác không fullreload tự động sau mỗi đơn chất. Khi kế hoạch hoặc máy khác thay dữ liệu, tải lại bằng Tìm Kiếm khi không đang cân để đồng bộ toàn bảng. Kiểm tra trùng trước ghi vẫn đọc dữ liệu server.

WC-SAVE-EXISTS báo đơn chất/mẻ đã có dữ liệu và dừng polling tự lưu; cần đối chiếu lịch sử. WC-CANCEL-AFTER-SAVE báo SQL đã commit trong lúc chờ dừng, nút Hủy không hoàn tác dữ liệu đã lưu. WC-CANCEL-READY chỉ hủy thao tác hiện tại, giữ các lượt đã commit.

Bổ sung gộp lịch sử ngày04/12/2026:701 kiểm tra liên quan đạt, build Debug27.5.0.5. A đã cân hiện xanh riêng, B còn thiếu hiện đen; save/quick refresh chỉ cập nhật phần đang cân, không đổi lịch sử A. Kiểm tra cụ thể và phạm vi tại docs/superpowers/plans/2026-12-04-merged-completed-hours.md; vẫn chưa nghiệm thu bằng cân thật.

Kiểm tra ngày04/12 phát hiện đọc cấu hình đồng bộ và countdown thừa vòng; các vấn đề đó đã được sửa/kiểm chứng ngày07/12 trong [đánh giá hệ thống](system-audit-2026-12-07.md). Báo cáo04/12 giữ làm bằng chứng trước sửa. Test form ẩn cần Application.Run để tái hiện WindowsFormsSynchronizationContext; chỉ Application.DoEvents chưa đủ chứng minh hành vi UI thật. Ngưỡng ổn định hiện tại là1g cho cả G/KG, trước countdown vẫn cần đứng yên1s.
