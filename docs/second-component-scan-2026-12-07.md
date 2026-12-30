# No. và scan đơn chất thứ hai — 07/12/2026

Cập nhật sau ảnhREAD_RECIPE_NAME/a16b05e9: đã tái hiện lỗi pool isolation trên server10.0.1600.22 và vá; xem [báo cáo nguyên nhân/bản vása0f155ec](scan-pooled-isolation-2026-12-07.md). Các đoạn chưa tái hiện bên dưới là lịch sử trước khi có ảnh/bằng chứng này.

Ngữ cảnh người dùng: ngày07/12/2026, B5, 10h30–11h30, No.9/WP01000260, mã người dùng giả lậpLVL86029. Scan thẳng đơn chất thứ hai; giữ mã thùng từ đơn chất thứ nhất. Ảnh còn có WP01000177 đã lưu chất chính và đang chờ chất phụ.

## Bằng chứng và kết luận

- SELECT tổng thực tế trả No. theo thứ tự8,1,5,6,4,2,9,3,7. Nhãn No. được gán theo số, nhưng thứ tự đầu ra không được bảo đảm. Regression trước sửa thất bại với chính thứ tự này. Đã sửa sắp xếp grid dạng số:1,2,…,6,6-1,6-2,6-10,7,…,10, cả kiểu cũ6.2/6.10. Không thay/đảo DataTable dùng chung, không đổi khóa hoặc số mẻ.
- WP01000260 có tổng định mức0.634kg; chất chínhW21600014998.040%, BộtBW2160004961.960%. Mã người dùng gửiw126000496 khác mã này. Đã thử riêng mã sai, chương trình báoWC-SCAN-NOT-FOUND và không lưu/cân; mã đúng chữ thường có khoảng trắng được chuẩn hóa.
- Bốn SELECT tìm tên hai thành phần của WP01000260/WP01000177 trên server trả một dòng mỗi lượt, khoảng271–382ms khi đo. Không chứng minh server luôn nhanh và không đủ để kết luận nguồn của hiện tượng chờ vô hạn trong ảnh.
- Dữ liệu SELECT được sao chép sang LocalDB riêng, giữ nhánh SQL LVL và cộtSplitBatchNo; dùng Application.Run và scanner callback thật sau bước giải mã. Các lượt scan→lưu chính→scan phụ→lưu phụ đều qua được, cả khi cân2 giữ tảiKG và cân1 truyềnG liên tục. ActorLVL86029 chỉ là dữ liệu fixture, không đăng nhập thay người dùng hoặc ghi lên database vận hành.
- Cố tình giữ khóa cấu hình SQL khi scan BộtB tái hiện một thiếu sót: mã scan mới bị bỏ qua âm thầm khi tác vụ scan trước còn chờ. Regression này thất bại trước sửa. Đã thêmWC-SCAN-BUSY và phase/op cho scan; khi SQL được mở khóa thì scan phụ tiếp tục bình thường, không có INSERT phát sinh do quét lặp.
- Sau15s chờ, WC-SCAN-SLOW báo phase, operation; không tự bỏ tác vụ cũ hoặc cho scan mới chạy chồng. Lỗi scan cóWC-SCAN-ERROR với build trong popup/log. Đây là chẩn đoán chờ chậm, chưa phải bằng chứng đã sửa được nguyên nhân chờ vô hạn trên máy thực tế. TimerWinForms không phát hiện được UI thread đã bị chặn.

## Phần đã sửa

- `Frm/Weigh_Chemical.cs`: sắp No. tại bind/format, chuẩn hóa mãW, cảnh báo chưa sẵn sàng/scan đang chạy, gắn phase vào hai đường tên/mã.
- `Frm/Weigh_Chemical.SaveFlow.cs`: giữ No. tăng dần sau refresh đúng hợp chất.
- `Frm/Weigh_Chemical.ScanFlow.cs`: operation/phase/thời gian, monitor15s, error có remark. Không đổi SQL/tỷ lệ/transaction, không fallback sang công thức cũ.
- `Tests/SummaryNoSortTests.cs`: fixture tự chứa; có thể truyền XML snapshot ngoài repo để đối chiếu đúngB5. Kiểm tra lựa chọn DataRow giữ nguyên khi vị trí dòng đổi.
- `Tests/ScanSavePerformanceTests.cs`, chế độcaptured-components: dùng fixture đọc thật ngoài repo, chuẩn hóa/loại mã sai, lưu liên tiếp, dòng đang chọn giữ đúng sau sort/refresh, serial giả lập, khóa SQL và hồi phục.

## Kiểm chứng

- Build Debug.NETFramework4.8.1/x64 thành công, output riêng; không chạm phiên app của người vận hành.
- SummaryNoSortTests:5 kiểm tra đạt trên fixture tự chứa và5 trên dữ liệuB5.
- Captured scan/save:77 kiểm tra đạt; BộtB nhận trong153–251ms ở các lượt không khóa của lần chạy cuối. Thời gian fixture không đại diện toàn bộ mạng/thiết bị thật.
- Regression dự án:718 kiểm tra đạt, gồm me-n/LVL key, me-15/SQLite, merge, Extra, gram/kg, ổn định, outcome/refresh sau commit. Đối chiếu ảnh hưởngManage: chỉ đổi cách hiển thị No. và xử lý/nhận diện scan; marker0/1/2, key mẻ, công thức và phân bổ vẫn giữ nguyên.
- Review độc lập không tìm thấy blocker mới hoặc vòng chờ vô hạn cụ thể; yêu cầu kiểm tra focus qua sort đã được bổ sung và đạt.
- Full-form performance:95 kiểm tra đạt, gồm600 sự kiện scan, cân thường, tua>15kg và n-1/n-2. Scan152–231ms, lưu gồm chờ ổn định3s khoảng3.3–3.8s trong fixture. Probe cấu hình khóa2.5s và hai SELECT đồng thời vẫn xử lý sự kiệnUI; đây không phải phép đo tốc độ sản xuất.
- Bộ build giao để đối chiếu: `../artifacts/second-component-20261207/app/Login_Weigh_Chemical.exe`, version27.5.0.5, buildId45591407, Amd64. Đây là build nguồn thật, không phải assembly đổi routing sang LocalDB dùng cho fixture. Mở từ cả thư mụcapp cùng DLL/config, không chép riêngexe.

## Giới hạn và bước đối chiếu máy thực tế

Chưa tái hiện được chờ vô hạn. Chưa kiểm thử thiết bị scanRawInput/WM_INPUT và cânCOM thật; fixture gọi callback sau giải mã. Không thể dùng70/77 kiểm tra hay build thành công để khẳng định ảnh lỗi đã được chữa dứt điểm. Khi xuất hiện lại, chụp cảWC-SCAN-SLOW/ERROR, phase, operation/build; đối chiếu logLocalAppData/Weigh_Chemical/Logs/weigh-yyyyMMdd.log để biết đang chờ truy vấn công thức, nhận diện hardener hay cấu hình sai số. Nếu UI đứng không đổi phase/timer không chạy, cần lấy trạng thái thread trên đúng máy thay vì quy cho SQL.

Snapshot trước nhiệm vụ: `../artifacts/second-component-20261207/before`; dữ liệu/SQL thử nằm ngoài repo. Bản sửa chưa tăng version, chưa commit/push. Không kết thúc hoặc khởi động lại app đang cân. Source hiện27.5.0.5; bộ đang chạy cần được phân biệt bằng buildId.

## Đối chiếu lại ảnh No. chưa tăng dần

Ngày07/12, app PID5172 chạy từ `bin/Debug/Login_Weigh_Chemical.exe`; log tảiB5/10h30–11h30 ghi build0b2b7bb1. Binary này không chứa hàmSortSummaryByNo. Bộ đã sửa trong `../artifacts/second-component-20261207/app` có hàm này, build45591407. Vì hai bộ vẫn cùng version27.5.0.5, chỉ nhìn version chưa đủ phân biệt. Đây là lỗi bàn giao outputDebug chưa cập nhật, không có bằng chứng thuật toán sort mới bị hỏng. Giữ phiên app đang mở; chờ người dùng đóng trước khi build vàoDebug. Bộexe/pdb/config cũ được sao lưu tại `../artifacts/no-sort-deployment-20261207/before`.

Người dùng xác nhận đã đóng app. Đã build nguồn thật vào đúng `bin/Debug`, .NET4.8.1/Amd64, version27.5.0.5/buildd1171dcc. Chạy trực tiếp regression với binary tạiDebug:5 kiểm tra fixture tự chứa và5 kiểm tra snapshotB5 đều đạt (thứ tự số, n-1/n-2/n-10, giữ đúng DataRow đang chọn, không thay DataTable dùng chung). Không sửa thêm công thức/SQL/metadata mẻ để xử lý lỗi bàn giao này. Helper kiểm chứng đã được xóa sau khi chạy; không tự đóng hoặc mở phiên cân.

## Tiếp nhận lại lỗi scan thứ hai vẫn chờ

Người dùng xác nhận máy thực tế vẫn lỗi; không được dùng các lượt giả lập trước để kết luận đã sửa dứt điểm. Kiểm tra workspace lúc tiếp nhận: không có tiến trìnhapp; log bảnd1171dcc chỉ có tảiB7 lúc11:16:06, chưa có operation scan của lượt lỗi mới. Chưa nhận được ảnh/remark trong tin nhắn báo lỗi này; đang yêu cầu đúng máy/xưởng/giờ/hợp chất và remark để đối chiếu.

Phát hiện lỗ hổng kiểm thử: form ẩn khiến `Control.Visible` của mọi control con luônfalse, nên assertion overlay đã ẩn trước đây chưa đủ mạnh. Đã bổ sung VisibleFixtureForm cho chế độcaptured-components: form mở ngoài màn hình, không kích hoạt; OnLoad/OnShown được bỏ qua để không chạySQLstartup/camera/COM. Test vẫn dùng Application.Run và callback thật sau giải mã. Lượt chạy mới78 kiểm tra đạt, trong đó xác nhậnparent formVisible=true; vẫn chưa tái hiện được lỗi chờ. Đây là sửa chất lượng test, chưa có bản váproduct mới.

Probe chỉSELECT trạng thái serverEIP có quyềnVIEW SERVER STATE: lúc đo không có truy vấnWeigh/GLUES/CLZL đang chậm trên1s. Chỉ là snapshot thời điểm đó, không loại trừ SQL/mạng/UI trên máy báo lỗi. Không ghi thử vàoSQL vận hành; chưa tăng version hay sửa timeout/ép mở khóa scan khi tác vụ cũ chưa xong. Cần log/remark hoặc trạng thái thread của đúng máy đang kẹt trước khi sửa tiếp.
