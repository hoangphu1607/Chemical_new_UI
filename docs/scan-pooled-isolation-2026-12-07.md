# Scan chất thứ hai chờ ở READ_RECIPE_NAME

Đã tái hiện nguyên nhân trên server thật bằng truy vấn chỉ đọc và sửa tại bước mở kết nốiLVL. Bản bàn giao27.5.0.5/builda0f155ec nằm trong `bin/Debug`; không chỉ nằm ở thư mục kiểm thử riêng.

## Lượt lỗi và bằng chứng

Ảnh: ngày07/12/2026, B5, 14h30–15h30, WP01000109, người cânLVL86029. W216000475 đã lưu thành công tại operation5bff866c; scan W216000273 dừng tạiREAD_RECIPE_NAME, operationa16b05e9. Máy cân trong ảnh192.168.62.144 khác workspace; không có log lượt này trên workspace.

ServerLVL trả ProductVersion10.0.1600.22. Dedicated-pool probe chỉ đọc cho thấy:

| Bước | Isolation của session | Kết quả |
|---|---|---|
| Mở mới | 2/Read Committed | Bình thường |
| BeginTransaction Serializable, SELECT1, Commit | 4/Serializable | Trạng thái còn giữ sau commit |
| Đóng rồi mở lại cùng pool | 4/Serializable | Không tự trở về2 trên server này |
| Cùng SQL tìm tên của ứng dụng, Read Committed | 2 | 188ms,1 dòng |
| Cùng SQL sau khi kế thừa Serializable | 4 | Timeout-2 sau13024ms với giới hạn8s của probe và thời gian hủy |
| Khôi phục Read Committed, cùng SQL/đầu vào | 2 | 134ms,1 dòng; cùng mã/định mức/thực cân |

MứcSerializable được ứng dụng dùng để chống lưu trùng. Sau khi commit, mức này còn nằm trong kết nối được trả vào pool của server cũ. Scan tiếp tái sử dụng kết nối và chạy truy vấn có linkedERP dưới mức này, gây chờ. Mở lại ứng dụng tạo pool mới với mức2 nên lại đọc được. Các probe không INSERT/UPDATE/DELETE bản ghi vận hành, không đổi cấu hình server hoặc cấu trúc bảng; transaction mô phỏng chỉSELECT1.

## Bản vá và ranh giới

`Cls/ClsExecuteSQL.cs`, `OpenConnect`:

- Chỉ khi mới mở kết nốiLVL, đặt session vềRead Committed trước truy vấn.
- Giữ nguyên nhánh return khi kết nối đã mở, nên không hạ isolation của transaction ghi đang chạy.
- `_Insert_Can` vẫn mở transactionSerializable sau bước khởi tạo; kiểm tra trùng, INSERT và commit/rollback không đổi.
- Nếu khởi tạo session lỗi, đóng kết nối và báoWC-SQL-READ-SESSION; không tiếp tục đọcERP bằng trạng thái chưa rõ.
- Không đổiSQL công thức, tỷ lệERP, sai số, đơn vị, điều kiện cân, aliasBatchNo/SplitBatchNo, marker0/1/2, thứ tựNo. hoặc thao tác đã lưu. Nhà máy khác giữ bước khởi tạo cũ.

Đây là khôi phục chế độ đọc bình thường sau lưu, không phải bỏ kiểm tra hoặc hạ bảo vệ transaction ghi. Không tăng timeout để che lỗi.

## Kiểm chứng

- `PooledReadIsolationTests`: regression thất bại trên binary cũ ở điều kiện kết nối mới phải về2; sau sửa6 kiểm tra đạt. LocalDB được seed trạng thái4 bằngStateChange để tái hiện pool cũ; kiểm tra activeSerializable transaction vẫn4 và nhà máy khác không đổi.
- Thực thi chính hàm `_Tim_Hoa_Chat_TheoTen` từ binary đã sửa trên server thật, cùng instance, giữa hai SELECT có transaction mô phỏng chỉ đọc để để lại isolation4. Bản build cuối: chất chính753ms, chất phụ184ms; đúng các dòngW216000475/W216000273. Chưa ghi thử lượt cân lên database vận hành.
- SnapshotSELECT đúngB5/14h30–15h30 được đưa vàoLocalDB; form hiện ngoài màn hình, bỏ startupSQL/camera/COM nhưng cóApplication.Run và callback sau giải mã.63 kiểm tra đạt choWP01000109: code/tên, lưu chính1299.0g, đích chất phụ64.9g, giữ cùng thùng đã chuẩn bị, hai bản ghi riêng, không restart, No./focus đúng, cân2KG giữ tải và cân1G truyền số liên tục, đóng overlay; cố tìnhTABLOCKX cấu hình rồi mở khóa cho scan tiếp, khôngINSERT trùng. Mỗi kịch bản mới reset fixture; không reset giữa hai thành phần cùng lượt.
- Snapshot trước đóWP01000260/WP01000177:79 kiểm tra đạt với giả lập isolation4 mỗi lần mở helper connection; giữ đúng tỷ lệBộtB/hardener.
- Regression dự án718 kiểm tra đạt: me-n/LVL key và trùng/đồng thời, me-15/SQLite/bù thiếu, g/kg/định mức nhỏ, ổn định, merge/Extra/rollback, outcome và refresh. No. trên binaryDebug cuối thêm5 kiểm tra đạt.
- Review độc lập không tìm thấy regression mới trong bản vá tập trung này. Lưu ý phạm vi: MERGE/Extra có các nơi mởSqlConnection trực tiếp, không quaOpenConnect; không khẳng định bản vá này xử lý mọi rủi ro pool ở mọi luồng đó. Kiểm tra hồi quy nghiệp vụLocalDB không thay thế phép đoERP thật cho các đường riêng.

Vẫn cần nghiệm thu bằng scanner/cân thật trên máy trong ảnh. Khác với lượt giả lập ban đầu, lần này đã tái hiện và chứng minh nguyên nhân ở server thật. Không mô tả giả lập callback là kiểm thửRawInput/WM_INPUT hoặcCOM vật lý.

## Manage và bảo vệ tính năng cũ

AGENTS.md đã bổ sung yêu cầu thường trực: không tự thay đổi tính năng tốt ngoài phạm vi; nếu buộc đổi phải hỏi người dùng trước; Manage kiểm tra nơi tạo/tiêu thụ dữ liệu và các skill bị tác động trước sửa và trên diff cuối; có mốc quay lại, ca hồi quy scan tiếp và báo giới hạn thật. Quy tắc được lưu trong repo để các lần sửa sau phải đọc lại.

Product diff của nhiệm vụ chỉ khởi tạo kết nốiLVL; scan/save/batch/merge/Extra/formula không viết lại. Các test bổ sung nằm ngoài app. Snapshot nguồn trước sửa tại `../artifacts/scan-name-followup-20261207/before`; exe/pdb/configDebugd1171dcc trước vá tại `before/bin`. Không quay lui database để hạ app.

## Bộ bàn giao

- `bin/Debug/Login_Weigh_Chemical.exe`: version27.5.0.5, builda0f155ec, Amd64/.NET4.8.1.
- `../artifacts/scan-name-followup-20261207/app`: output sạch cùng DLL/config, cùng binaryDebug cuối.
- Gói `Weigh_Chemical_27.5.0.5_a0f155ec.zip` tại thư mụcartifacts trên không chứadata.db/SQLite/MDF/LDF của máy cân. Giữ database/config vận hành cần thiết khi triển khai; không chép riêngexe rồi thiếuDLL.
- Chưa commit/push hoặc tự cập nhật máy cân từ xa. Không tự mở/đóng phiên cân. Nhận diện đúngbuildId khi đối chiếu ảnh/log, vì số version chưa được yêu cầu tăng trong nhiệm vụ này.
