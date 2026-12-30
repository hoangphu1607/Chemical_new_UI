# Outlist 27.5.0.5 — triển khai và quay lui

## Hành vi

Mặc định Hệ thống. Nút Chế độ đổi sang Cân thêm; chế độ này khóa gộp giờ. Scan thùng rồi scan mã hợp chất W/WP, nhập định mức kg, tiếp tục scan/cân từng đơn chất như bình thường. Lượt đã hoàn tất có thể scan lại, nhập định mức mới để tạo lượt khác. Nếu đã scan thùng hoặc đang cân/lưu, cần hoàn tất/hủy trước khi đổi chế độ.

Cân thêm ghi Is_Extra=1; Hệ thống đọc0/NULL/2, gộp ghi2. LVL giữ SplitBatchNo, nhà máy khác BatchNo. Không thay cấu trúc SQL vận hành. Nếu thiếu marker/batch hoặc có unique key không phân biệt lượt/mode, ứng dụng chặn và báo IT thay vì tự DDL.

Công thức dùng nguồn hiện tại: LVL ERP qua OPENQUERY, nơi khác giữ nguồn cũ. Standalone không có công thức GLUES dùng chính CLZL100%. Định mức nhập giữ precision6 số lẻ kg; đơn chất nhỏ0.4g không bị mất trước chuyển đơn vị. Giữ Min–Max, ổn định, scan đúng chất, thẻ/thùng, cân thật từng mẻ. Không thay hợp chất khi compound còn thiếu thành phần.

## Dữ liệu và giới hạn

Định mức gốc/signature/lượt Extra nằm trong SQLite `data.db` trên máy tạo lượt; SQL chỉ chứa thực cân. Giữ và sao lưu file này. Máy khác có thể xem thực cân nhưng không resume lượt dở thiếu target gốc. Không suy target từ actualweight. Batch cấp theo số lớn nhất SQL và kế hoạch máy hiện tại; hai máy đồng thời có thể trùng số dự kiến, nhưng transaction/owner guard từ chối lưu vào lượt của IP/thùng khác. Không tự tạo schema chia sẻ target.

## Manage và kiểm chứng

- me-n: reuse tare expansion với offset batch cho lượt mới, không tự lưu sau scan; mỗi thành phần/mẻ cân thật. LVL SplitBatchNo và LHG BatchNo được fixture kiểm chứng.
- me-15: key EXTRA:1 riêng; tạo key trước đọc partial; resume giữ TargetWeight tua cũ. Bỏ DeleteData toàn cục để bảo toàn partial mode/batch khác.
- combine-time: Cân thêm tắt combo2; dữ liệu marker1 không ảnh hưởng eligibility hay tổng System/MERGE. Phân bổ/lưu atomic của gộp giữ nguyên.
- debug-weigh-chemical: chặn thay compound dở, giữ scan đúng; Extra không insert/delete production scan locks; mode switch xóa danh sách khóa cũ chỉ sau trạng thái an toàn.
- cameraid-login/upgradewc: không đổi source/API/dependency/config hay luồng FaceID/updater. Không phát hành lên share, không tự mở/kill app.

Build Visual Studio MSBuild .NET Framework4.8.1 Debug/AnyCPU targetx64 thành công; FileVersion/ProductVersion exe=27.5.0.5.

Kiểm thử thực sự đã chạy: OutlistMode10, OutlistIntegration41, OutlistUi39, MergedTime86, SplitBatchInsert59, PartialWeighing26, ActiveChemicalScan30, FactoryBatchColumn29, WeighLimitUnit55, DetailWeightDisplay132, FormulaSource37. RollbackCompatibility5. LocalDB/SQLite/thư mục test riêng; không ghi SQL vận hành/cổng cân/camera. Review độc lập đã phát hiện và sửa4 đường sai: standalone target, dispatch scanW/WP, đổi compound dở, scan-lock System trong Extra. Chưa xác minh cân thiết bị thật hoặc toàn bộ phiên vận hành.

Skill outlist đã được cập nhật ở thư mục skills cá nhân, source map nằm trong references/current-implementation.md; me-n/me-15/combine-time có ghi điểm giao Outlist.

## Quay lui

Mốc gốc: branch `backup/pre-outlist-20261204-134008`, SHA `852d0da5ed2d171ec8962f85f967beb5ff1c0ac6`. Bundle gốc đã verify tại `../artifacts/pre-outlist-20261204-134008`.

Bộ app quay lui: `../artifacts/outlist/rollback-27.5.0.4-compatible`; source tại `../artifacts/outlist/rollback-source`. UI/logic System nền27.5.0.4, bổ sung lọc marker1, giữ0/NULL/2 và tránh xóa partial toàn cục. Fixture chứng minh summary/detail không lẫn Extra và System vẫn lưu batch riêng, giữ actualExtra. FileVersion27.5.0.4.

1. Hoàn tất hoặc hủy lượt đang cân, đóng ứng dụng bình thường. Sao lưu thư mục đang chạy và data.db hiện tại.
2. Triển khai bộ27.5.0.4-compatible cùng DLL/native/XML. Giữ `data.db`, cấu hình máy/FaceID và dữ liệu người dùng hiện tại; không chép data.db cũ từ backup đè lên.
3. Kiểm tra phiên bản, tải Hệ thống, chọn một lượt chưa cân và test thao tác tại máy trước khi tiếp tục vận hành. Bộ quay lui chỉ có Hệ thống; không tiếp tục Extra dở trong UI cũ.
4. Giữ nguyên SQL và marker1, SplitBatchNo, dữ liệu đã lưu. Không restore database cũ hoặc xóa record để quay lui. Có thể trở lại27.5.0.5 sau khi sửa, với SQLite hiện tại được giữ nguyên.

Raw binary27.5.0.4 trong backup chưa lọc marker1; sau khi có Cân thêm phải dùng bộ compatible ở trên. Việc push GitHub không tự triển khai factory/updater share.