# Weigh Chemical: luồng phần mềm và bản đồ class

Tài liệu này là bản đồ đọc nhanh cho người bảo trì và các model tiếp nhận task. Nó mô tả trách nhiệm hiện tại theo source trong `Weigh_Chemical_LVL.csproj`; đây không phải đặc tả thay thế code, skill, `AGENTS.md` hay schema SQL. Khi sửa, vẫn phải kiểm tra branch, `git status`, file hướng dẫn và caller/callee hiện tại.

## 1. Sơ đồ tổng thể

```mermaid
flowchart TD
    A[Program.Main] --> B[Frm_UserID: đăng nhập]
    B --> C[Weigh_Chemical: màn hình cân]
    C --> D[LoadReportAsync]
    D --> E[ClsExecuteSQL: summary, project lines, recipe]
    E --> F[gridControl1: hợp chất]
    E --> G[gridControl2: chuyền/lệnh]
    E --> H[gridControl3: đơn chất]
    I[QrScannerHelper / scanner] --> J[ProcessTrackedScanAsync]
    J --> K[ProcessQRCodeAsync]
    K --> L{Mã thùng / hợp chất / đơn chất}
    L --> M[SQL validation + load recipe]
    M --> H
    N[2 cân COM] --> O[SerialPort_DataReceived / Recvd]
    O --> P[kiểm tra Min-Max và ổn định]
    P --> Q[SaveWeighingAsync]
    Q --> R[ClsExecuteSQL._Insert_Can]
    R --> S{Kết quả commit}
    S -->|đã commit| T[SavedWeighingRefresh + cập nhật UI]
    S -->|lỗi/chưa rõ| U[giữ trạng thái và báo mã WC-*]
    V[SQLite data.db] --- Q
    V --- W[ExtraWeighing / partial batches]
    X[MergedTimeWeighing] --- D
    X --- J
    X --- Q
```

## 2. Luồng chạy chính

### 2.1 Khởi động và tải màn hình

1. `Program.Main` khởi tạo SQLite native, chặn chạy hai instance, mở `Frm_UserID` và sau đăng nhập mở `Frm.Weigh_Chemical`.
2. Factory đăng nhập được đưa vào cấu hình kết nối và `Info.CurrentFactory`; `Factory` trên report thường là xưởng làm việc trong combobox, hai khái niệm này không được tráo.
3. `Weigh_Chemical_Load` khởi tạo cổng cân, máy đo môi trường, timer và danh sách xưởng/giờ.
4. `TimKiemAsync` đi qua `LatestLoadQueue` tới `LoadReportAsync`. Một request cũ không được phép ghi đè kết quả tải mới hơn.
5. `ClsExecuteSQL._Tong_Hoa_Chat` tạo dữ liệu grid hợp chất. `_DS2` tải chi tiết chuyền/lệnh; `_DS3` tải công thức đơn chất. Chế độ gộp và Cân thêm có loader riêng thay các phần tương ứng.

### 2.2 Quét và bắt đầu một đơn chất

1. Scanner nhận barcode qua `QrScannerHelper`/Raw Input, rồi gọi `Weigh_Chemical_ProcessQRCode`.
2. Hàm này khóa scan đồng thời, chặn nếu report chưa tải xong hoặc scan trước chưa kết thúc, rồi chạy `ProcessTrackedScanAsync` trong `Frm/Weigh_Chemical.ScanFlow.cs`.
3. `ProcessQRCodeAsync` phân loại barcode:
   - **Mã thùng:** xác thực bằng `_Check_Qrcode_Box`, lưu mã thùng vào trạng thái UI. Chế độ Hệ thống còn quản lý scan lock; Cân thêm không dùng đường lock đó.
   - **Mã hợp chất/chất ngoài danh sách:** định tuyến tới dòng hợp chất đã chọn hoặc tạo kế hoạch Cân thêm sau khi xác minh điều kiện mode.
   - **Mã đơn chất hoặc tên đơn chất:** tra công thức qua `_TimTenHoaChatTheoTen` hoặc `_TimTenHoaChatTheoMa`, sau đó xác thực đúng hợp chất, batch, công thức và điều kiện chưa cân.
4. Trước khi bật cân, code đọc định mức, phần trăm, giới hạn, đơn vị, trừ bì, thông tin Bot B/hardener và trạng thái chia mẻ nếu có. `RequireCurrentRecipeRow` bảo vệ trường hợp công thức trên server đã đổi sau lúc tải màn hình.
5. `gridControl3` là chi tiết kế hoạch đơn chất. Dòng đang cân, khối lượng/đơn vị và giới hạn được phản ánh ở UI cân.

### 2.3 Đọc cân, ổn định và lưu

1. `Cls_Connect_Weigh` quản lý hai SerialPort, chuẩn hóa chuỗi cân thành số. `SerialPort_DataReceived` trong form đưa dữ liệu lên UI thread và chọn cân đang hoạt động.
2. Hàm giới hạn trong `Weigh_Chemical.cs` tính target/min/max, đổi gram/kg và xử lý tải lại phần cân dở. `UpdateScaleUI` và các helper liên quan chỉ điều khiển hiển thị/trạng thái cân.
3. Khi trọng lượng nằm trong giới hạn, `_Cho_On_Dinh`/`ValidateStableReading` xác nhận cân đứng yên; sau đó `_Save` khởi chạy `SaveWeighingAsync`.
4. `SaveWeighingAsync` kiểm tra lại recipe, trùng lặp, batch/mode, trạng thái hủy và định mức. Partial của tua chưa hoàn tất được lưu SQLite; lượt hoàn tất gọi `ClsExecuteSQL._Insert_Can` để ghi SQL.
5. Khi SQL xác nhận commit, `Frm/Weigh_Chemical.SaveFlow.cs` giữ receipt, tải lại actual cho đúng hợp chất/batch/mode rồi cập nhật summary/detail. Nếu refresh lỗi sau commit thì báo **đã lưu, lỗi cập nhật màn hình**; không được INSERT lại chỉ để refresh.
6. `WeighDiagnostics` và `_Thong_Bao_Can` gắn code/operation/remark vào thông báo và log để ảnh chụp có thể truy nguyên. Không ghi raw barcode, password hay chuỗi kết nối vào log.

## 3. Các nhánh nghiệp vụ cần giữ tách biệt

### Hệ thống (inlist)

- Dữ liệu kế hoạch đến từ report/recipe sản xuất.
- Lọc actual và insert theo `Is_Extra` để không lẫn với Cân thêm.
- Cân thường đi theo công thức; có thể áp dụng chia tua, chia mẻ và gộp giờ.

### Cân thêm (outlist)

- Chế độ này không gộp giờ. `Frm/Weigh_Chemical.Outlist.cs` quản lý đổi mode, prompt định mức, điều kiện chọn hợp chất và thao tác hủy.
- `ExtraWeighing` lưu kế hoạch/định mức/signature trong SQLite `data.db` trên máy tạo lượt; SQL Server lưu actual cân được đánh dấu `Is_Extra=1`.
- Recipe được lấy từ `GLUES`/`CLZL`; chất độc lập không có recipe dùng chính mã đó làm dòng 100%. Nếu source không đủ hoặc recipe đổi, lượt thiếu target/signature không được tự suy đoán để cân tiếp.
- Cân xong một lượt rồi scan lại cùng hợp chất có thể tạo lượt mới với định mức mới.
- **Phân biệt code hiện có với kế hoạch:** source đang đọc plan Cân thêm từ SQLite `ExtraWeighPlan`. Tài liệu thiết kế `QIP_Chemical_outlist` ở `docs/superpowers/specs/2026-12-09-outlist-sql-requests-design.md` và plan tương ứng là đề xuất/plan; tìm trong source hiện tại chưa thấy loader `QIP_Chemical_outlist`. Không hướng dẫn model tiếp theo coi bảng đó đã chạy chỉ vì bảng đã được tạo ở SQL.

### Gộp giờ (combine-time)

- `MergedTimeWeighing` nhận dải giờ đã chọn, dựng dữ liệu tổng hợp, phân biệt lịch sử đã cân với khung còn chờ và kiểm tra plan/recipe trước khi lưu.
- Phần actual lịch sử giữ đúng khung giờ gốc. Khi save, tổng cân của khung chờ được phân bổ theo target; các khung đã hoàn tất không bị ghi đè.
- Cân thêm khóa gộp giờ. Logic gộp phải được truy vết ở cả loader summary, loader detail, scan, save và refresh; chỉ sửa combobox là chưa đủ.

### Chia mẻ / tua

- `ExpandTareBatchesInSummaryAsync` mở rộng dòng kế hoạch thành các batch theo bảng trừ bì; các batch là lượt riêng, không chỉ là dòng giao diện.
- `SplitBatchNo` là cột batch của LVL; factory khác có thể dùng `BatchNo` theo cấu hình trong `GetBatchColumnName`.
- `TempSaveScale`/`DataLocal` giữ các lần cân tạm theo `BatchKey`. Partial phải được phân biệt theo ngày, giờ, xưởng, hợp chất, đơn chất, batch, mode và phạm vi gộp nếu có.
- Khi sửa `BatchNo`/`SplitBatchNo`, kiểm tra đồng thời tải summary, detail, truy vấn trùng, save, refresh và me-15/me-n. Không đổi schema production để làm cho build qua.

## 4. Bản đồ class/file

### Điểm vào và form chính

| File/class | Trách nhiệm |
|---|---|
| `Program.cs` — `Program`, `AppInstanceHelper` | Khởi động, single-instance, login rồi mở form cân. |
| `Frm/Weigh_Chemical.cs` — `Weigh_Chemical` (partial) | Form trung tâm: state của ca cân, tải report, chọn hợp chất, serial cân, giới hạn/ổn định, điều phối scan/save, grid và giao diện. File lớn; dùng partial bên dưới để đi thẳng vào nhánh. |
| `Frm/Weigh_Chemical.Designer.cs` | Control, layout và event wiring do WinForms Designer tạo. Hạn chế sửa trực tiếp nếu thay đổi có thể đặt trong partial/code-behind. |
| `Frm/Weigh_Chemical.ScanFlow.cs` | Attempt/phase của scan, chống scan đồng thời, gắn mã scan lỗi và ghi diagnostic. |
| `Frm/Weigh_Chemical.SaveFlow.cs` | Refresh sau commit, kiểm tra snapshot recipe/dòng gộp, bảo vệ lịch sử gộp và hoàn tất UI sau lưu. |
| `Frm/Weigh_Chemical.Outlist.cs` | Toggle Hệ thống/Cân thêm, nhận diện hợp chất ngoài danh sách, nhập định mức, chặn đổi mode khi bận và thao tác hủy plan chưa cân. |

### SQL, refresh và feature engines

| File/class | Trách nhiệm |
|---|---|
| `Cls/ClsExecuteSQL.cs` — `ClsExecuteSQL` | Data access SQL chính: report/summary, detail recipe, scan validation, box check, insert actual, cấu hình người dùng/máy và batch/factory routing. Đây là file query/write trung tâm; kiểm tra caller trước khi đổi SQL. |
| `Cls/ClsExecuteSQL.Saved.cs` | Truy vấn actual đã commit theo ngày/giờ/xưởng/hợp chất/batch/mode để refresh có phạm vi, tránh full reload sau mỗi đơn chất. |
| `Cls/ClsExecuteSQL.Outlist.cs` | Query detail/scan cho Cân thêm, lấy công thức, đối chiếu alias, dựng target từng component; thuộc partial của `ClsExecuteSQL`. |
| `Cls/SavedWeighingRefresh.cs` — `SavedWeighingRefresh` | Chiếu actual đã lưu trở lại detail/summary, đổi G/KG và đánh dấu hoàn tất đúng dòng/batch. |
| `Cls/LatestLoadQueue.cs` — `LatestLoadQueue` | Đánh version request tải; kết quả của request cũ bị bỏ qua nếu đã có request mới. |
| `Cls/MergedTimeWeighing.cs` — `MergedTimeWeighing` | Chọn range giờ, load snapshots/history, validate plan/recipe, tạo detail/line và save phân bổ gộp giờ. |
| `Cls/ExtraWeighing.cs` — `ExtraWeighing` | Load/tạo/validate/hủy plan Cân thêm và nối plan SQLite với actual SQL theo lượt/batch. |
| `Cls/WeighDiagnostics.cs` — `WeighDiagnostics`, `DiagnosticMessageBox` | Chuẩn hóa thông báo có mã, operation/phase, log có redact và diagnostic dialog dùng trong form. |

### Thiết bị, dữ liệu cục bộ và cấu hình

| File/class | Trách nhiệm |
|---|---|
| `Cls/QrScannerHelper.cs` | Nhận scanner kiểu keyboard wedge/Raw Input, gom barcode và phát event scan. |
| `Frm/BaseRaw.cs` | Raw Input native declarations/helper nền cho form nhận phím barcode. |
| `Cls/Cls_Connect_Weigh.cs` | Kết nối/đọc hai cân qua SerialPort và chuyển chuỗi số cân. |
| `Cls/DeviceService.cs` | Nhận sự kiện thiết bị đo nhiệt độ/độ ẩm qua RSNetDevice và lọc node. |
| `Database/DataLocal.cs` — `DataLocal`, `ExtraWeighPlan` | SQLite: partial weighing và kế hoạch Cân thêm/signature cục bộ. Không phải nơi lưu actual production cuối cùng. |
| `DataModels/Model1.cs` — `TempSaveScale` | Model một lần cân tạm, khóa theo `BatchKey`. |
| `Cls/Info.cs` — `Info`, `InfoScanner` | State dùng chung: factory hiện hành, user, ngày/giờ import, scanner lock và thông tin hợp chất đang thao tác. |
| `Cls/Cls_String_Connect.cs`, `Cls/ConnectDB.cs` | Chọn/cấp kết nối theo factory và database EIP/ERP; không đưa connection string vào tài liệu/log công khai. |
| `Cls/Language.cs` | Chọn ngôn ngữ/nhãn hiển thị. |

### Form phụ và tiện ích

| File/class | Trách nhiệm |
|---|---|
| `Frm/Frm_UserID.cs` | Đăng nhập/chọn factory, user và luồng nhận diện được tích hợp. |
| `Frm/Frm_Setting_Weigh.cs` | Form quản lý/cấu hình mapping máy cân, IP, mã thiết bị và user. |
| `Frm/Frm_Time.cs` | Chỉnh thời gian đếm ổn định theo IP/máy. |
| `Frm/Chemical_Not_Weigh.cs` | Tra cứu hợp chất và danh sách hợp chất không cân. |
| `Frm/frm_Dialogchoice.cs` | Dialog chọn giá trị/lựa chọn liên quan định mức theo input truyền vào. |
| `Frm/Upload_File.cs` | Danh sách/chọn file updater và thao tác upload file hệ thống. |
| `Cls/Cls_Audio.cs` | Phát âm thanh trạng thái cân/lưu. |
| `Cls/CLs_Size.cs`, `Cls/Cls_Screen.cs`, `Cls/Cls_Check_Font.cs` | Kích thước, màn hình và font UI. |
| `Cls/Cls_Translate.cs` | Tiện ích chuyển đổi/chuẩn hóa chuỗi theo chức năng của class. |

## 5. Lần theo dữ liệu theo grid

| Màn hình | Ý nghĩa dữ liệu | Nơi tìm code trước |
|---|---|---|
| `gridControl1` | Summary hợp chất, định mức/tổng cân, batch và trạng thái; có thể thêm dòng lịch sử khi gộp. | `LoadReportAsync`, `ClsExecuteSQL._Tong_Hoa_Chat`, `MergedTimeWeighing.LoadAsync`, `ExtraWeighing.LoadAsync`, `_Grid1`. |
| `gridControl2` | Chuyến, line, lệnh/RY, article và định mức production. | `_DS2`, `ClsExecuteSQL._ChiTiet`, `_Grid2`. |
| `gridControl3` | Recipe/detail từng đơn chất: mã, định mức, tỷ lệ, cân, lệch, nhiệt độ/độ ẩm và người cân. | `_DS3`, `_Hop_Chat_Don_Chat`, `_Grid3`, `ReadExtraDetailAsync`, `MergedTimeWeighing.DetailsAsync`. |
| Hai panel cân | Min/target/max, số live từ cân, chọn cân 1/2, trạng thái ổn định/đang lưu. | `SerialPort_DataReceived`, `Recvd`, `UpdateScaleUI`, `GetCurrentWeighLimits`, `_Cho_On_Dinh`, `SaveWeighingAsync`. |

## 6. Dữ liệu và trạng thái

- **SQL Server `Weigh_Chemical`:** actual các lần cân. Các khóa nghiệp vụ quan trọng gồm ngày, giờ report, `Factory`, `ChemicalID`, `ChemicalID_S`, batch column theo factory và marker mode `Is_Extra` khi schema hỗ trợ.
- **SQL Server recipe/source:** `GLUES` cung cấp tỷ lệ component; `CLZL` cung cấp tên/mã. Với LVL, một số nguồn công thức được route qua linked ERP `LIY_ERP`; nhà máy khác giữ route của họ. Chỉ dùng actual từ SQL để xác nhận lần cân đã commit.
- **SQLite `data.db`:** plan/target/signature của Extra trên máy tạo lượt và partial cân chưa hoàn tất. Thiếu plan gốc ở máy khác thì không được tự suy target.
- **Trạng thái UI:** mã thùng/hợp chất/đơn chất đang hoạt động, scan/save task, cân đang ổn định, `_can_xong`, batch và request load. Đây là state điều phối; không thay thế bằng cách sửa grid rồi bỏ qua kiểm tra ở save.
- **Đơn vị:** tính toán nội bộ cần đổi G/KG rõ ràng; format trên grid không phải giá trị để ghi SQL. `Per_DM` là tỷ lệ công thức; `Percentage` trong actual là cấu hình/độ lệch theo luồng hiện tại, không dùng thay tỷ lệ GLUES.

## 7. Bắt đầu đọc ở đâu theo triệu chứng

| Triệu chứng | Đọc theo thứ tự |
|---|---|
| Scan không nhận mã thùng/mã đơn chất | `QrScannerHelper` → `ProcessTrackedScanAsync`/`ProcessQRCodeAsync` → `_Tim...TheoTen/Ma` → SQL validation → scan phases/remark. |
| Đơn chất thứ hai bị kẹt sau khi lưu đơn chất thứ nhất | `ScanFlow` + `SaveFlow` → `SaveWeighingAsync` → `_Insert_Can` → `ReadSavedActualsAsync`/`SavedWeighingRefresh`; phân biệt scan task, transaction commit và refresh. |
| Sai định mức, tỷ lệ, Min/Max hoặc Bot B | `_DS3`/`_Hop_Chat_Don_Chat` → recipe source `GLUES/CLZL` → `GetCurrentWeighLimits`/secondary helpers → kiểm tra đơn vị và display format. |
| Chia tua >15kg | `ConfigureSplitWeighStandard`/`GetSplitTargetWeight` → `BuildSplitBatchKey` → `DataLocal` → save/insert batch → refresh. |
| Chia n-1/n-2 | `ExpandTareBatchesInSummaryAsync` → `GetBatchColumnName` → summary/detail → `_Check_Weigh_ChemicalID` → `_Insert_Can` → `SavedWeighingRefresh`. |
| Gộp giờ | `RebuildSecondTimes`/`SecondReportTime` → `MergedTimeWeighing.SelectRange/LoadAsync` → summary/detail/history → `ValidatePlanAsync` → `SaveAsync` → post-commit refresh. |
| Cân thêm/outlist | `Frm/Weigh_Chemical.Outlist.cs` → `ExtraWeighing` → `ClsExecuteSQL.Outlist.cs` → `Is_Extra`/batch routing → save/refresh. |
| Hệ thống chậm hoặc timeout | Đầu tiên `docs/diagnostics-save-load.md`; sau đó xác định phase/operation, query cụ thể, route factory/linked server, số dòng và timing. Không kết luận do mạng chỉ từ hộp timeout. |
| Màu/format/No./grid sai | Loader và data source trước, sau đó `Dinh_Dang_Grid`, `_Grid1/_Grid2/_Grid3`, `RowCellStyle`, custom sort/display. Không sort hoặc tính lại actual chỉ bằng sửa text hiển thị. |

## 8. Quy tắc bảo trì cho model tiếp nhận

1. Đọc `AGENTS.md`, `git status`, `docs/diagnostics-save-load.md` và skill nghiệp vụ liên quan trước khi sửa. Phân biệt thay đổi có sẵn với diff của task mới.
2. Lần theo **producer và consumer** của dữ liệu; với save phải kiểm tra scan → validation/Min-Max/stability → SQLite partial nếu có → SQL commit → read-back/refresh → UI.
3. Giữ hành vi cũ đã được xác nhận. Nếu bắt buộc đổi nghiệp vụ cũ ngoài yêu cầu, dừng riêng phần phụ thuộc và hỏi người dùng; không gom refactor lớn vào task nhỏ.
4. Manage rà các giao điểm theo nguồn dữ liệu, mode, batch, đơn vị, transaction và trạng thái UI. Tối thiểu cân nhắc `debug-weigh-chemical`, `combine-time`, `me-15`, `me-n`, `outlist`, `manage-git` và `run-weigh-chemical` tùy diff.
5. Build chỉ xác nhận biên dịch; fixture/giả lập chỉ xác nhận các điều kiện đã giả lập. Chỉ nói đã hết lỗi thiết bị/production khi đã tái hiện và xác minh trên môi trường tương ứng.
6. Không reset/checkout đè diff, không chạy DDL/DML production, không tự tăng version, commit/push, restart hay kill app nếu task hiện tại chưa yêu cầu.

## 9. Danh sách test trong repo

`Tests/` chứa fixture cho scan, save/refresh, async load, pooling, report, recipe source, display unit, partial weighing, split batch, merged-time và outlist. Project production hiện có `Compile Include` tường minh; kiểm tra project/test runner trước khi giả định mọi file trong `Tests/` tự chạy cùng app. Luôn chọn test theo thay đổi và giữ LocalDB/SQLite test cô lập khỏi SQL/cân vận hành.

## 10. Tài liệu liên quan

- [Chẩn đoán scan/save/load](../diagnostics-save-load.md)
- [Luồng và thao tác chia tua/chia mẻ](../huong-dan-can-chia-tua-chia-me.md)
- [Outlist/Cân thêm](../outlist-27.5.0.5.md)
- [Audit hệ thống](../system-audit-2026-12-07.md)
- [Lỗi scan đơn chất thứ hai](../second-component-scan-2026-12-07.md)
- [Gộp giờ: kế hoạch và trạng thái hoàn tất](../superpowers/plans/2026-12-11-merge-completion-status.md)
