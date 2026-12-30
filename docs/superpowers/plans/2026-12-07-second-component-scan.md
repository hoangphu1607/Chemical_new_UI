# No. và scan đơn chất thứ hai

Yêu cầu: sửa thứ tự No. trên grid và tái hiện scan/lưu liên tiếp các thành phần mà không khởi động lại. Dữ liệu mẫu người dùng:07/12/2026/B5/10h30–11h30, WP01000260, No.9, mã giả lập LVL86029. Ảnh cũng cho thấy WP01000177 lưu xong chất chính nhưng chờ scan chất phụ.

- [x] Đọc dữ liệu/công thức/trạng thái thực tế và active-query nếu có bằng SELECT; sao chép fixture về LocalDB, không scan/ghi thử vào production hoặc đăng nhập thay người dùng.
- [x] Regression No.1,2,…,6-1/6-2,10 và full scanner callback→lưu chính→callback chất thứ hai trên đúng SQL LVL, có Application.Run. Phân biệt query chậm với vòng chờ nội bộ.
- [x] Sửa tối thiểu lỗi No. và bỏ scan âm thầm đã tái hiện; chuẩn hóa mãW. Giữ định mức động, sai số, me-15/me-n, gộp/Extra và kết quả commit. Thêm phase/op để xác minh chờ vô hạn chưa tái hiện được.
- [x] Kiểm tra lại ca cụ thể cùng các suite giao điểm, build output riêng nếu app đang chạy; báo nguyên nhân, số đo và phạm vi trong docs/second-component-scan-2026-12-07.md. Nguyên nhân chờ vô hạn ở máy người dùng vẫn chưa xác định.
