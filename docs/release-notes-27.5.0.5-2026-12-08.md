# 27.5.0.5 — ổn định scan/lưu và quét thùng

Source được lưu trên nhánh `outlist_scan`. Bản đã build/test: .NET Framework4.8.1/x64, build `4d1a262b`. Số phiên bản ứng dụng giữ27.5.0.5; buildId dùng để phân biệt các bộ thử cùng version.

## Sửa lỗi scan và lưu liên tiếp

- LVL khôi phụcRead Committed khi mới mở kết nối để tránh kế thừaSerializable từ poolSQL2008 sau khi lưu. Transaction ghi vẫnSerializable. Giải quyết scan đơn chất thứ hai chờ ởREAD_RECIPE_NAME; xem [bằng chứng](scan-pooled-isolation-2026-12-07.md).
- Ghi khóa báo cáo trảTask và được await trướcCHECK_BOX; bỏ đóng nhầm kết nối của thao tác khác. Giải quyết quét thùng cho hợp chất kế tiếp báoconnection closed; xem [kiểm tra hành trìnhA→B](box-scan-connection-2026-12-08.md).
- Chuẩn hóa mãW chữ thường/khoảng trắng, báo rõ scan đang bận/chưa sẵn sàng và lưu operation/phase cho lượt scan.

## Tải dữ liệu và kết quả sau commit

- Đọc cấu hình/metadata bằng kết nối riêng và SQL bất đồng bộ; cache cấu hình sai số theo đúng chuỗi kết nối, báo lỗi cấu hình thay vì nuốt exception.
- Tải công thứcLVL theo danh sách hợp chất trong báo cáo, giữ nguồnERP; sau commit chỉ đọc lại đúng hợp chất/batch/mode để cập nhậtUI, không fullreloadERP sau mỗi đơn chất.
- Phân biệt chưa gửi ghi, SQL từ chối, kết quả ghi chưa rõ và đã commit nhưng refresh lỗi. Giữ receipt/tua tạm cần thiết; retryrefresh chỉ đọc, không INSERT lại. Giữ đích chất phụ theo thực cân chính.
- Thông báo có remark/code, operation và build; log không ghi rawQR/FaceID hoặc mật khẩu.

## Giao diện, gộp giờ và hồi quy

- No. tăng dần theo số, gồm n-1/n-2/n-10 và kiểu cũ6.2/6.10; giữ đúng dòng đang chọn khi refresh.
- Khi gộp giờ: các giờ đã cân hiện dòng xanh riêng để xem; phần chưa cân hiện đen để tiếp tục. Bảo vệ lịch sử khỏi scan/lưu/xóa qua luồng gộp, giữ snapshot và phân bổ đúng giờ đang cân.
- Chờ ổn định theo đúng thời gian cấu hình, kiểm tra số cân hợp lệ và ngưỡng1g cho cảG/KG.
- AGENTS.md yêu cầu dùngManage rà ảnh hưởng, bảo vệ tính năng cũ và hỏi trước nếu buộc phải đổi hành vi cũ đang hoạt động.

## Kiểm chứng đã thực hiện

- 718 kiểm tra hồi quy dự án đạt: chia tua>15kg/SQLite, me-n/LVL key, công thức, g/kg, ổn định, merge/Extra, transaction/rollback và refresh.
- 128 kiểm tra form/callback scan/lưu đạt, gồm cân đủA → quét thùngB → cân đủB không restart, khóa báo cáo chậm, sai thùng, chặn đổi thùng khi cân dở vàCân thêm.
- 10 kiểm tra ownership kết nối khi ghi khóa đạt;6 kiểm tra isolation pool đạt;5 kiểm tra No. trên binaryDebug cuối đạt.
- Lỗi pool được tái hiện bằng SELECT trên server thật. Các lệnh ghi thử chỉ chạy trongLocalDB/SQLite cô lập. Chưa nghiệm thu lại bằngRawInput/COM/camera vật lý trên máy vận hành.

Các báo cáo kiểm chứng trước khi nhận ảnh lỗi mới được giữ theo lịch sử, không thay thế kết quả cuối trong hai báo cáo sửa lỗi trên. Bộ build/database/fixture vận hành/log tại thư mụcartifacts không nằm trong commit nguồn.
