# Đánh giá scan, định mức, chia tua/mẻ và lưu — 07/12/2026

Đã sửa các lỗi có bằng chứng, kiểm thử lại và mở app tới cửa sổ Login; cần xác nhận nguyên nhân cửa sổ sau đó đóng bình thường. Bản chạy Debug27.5.0.5/.NET4.8.1/x64, buildId0b2b7bb1. Không thay schema, tỷ lệ phối trộn, dữ liệu vận hành, version hoặc push. Working tree trước sửa được sao lưu đầy đủ trong workspace artifacts/system-audit-backup-20261207-082817; nhánh Git chỉ giữ commit cũ không thay thế bản sao này.

## Các lỗi đã sửa

- GetChemicalPercentageConfigAsync: dùng SQL bất đồng bộ thật với kết nối riêng. Cache lấy khóa từ đúng ReadConnection, đọc/ghi cache được khóa để không trộn các database. Lỗi SQL/cấu hình báo WC-CONFIG-PERCENT, không im lặng trả về sai số mặc định. Nhánh tương thích cũ khi bảng/ChemicalType chưa tồn tại vẫn giữ nguyên; factoryLVL hiện có đủ4 loại theo phép đọc thực tế.
- DB_SQL.ConnectDB.FillDataTable/SelectData: không còn dùng SqlDataAdapter.Fill và kết nối static chung ở các đường đọc này. Mỗi lượt mở/đóng kết nối riêng, await query, giữ tham số và routing nhà máy. Lỗi đọc cấu hình cân báo WC-QUERY-SETUP thay vì trảnull và gây lỗi tiếp theo.
- _Cho_On_Dinh: cấu hình0/1/3 giây không còn thêm một vòng chờ ở số0. Luôn kiểm tra số cân, kể cả cấu hình0; dừng khi thiếu số cân, ra ngoài Min–Max, dao động hoặc hủy. Remark WC-SCALE-INVALID/WC-SCALE-UNSTABLE/WC-CONFIG-STABILITY phân biệt trường hợp.
- Ngưỡng ổn định thống nhất1g cho G/KG theo yêu cầu cũ; trước đó KG cho phép5g. Giữ nguyên cửa sổ ổn định1s trước countdown. Màu/định mức/chia tua và các transaction ghi không được thay bằng thao tác auto-save khi scan.

## Kiểm chứng

718 kiểm tra hồi quy đạt trên build từ source sản phẩm: scan sai/lặp30, chia tua/SQLite38, định mức55, hiển thị132, routing batch29, Cân thêm UI39, gộp UI20, hàng đợi tải9, refresh projection17, nguồn công thức42, mode10, insert/migration59, Cân thêm integration55, gộp transaction109, refresh/error57, cấu hình5 và countdown12.

Các ca mới đã chạy thất bại trước sửa: cache lấy nhầm database, SQL chặn UI, lỗi cấu hình bị nuốt; đếm3s thành4s, nhận dao động2g ở KG, nhận mất số cân. Sau sửa: đếm0s khoảng2ms,1s1110ms,3s3233ms; hủy/Min–Max/1g/0.4g đều đạt. Sai số thời gian còn phụ thuộc scheduler Windows/UI.

Workload form thật dùng Application.Run và kiểm tra truy cập khác luồng, trên bộ build test chỉ đổi routing về LocalDB và biến popup bất ngờ thành exception. Các adapter không có trong binary chạy người dùng.96 kiểm tra toàn luồng đạt:

- 6 lượt scan/lưu luân phiên2 cân, G/KG;600 sự kiện scan đúng/sai trong lúc đang cân, không đổi định mức/ghi trùng.
- Tua30kg chọn15kg bằng dialog thật của chính tiến trình test:14.5kg chỉ lưu SQLite, giữ tải không nhận lại; cần nhiều số0 ổn định rồi đích tua cuối15.5kg. Kết thúc có1 bản ghi SQL30kg, dọn đúng partial đã xác nhận.
- n-1/n-2 phải scan/cân riêng; scan không tự ghi; batch khác nhau không nhận số cân của nhau; scan lại n-1 đã lưu bị từ chối. Bài kiểm tra SQL riêng còn xác minh LVL SplitBatchNo, NULL=1, race và rollback.
- Khóa đọc cấu hình2.5s: phương thức vẫn chờ dữ liệu2540ms nhưng UI không đứng; khoảng ngắt sự kiện lớn nhất236ms. Reader chung bị trì hoãn1s vẫn cho UI chạy32 tick; hai truy vấn tên cân đồng thời đúng tham số, không dùng chung connection.

Kiểm tra bản đầu thất bại của fixture vì bản tin cân giả lập thiếu Unit sau unload và vì dùng lại SQLite của lần test trước; đã sửa fixture gửi cả value+unit và SQLite riêng mỗi lần. Không sửa nghiệp vụ để bỏ kiểm tra thiếu đơn vị hoặc xóa partial vận hành.

## Tốc độ đo được

| Phần đo | Kết quả | Phạm vi |
|---|---|---|
| Scan mã đã giải mã |156–282ms|LocalDB, không gồm thiết bị scan vật lý|
| Tải chi tiết |22–41ms khi ấm;330ms lần đầu|LocalDB/form|
| Lưu gồm countdown3s |3355–3481ms|LocalDB/form; chưa gồm cửa sổ đứng yên1s trước khi gọi lưu|
| INSERT thành công |21 mẫu,1–139ms, trung vị7ms|LocalDB; không phải tốc độ ghi server sản xuất|
| Đọc cấu hình LVL |67ms|Server vận hành, chỉ SELECT|
| Tải tổng ngày07/12/2026, B1,15h00–16h00 |1232ms/12 dòng|Server vận hành, chỉ SELECT|
| Đọc actual mẫu có2 dòng |57ms lạnh,7/7ms khi ấm|Server vận hành, chỉ SELECT|

Không tái hiện timeout30–60s trong lượt đo này. Đọc sau commit vẫn chỉ lấy đúng hợp chất/batch/mode; suite xác minh lỗi đọc sau commit giữ trạng thái ĐÃ LƯU, đọc lại không INSERT và giữ partial khi kết quả chưa rõ. Không tăng timeout để che query chậm.

## Bản mở để test

Build Debug từ source thật đã đạt, kiểm tra không có TestOnlyDialog hay routingLocalDB trong bản sản phẩm. App đã mở2 lần tới MainWindowTitle=Login, Responding=True (PID13024 rồi3676). Lần thứ hai giữ cả host chờ WaitForExit: app vẫn đóng với exitcode0, không thấy Application Error/.NET Runtime crash tương ứng. Chưa xác định do người dùng chủ động đóng hay hành vi ứng dụng; đã hỏi người dùng và đang chờ trả lời. Không tự sửa luồng đóng/login hoặc tự đăng nhập khi chưa có bằng chứng. Công cụ quan sát Windows báo native pipe không khả dụng, nên chỉ xác nhận tiến trình/title, chưa nghiệm thu UI đăng nhập. Không đăng nhập tự động hoặc cân/ghi thử trên production. LocalDB đã trả về trạng thái dừng sau khi kết thúc.

Giới hạn: chưa nghiệm thu cân COM/máy scan/camera thật và mạng xưởng; chưa đo INSERT trên production vì không ghi thử vào bảng vận hành. Các kết quả trên không là cam kết toàn hệ thống không còn mọi lỗi hoặc mạng/server luôn nhanh. Cần người dùng đăng nhập và thử thiết bị thật trên app vừa mở.
