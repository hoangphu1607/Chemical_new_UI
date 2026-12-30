# Hiển thị giờ đã cân trong dải gộp

Thiết kế đã được người dùng xác nhận: cùng hợp chất, A đã cân hiện xanh; B chưa cân hiện đen. Tách dòng theo trạng thái, không cộng thực cân A vào B. Dòng lịch sử chỉ xem; các giờ còn thiếu vẫn gộp để cân/lưu đúng giờ nguồn. Cân dở ngoài phiên đang thực hiện tiếp tục bị chặn, không coi là hoàn tất.

- [x] Ca LocalDB tái hiện trước sửa và chứng minh A xanh/B đen, định mức/thực cân tách riêng; chỉ lưu B, giữ A, tải lại chặn trùng. Giữ snapshot/race/rollback/source-hour bounds.
- [x] PlanTargets giữ toàn kế hoạch để đối chiếu; Targets chỉ còn phần chưa cân. Dòng lịch sử có MergeHistoryTime; Details/Lines/CommittedActuals chỉ dùng giờ đang cân.
- [x] Form có Khung giờ, tải lịch sử đúng giờ, chặn scan/ghi và cả hai nút Cân lại ở lịch sử bằng WC-MERGE-HISTORY. Refresh bỏ qua lịch sử cùng mã/batch.
- [x] Rà me-15/me-n/outlist/fast-save, review độc lập, cập nhật/validate skill combine-time bằng skill-creator. Không đổi schema/version/push/run.

Mốc quay lại: bản sao các file và working-tree.patch trong workspace artifacts/combine-completed-backup-*; nhánh backup trước fast-save chỉ giữ phần đã commit, không thay thế bản sao working tree.

Kết quả:701 kiểm tra đạt; merged service109 (LocalDB với routingLHG), UI20 (gồm màu thực của RowCellStyle và chặn2 nút Cân lại), fast-save UI57, projection17, cùng các kiểm tra chia mẻ/LVL SplitBatchNo59, chia tua/g/kg/Extra và hàng đợi tải. Build Debug27.5.0.5 .NET4.8.1/x64 đạt, bộ mặc định bin/Debug đã cập nhật. LocalDB được trả về trạng thái dừng. Không thử ghi production, chưa nghiệm thu cân thật hoặc SQL linked ERP trong lượt sửa này. Truy vấn tải không thêm lượt đọc ERP/fullreload mới.
