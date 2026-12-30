# Gộp giờ theo trạng thái — 27.5.0.6

Người dùng đã duyệt quy tắc và yêu cầu build/run: cùng hợp chất, các giờ chưa cân cộng thành một dòng đen; các giờ hoàn tất cộng thành một dòng xanh; có cả hai trạng thái thì giữ hai dòng riêng. Giờ cân dở giữ xử lý hiện tại. Chỉ thay cách tổng hợp hiển thị/lịch sử, không thay phân bổ/INSERT, đơn vị, chia mẻ hay Outlist. Bản27.5.0.5 và bundle cũ được giữ nguyên, không chuyển tiếp công việc27.5.1.0.

1. Thêm kiểm thử đỏ: hoàn tất cả hai giờ chỉ một dòng; tổng định mức/thực cân cộng chính xác cả hai, kể cả hai trọng lượng bằng nhau; chi tiết đơn chất/chuyền bao phủ đúng giờ. Giữ ca một xanh/một đen và hai chưa cân.
2. LoadAsync tạo một dòng lịch sử cho tập giờ đã hoàn tất; lưu tập giờ/định mức để đọc chi tiết. Dòng chưa cân giữ model/scan/lưu cũ. History vẫn bị chặn scan/Cân lại, refresh chỉ cập nhật dòng pending.
3. Form DS2/DS3 định tuyến lịch sử qua các giờ gốc, tránh truy vấn nhãn giờ tổng hợp như một ReportTime SQL.
4. Chạy LocalDB cô lập LVL/LHG và các kiểm thử UI/No./đơn vị/chia mẻ/scan/lưu liên quan; rà diff Manage. Nâng FileVersion27.5.0.6, build .NET4.8.1/x64. Nếu app đang chạy không tự kill; nếu không chạy thì mở bản vừa build. Không commit/push khi chưa được yêu cầu.
