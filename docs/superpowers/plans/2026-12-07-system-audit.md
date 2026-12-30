# Rà soát scan, định mức, chia tua/mẻ và lưu

Người dùng yêu cầu tự sửa lỗi có bằng chứng, kiểm tra lại, build và mở app. Giữ mọi thay đổi chưa commit, nguồn tỷ lệ/SQL schema và phiên bản hiện tại; không ghi thử production. Bản sao working tree lưu ở workspace artifacts/system-audit-backup-*.

- [x] Regression đã tái hiện trước sửa; countdown/config chạy trong Application.Run.
- [x] Sửa đọc cấu hình và hai helper SQL đọc nóng, cache đúngDB, lỗi có remark; countdown đúng thời lượng, ổn định1g, giữ pre-gate1s.
- [x] 718 kiểm tra hồi quy đạt, bao phủ các giao điểm me-15/me-n/Extra/MERGE/fast-save.
- [x] 96 kiểm tra toàn luồng form đạt, cộng ca SQL chậm/concurrent metadata; đo SELECT production và INSERT LocalDB. Review độc lập không còn lỗi critical/important trong diff mới.
- [x] Build sản phẩm đạt, không có test adapter; đã mở tới Login. Báo cáo docs/system-audit-2026-12-07.md ghi rõ chưa nghiệm thu thiết bị và ghi production.
- [ ] Xác nhận với người dùng cửa sổ Login được họ chủ động đóng hay tự đóng (tiến trình trả exitcode0, không có log crash); không kết luận run ổn định trước khi rõ trường hợp này.
