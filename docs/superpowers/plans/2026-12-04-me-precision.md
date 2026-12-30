# Sửa me-15 / me-n precision và hướng dẫn người dùng

Phạm vi đã duyệt: sửa hai lỗi phần dư và guard khôi phục tua, test/build, hướng dẫn các tình huống. Không thay SQL schema, tự push/tăng version hoặc ghi DB vận hành.

Thiết kế:
- me-15 giữ savedTotal/remaining/cumulative actual chính xác. Tua nhỏ dùng gram1 số lẻ cho Min/ĐM/Max; kg giữ3 số lẻ. Số tua và điều kiện cuối dùng cùng target, không tự báo hoàn tất khi còn phần dương.
- me-n giữ cách tính mẻ đầy hiện tại, tính count theo định mức mẻ đầy đã làm tròn, mẻ cuối nhận phần còn lại chính xác. Bảo toàn tổng2.0004 thành1+1+0.0004, không sinh mẻ âm do sốmẻ tính trước làm tròn.
- ConfigureSplitWeighStandard kiểm tra partial trước điều kiện>15: QtyDM và thùng phải khớp, đơn vị metadata hợp lệ; giữ standard cũ và toàn bộ dữ liệu khi mismatch.

Kiểm chứng:
- Thêm regression trước sửa: positive tiny-tail me15, bảo toàn tổng nhiều tình huống me-n, plan changed30->40 và30->10, đổi thùng, resume nguyêncontext giữ partial khác.
- Chạy Partial/OutlistUi/OutlistIntegration; regression SplitInsert/FactoryBatch/MergedTime/WeighLimits/DetailDisplay để rà Manage.
- Build x64 .NET4.8.1 output riêng; reviewdiff cuối.
- Tạo tài liệu tiếng Việt hướng dẫn System/Extra/me15/me-n, MinMax/ổnđịnh, cảnh báo và bảng test nghiệmthu từng trường hợp. Đánh dấu các ca chưa cân thật.
Kết quả đã thực hiện:
- Đã thấy test đỏ cho tua cuối0.4g và mẻ cuối bị bỏ trước sửa; sau sửa toàn bộ testđạt.
- Partial38, OutlistUi39, FactoryBatch29, WeighLimit55, DetailDisplay132, ActiveScan30, OutlistIntegration54, Merge86, SplitInsert59, Formula37, Mode10: tổng569.
- Review độc lập source/aritmetic không còn blocker trong phạm vi sửa. Chưa test cân thật.
- Build VS MSBuild .NET4.8.1 x64 thành công; bộ chạy local bin/Debug/Login_Weigh_Chemical.exe, File/ProductVersion giữ27.5.0.5. SHA256=492E1AD4A332F9148768D0B6B9A853423BD5CB76AF4679E8C3E8DD55DED02AA4
- Backup branch: backup/pre-me-precision-20261204-144649 tại commit902b002. Không tự tăng version/commit/push/run app trong yêu cầu hiện tại.
- Hướng dẫn12 ca nghiệmthu tại docs/huong-dan-can-chia-tua-chia-me.md; còn đánh dấu Chưa test tại máy.