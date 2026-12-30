# Kiểm tra scan/lưu và độ phản hồi giao diện — 04/12/2026

Source phiên bản27.5.0.5 sau thay đổi lịch sử gộp giờ. Kết luận: luồng bình thường lưu được, không ghi trùng trong các ca thử; còn hai điểm cần xử lý trước khi khẳng định giao diện không đứng khi SQL chậm. Nhiệm vụ này chỉ thêm kiểm thử/báo cáo, chưa sửa hai điểm đó trong code sản phẩm.

## Phạm vi an toàn và cách chạy

- Tests/ScanSavePerformanceTests.cs gọi hàm nhận mã đã giải mã _TimTenHoaChatTheoMa, LoadFocusedChemicalAsync và SaveWeighingAsync thật của form, dùng Application.Run để có đúng WindowsFormsSynchronizationContext. Có bật kiểm tra truy cập control khác luồng. Không chạy Form.Load, cổng cân, camera hay máy scan vật lý.
- Vì DB_SQL.ConnectDB có getter địa chỉ server cố định, bộ build riêng trong workspace artifacts/scan-save-performance thay hai getter kết nối bằng ReadConnection và từ chối mọi connection không thuộc LocalDB/CodexScanPerf_*. Hộp thoại bất ngờ trở thành exception trong bộ test để không treo test ở cửa sổ modal. Các adapter này không được đưa vào bộ app giao người dùng; code nghiệp vụ scan/lưu/ổn định không thay.
- Dữ liệu ghi chỉ ở database LocalDB ngẫu nhiên và SQLite riêng; finally xóa đúng database test. Server vận hành chỉ chạy probe SELECT. Build vận hành bin/Debug không bị thay bằng bộ test.

## Kết quả luồng bình thường

6 lượt cân các hợp chất khác nhau, luân phiên cân1/cân2 và đơn vịKG/G;600 sự kiện scan đúng/sai trong lúc đang cân.57 kiểm tra của workload đạt: mỗi lượt đúng1 bản ghi, giữ định mức khi scan lặp, commit/refresh hoàn tất, grid/counter mở cho chất tiếp theo, có remarkWC-SAVE-OK. Không thấy crash hoặc ghi trùng trong workload này.

| Lượt | Cân | Đơn vị | Tải chi tiết (ms) | Nhận mã scan (ms) | Lưu gồm chờ ổn định (ms) |
|---|---|---|---:|---:|---:|
|0|1|KG|382|236|4496|
|1|2|G|56|138|4417|
|2|1|KG|45|170|4443|
|3|2|G|48|167|4437|
|4|1|KG|44|155|4425|
|5|2|G|43|138|4363|

Khoảng ngắt xử lý sự kiện UI lớn nhất381ms, chủ yếu lần tải đầu. Không quan sát khoảng đứng>=1s trong workload bình thường. Đây không phải cam kết máy/mạng vận hành luôn có các số đo này.

## Hai phát hiện

1. **Có thể đứng giao diện khi đọc cấu hình sai số chậm.** Giữ khóa bảng Weigh_Chemical_Percentage2.5s trong LocalDB, ép cache miss, gọi GetChemicalPercentageConfigAsync trên WindowsFormsSynchronizationContext thật: hàm2514ms, khoảng ngắt sự kiện UI2528ms. Nguyên nhân tại Cls/ClsExecuteSQL.cs: GetChemicalPercentageConfigAsync vẫn gọi SqlDataAdapter.Fill đồng bộ. Cách khắc phục: đọc bằng ExecuteReaderAsync/ReadTableAsync thật, giữ nguyên dữ liệu/cache/routing; kiểm lại chính ca khóa bảng với yêu cầu UI vẫn chạy timer.
2. **Cấu hình đếm3 giây thực tế chạy4 giây.** Frm/Weigh_Chemical.cs: _Cho_On_Dinh lặp i=sogiay tới i>=0; mỗi vòng5x200ms. Với3, có4 vòng3/2/1/0. Đây là thời gian chờ do code, không phải toàn bộ do mạng. Cần điều chỉnh số vòng theo thời lượng cấu hình và kiểm riêng0/1/3 giây, dao động, ra ngoài Min–Max và hủy, giữ cửa sổ ổn định trước khi đếm như yêu cầu cũ.

## Timeout sau commit và server hiện tại

- Chạy lại30 kiểm tra scan đang cân;57 kiểm tra lưu/refresh/timeout/đọc lại bằng LocalDB đều đạt. Chạy thêm cùng57 kiểm tra refresh bên trong Application.Run: timeout đọc sau commit5055ms, timer UI vẫn chạy159 lần; giữ receipt/partial, báo ĐÃ LƯU, đọc lại không INSERT trùng, không reset lượt mới từ callback cũ.
- Probe SELECT trên server vận hành: đọc actual đúng chất/mẻ71/9/36ms; tổng B5 ngày04/12/2026 giờ15h30–16h30 là1593ms/17 dòng. Không tái hiện timeout30–60s trong phép đo này; chưa có bằng chứng quy tất cả chậm cho server hay mạng.
- Chưa nghiệm thu đầu vào máy scan/cân thật, độ ổn định tín hiệu COM, hoặc ghi lên database sản xuất. Cần xử lý hai phát hiện và chạy lại các ca âm trước nghiệm thu thực tế.
