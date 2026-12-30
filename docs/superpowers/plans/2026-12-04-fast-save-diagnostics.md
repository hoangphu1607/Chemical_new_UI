# Lưu nhanh, remark và kết quả lưu rõ ràng

Yêu cầu: mọi thông báo ứng dụng có remark tra được từ ảnh; tách trước ghi/không rõ kết quả/đã commit/refresh lỗi; lưu xong chỉ cập nhật đúng compound/batch; tải nhanh và giữ kết quả SQL; ghi yêu cầu kiểm tra trước debug cho những phiên sau.

Thiết kế đã thống nhất theo yêu cầu:
1. DiagnosticMessageBox và WeighDiagnostics gắn code, source, build; SaveAttempt có operationId và phase/outcome, log sự kiện/lỗi/timing vào LocalAppData. Không log connectionstring/mật khẩu hoặc spam dữ liệu serial.
2. Sau commit, đọc snapshot Weigh_Chemical đúng date/time/workshop/compound/batch/mode, không gọi full report/ERP. Project detail bằng recipe đang dùng, giữ dynamic secondary, g/kg và trạng thái từng mẻ. Merged dùng records đã đọc trong transaction.
3. Lỗi đọc sau commit giữ pending receipt, chặn cân lặp và cho nút Tìm kiếm chỉ retry đọc snapshot. Không retry INSERT. Phân biệt lỗi khi write chưa xác định và dữ liệu chưa commit.
4. Load summary LVL materialize GLUES/CLZL trong temp tables theo request, không cache tỷ lệ qua nhiều phiên, giữ duplicate/collation/điều kiện. Đối chiếu snapshot và đo trước/sau.
5. Tests pure outcome/format, hiddenform pending recovery, LocalDB scoped read và consistency với full reload cho System/Extra/me-n/MERGE; live SELECT benchmark riêng, không ghi production.
6. AGENTS.md và skill Manage/debug lưu yêu cầu bắt buộc rà thông báo/outcome/performance trước debug; tài liệu bảng remark và quy trình người dùng. Không tự tăng version/push/run app nếu chưa yêu cầu.

Hoàn tất kiểm chứng:673 kiểm tra nghiệp vụ liên quan; build Debug .NET4.8.1/x64. Rà chéo me-15/me-n/System/Extra/MERGE và review đường lưu/hủy/refresh. Chi tiết số đo và giới hạn nghiệm thu trong docs/diagnostics-save-load.md. Không ghi thử production; chưa thử thiết bị thật. Mốc quay lại backup/pre-fast-save-20261204 trỏ7514b38; thay đổi hiện tại chưa commit.
