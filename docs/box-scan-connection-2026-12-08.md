# Lỗi CHECK_BOX khi quét thùng cho hợp chất kế tiếp

Ảnh của người dùng ghi build27.5.0.5/a0f155ec, operationf4dc0bca/0e6db0ea/be8ba7b2, phaseCHECK_BOX. Lỗi xuất hiện sau khi hoàn tất một hợp chất và quét thùng cho hợp chất tiếp theo. Thông báo gồmWC-SQL-READ-SESSION hoặc “Invalid operation. The connection is closed.”

## Nguyên nhân đã tái hiện

`ProcessQRCodeAsync` gọi `_Insert_ScanLock` bằngasync void nên không chờ phần ghi khóa kết thúc, rồi chạy `_Check_Qrcode_Box` trên `ClsExecuteSQL.con`. Hàm ghi khóa thực hiện SQL quaDB_SQL nhưng trongfinally lại đóng `this.con`, dù không sở hữu kết nối này. Khi callback ghi khóa hoàn tất muộn, nó đóng kết nối đang được bước kiểm tra thùng/mở session sử dụng. Vì vậy ảnh có thể báo lỗi ởSET READ COMMITTED hoặc tại câuSELECT kiểm tra thùng, tùy thời điểm hai tác vụ chạy chồng.

Regression trước sửa dùngLocalDB riêng: giữ khóa bảngScanLock để trì hoãn callback, đồng thời cho kiểm tra thùng chờ trên bảngBox; mở khóaScanLock trước. Binary cũ báo đúng “Error _Check_UserID: Invalid operation. The connection is closed.” và kiểm tra ownership thất bại. Đây là lỗi phối hợp tác vụ/quyền sở hữu kết nối đã chứng minh, không phải căn cứ để đổi quyềnSQL, bỏ kiểm tra thùng hoặc gỡ bản vá scan đơn chất thứ hai.

Ca kiểm thử trước chỉ gán sẵn nhãn thùng; chưa bao phủ toàn bộ quét thùng kế tiếp với danh sách khóa báo cáo có dữ liệu. Đã bổ sung đúng hành trình này để tránh lặp lại khoảng trống kiểm chứng đó.

## Sửa tập trung

- `_Insert_ScanLock` trảTask; caller await với phaseLOCK_REPORT trước bướcCHECK_BOX. Lỗi SQL được trả về tác vụ để luồng scan xử lý.
- Bỏfinally đóng `this.con` khỏi hàm ghi khóa. DB_SQL vẫn quản lý các kết nối mà nó sử dụng.
- Giữ SQL ghi khóa, danh sách ngày/giờ/RY/chuyền và thứ tự các điều kiện nhận thùng như cũ. Cân thêm vẫn bỏ qua khóa báo cáo. Hủy thao tác đã chờ_activeScanTask nên nay chờ cả phần ghi khóa trước khi dọn/reset.
- Đổi nhãn lỗi đặt nhầm_Check_UserID trong hàm kiểm tra thùng thành_Check_Qrcode_Box. Không đổi xử lý tài khoản/quyền đăng nhập.
- Đã đối chiếu snapshot: hàmOpenConnect chứa bản vá isolation trước đó giữ nguyên từng ký tự; transaction ghi, công thức, sai số, batch/marker và các lệnh ghi cân không sửa.

## Kiểm chứng và Manage

- `BoxScanConnectionTests`:10 kiểm tra đạt trênLocalDB, gồm lỗi chạy chồng đã tái hiện trước sửa, callback trễ không đóng kết nối caller, inputnull/rỗng, ghi khóa mới cho hai giờ giữ đúngTimework, lỗiSQL208 được await và không đóng kết nối khác.
- Full form vớiApplication.Run và form hiện ngoài màn hình:128 kiểm tra đạt. Bao gồm quét thùng hợp lệ bằng callback thật sau giải mã, khóa báo cáo có dữ liệu, lưu đủ hai thành phầnA → quét thùngB → lưu đủ hai thành phầnB không restart; mỗi chất giữ đúng thùng; quét lặp khi khóa đang chờ không tạo tác vụ chồng; thùng lạ bị từ chối; đổi thùng khi cân dở bị chặn và giữ chất đã lưu; Cân thêm vẫn nhận thùng dù bảng khóa báo cáo đang bị khóa.
- Thời gian trongfixture: quét thùng bình thường75ms; ca cố tình giữ khóa700ms hoàn tất763ms; Cân thêm45ms. Không dùng các số này để bảo đảm tốc độ mạng/server vận hành.
- Regression dự án718 kiểm tra đạt: gram/kg, ổn định, tỷ lệ/nguồn công thức, me-n/LVL key, me-15/SQLite, merge/Extra, rollback/outcome/refresh.
- `PooledReadIsolationTests`:6 kiểm tra đạt trên binaryDebug cuối, giữ bản vá scan chất thứ hai và transaction ghiSerializable.
- Review độc lập không tìm thấy blocker trong diff tập trung; Manage đối chiếu scan/hủy, combine-time và outlist. Không đổi điều kiện nghiệp vụ cũ để giải quyết xung đột kết nối.

Tất cả ghi thử chỉ vàoLocalDB/SQLite riêng. Chưa nghiệm thu lại bằng scannerRawInput/WM_INPUT và cânCOM thật trên máy trong ảnh. Không thể suy ra mọi lỗi đều hết chỉ từ các kiểm tra này.

## Bản build và quay lại

- Version27.5.0.5, build4d1a262b, .NET4.8.1/x64.
- Đã build vào `bin/Debug/Login_Weigh_Chemical.exe`; bộ sạch cùngDLL/config nằm tại `../artifacts/box-scan-20261208/app`.
- Gói `../artifacts/box-scan-20261208/Weigh_Chemical_27.5.0.5_BoxScan_4d1a262b.zip` dùng cùng binaryDebug, không chứa database máy cân.
- Snapshot nguồn trước sửa: `../artifacts/box-scan-20261208/before`; exe/pdb/config của bản trước nằm tại `before/bin`. Giữ dữ liệu vận hành khi quay lui; không restore database cũ.
- Chưa tăng version, commit/push hoặc tự mở/đóng app hay triển khai máy cân từ xa. AGENTS.md đã lưu yêu cầu ownership/Task và hành trình quét thùngA→B cho các lần sửa sau.
