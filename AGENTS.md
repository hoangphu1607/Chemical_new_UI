# Yêu cầu bắt buộc khi sửa/debug Weigh_Chemical

Bản đồ luồng phần mềm và trách nhiệm class: [docs/architecture/WEIGH_CHEMICAL_ARCHITECTURE.md](docs/architecture/WEIGH_CHEMICAL_ARCHITECTURE.md). Dùng để định hướng đọc source; trước mọi sửa đổi vẫn phải kiểm tra `git status`, skill nghiệp vụ và luồng caller/callee thực tế.

Người dùng yêu cầu áp dụng cho mọi phiên sửa code về sau.

Trước khi debug hoặc chạy bản vừa sửa:
1. Đọc git status, skill liên quan và docs/diagnostics-save-load.md; xác nhận đúng bộ build/remark. Rà đường scan -> giới hạn/ổn định -> SQLite -> SQL write/commit -> cập nhật UI.
2. Kiểm tra thông báo của nhánh bị sửa: phải có remark xác định được code, vị trí gọi hoặc operation và build. Dùng DiagnosticMessageBox thay MessageBox trực tiếp; dùng _Thong_Bao_Can với code rõ cho save/load. Không đưa mật khẩu/connectionstring/rawQR/FaceID vào log.
3. Kiểm tra riêng chưa gửi ghi, bị từ chối, chưa xác định kết quả ghi, đã commit và lỗi refresh sau commit. Không báo chưa lưu khi đã commit; không tự retry INSERT từ serial hoặc nút tải lại. Giữ tua tạm khi kết quả ghi chưa rõ.
4. Kiểm tra hiệu năng: không full reload/đọc ERP toàn bộ sau mỗi đơn chất. Dùng snapshot đúng ngày/giờ/xưởng/hợp chất/batch/mode. Chạy ca lỗi đọc sau commit, đọc lại không ghi lặp, counter/compound completion, g/kg, me-15/me-n/Extra/MERGE liên quan.
5. Với SQL/load: đối chiếu schema, giá trị, số dòng/duplicate trước-sau; đo timing bằng dữ liệu phù hợp. Chỉ ghi thử LocalDB/SQLite cô lập; không thử ghi sản xuất. Báo rõ phụ thuộc mạng/server và điều chưa kiểm chứng; không hứa mọi môi trường luôn nhanh.
6. Rà Manage trước hoàn tất, build đúng .NET4.8.1/x64. Không tự kill phiên cân, thay schema, tăng version hoặc push nếu yêu cầu hiện tại chưa cho phép.

Đây là quy trình phải thực hiện trong mỗi nhiệm vụ; không phải dịch vụ tự chạy khi agent không hoạt động.

## Bảo vệ tính năng đã hoạt động — yêu cầu thường trực của người dùng

Áp dụng cho mọi nhiệm vụ thay đổi code, SQL, cấu hình hoặc bản build về sau:

1. **Không tự ý thay đổi tính năng cũ đang chạy tốt khi thêm/sửa tính năng khác.** Không tự bỏ cột, vô hiệu hóa luồng, đổi công thức, điều kiện, đơn vị, khóa dữ liệu hoặc trải nghiệm đã được chấp nhận ngoài phạm vi yêu cầu. Sửa lỗi phải khôi phục hành vi đã thống nhất, không làm đổi các tính năng khác.
2. **Nếu buộc phải thay đổi một tính năng cũ đang chạy tốt, phải hỏi ý kiến người dùng trước khi thực hiện phần thay đổi đó.** Trình bày cụ thể hành vi trước/sau, lý do bắt buộc, phần bị ảnh hưởng và cách quay lại. Tiếp tục phần công việc độc lập đã được cho phép; không coi phê duyệt một tính năng mới là phê duyệt mọi thay đổi liên quan.
3. **Bắt buộc dùng skill Manage trước khi sửa và rà lại diff cuối.** Đối chiếu toàn bộ danh mục skill dự án và bản đồ phụ thuộc; đọc các skill thực sự bị tác động (debug-weigh-chemical, combine-time, me-n, me-15, outlist, cameraid-login, manage-git, run-weigh-chemical, upgradewc khi có liên quan). Theo cả nơi tạo và nơi sử dụng dữ liệu; không chỉ kiểm tra hàm đang sửa. Manage là quy trình kiểm tra của agent, không phải bảo đảm tự động rằng mọi lỗi đều bị phát hiện.
4. **Giữ mốc trước sửa và kiểm thử hành vi cũ tại các điểm giao nhau.** Ghi đúng branch/HEAD/build; giữ riêng thay đổi chưa commit và bộ app cần quay lại. Chỉ ghi thử vào LocalDB/SQLite cô lập. Không sửa/khôi phục database vận hành để quay lui code làm mất dữ liệu đã cân.
5. **Không kết luận đã sửa xong chỉ vì build hoặc giả lập đạt.** Kiểm thử tái hiện lỗi trước/sau, hành vi mới và các tính năng cũ bị tác động; nêu rõ trường hợp chưa tái hiện/chưa thử bằng thiết bị thật. Nếu chưa có bằng chứng, báo đúng giới hạn, không khẳng định tính năng cũ vẫn tốt hoặc lỗi đã hết.
6. Ca hồi quy bắt buộc khi sửa scan/lưu: **quét thùng một lần → scan/cân/lưu đơn chất thứ nhất → giữ nguyên thùng → scan/cân/lưu đơn chất thứ hai trong cùng hợp chất, không tắt app**; kiểm tra màn hình chờ được đóng, SQL chỉ ghi đúng từng chất, trạng thái chờ được phục hồi và dữ liệu chất đã lưu được giữ nguyên. Rà thêm No. tăng dần, g/kg và Min–Max, tỷ lệ, chia tua>15kg, chia dòng n-1/n-2, gộp giờ và Cân thêm theo ảnh hưởng thực tế.
7. Khi sửa kết nối/transaction: server LVL đã xác minh là10.0.1600.22, giữ mức cô lậpSerializable sau commit và trả kết nối vào pool. Luồng đọc mới phải khởi tạo đúngRead Committed; không hạ mức cô lập của transaction ghi đang chạy. Chạy `Tests/PooledReadIsolationTests.cs` cùng ca scan liên tiếp và các kiểm tra ghi/rollback liên quan; chỉ giả lập bằng LocalDB mới mặc định không đủ phát hiện trạng thái pool của server cũ.
8. Khi sửa scan thùng/khóa báo cáo: thao tác SQL phải trả Task để caller await và bắt lỗi; không dùng async void cho hàm nghiệp vụ SQL. `_Insert_ScanLock` dùng kết nối của DB_SQL, không được đóng `ClsExecuteSQL.con` của thao tác khác. Kiểm thử thêm **cân đủ hợp chất A → quét thùng B → cân đủ hợp chất B** với `Info.LockScanner` có dữ liệu, kể cả ghi khóa bị chậm; không chỉ gán sẵn nhãn mã thùng trong fixture. Kiểm tra chặn đổi thùng khi cân dở, lỗi khóa có thể await và kết nối do caller quản lý được giữ nguyên.

## Quy trình bắt buộc sau khi sửa code

Áp dụng sau mọi thay đổi code trước khi bàn giao cho người dùng:

1. **Test lại tất cả các trường hợp liên quan** (unit test, LocalDB/SQLite tạm cô lập, ca hồi quy scan/lưu/gộp giờ/Cân thêm/chia mẻ theo phạm vi ảnh hưởng; không ghi thử vào DB vận hành).
2. **Nếu còn sai sót thì tự sửa tiếp theo tinh thần `/goal`** (lặp lại vòng phân tích → sửa → chạy lại toàn bộ test cho đến khi không còn lỗi nào; nếu cần chạy phiên tự động kéo dài, khuyến nghị người dùng dùng lệnh `/goal`).
3. **Sau khi kiểm thử hoàn tất không còn lỗi:** build lại đúng chuẩn `.NET 4.8.1 / x64` và chạy app (`bin\Debug\Login_Weigh_Chemical.exe`) để người dùng test trực tiếp (kiểm tra trước để không tự kill phiên cân đang chạy trái phép).
