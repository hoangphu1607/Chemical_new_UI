# Hướng dẫn sử dụng phần mềm Cân Hóa Chất (`Weigh_Chemical`) — Phiên bản `27.5.0.13`

Tài liệu hướng dẫn vận hành đầy đủ cho phiên bản **`27.5.0.13`** (nhánh `27.5.0.13_completed_outlist`).

---

## Mục lục
1. [Tổng quan & Điểm mới ở phiên bản `27.5.0.13`](#1-tổng-quan--điểm-mới-ở-phiên-bản-275013)
2. [Đăng nhập & Giao diện chính](#2-đăng-nhập--giao-diện-chính)
3. [Chế độ Hệ thống (Cân theo kế hoạch)](#3-chế-độ-hệ-thống-cân-theo-kế-hoạch)
4. [Cân gộp nhiều khung giờ (`Combine_time`)](#4-cân-gộp-nhiều-khung-giờ-combine_time)
5. [Chế độ Cân thêm (`Outlist`)](#5-chế-độ-cân-thêm-outlist)
6. [Chia tua > 15 kg, Chia mẻ (`n-1 / n-2`) & Trừ bì](#6-chia-tua--15-kg-chia-mẻ-n-1--n-2--trừ-bì)
7. [Quy tắc tính Min – Max & Làm tròn hiển thị](#7-quy-tắc-tính-min--max--làm-tròn-hiển-thị)
8. [Khóa báo cáo (`QIP_Chemical_ScanLock`) & Nút Hủy Thao Tác](#8-khóa-báo-cáo-qip_chemical_scanlock--nút-hủy-thao-tác)
9. [Bảng mã thông báo chẩn đoán (`WC-*`) & Cách xử lý](#9-bảng-mã-thông-báo-chẩn-đoán-wc--cách-xử-lý)

---

## 1. Tổng quan & Điểm mới ở phiên bản `27.5.0.13`

- **Hoàn thiện Chế độ Cân thêm (`Outlist`):**
  - Giao diện phân biệt trực quan: nút chế độ chuyển nền **vàng nhạt**, bảng tổng chuyển nền **xanh nhạt**.
  - Cho phép **quét mã hợp chất tạo định mức trước** khi quét mã thùng (vẫn bắt buộc quét mã thùng trước khi quét đơn chất để cân).
  - Hộp thoại nhập định mức rõ chữ/màu, hỗ trợ nhập **định mức tổng** cho mọi hợp chất (kể cả `007V+2% B`, tối đa 6 số lẻ kg); hiển thị cột `Định Mức (kg)` làm tròn gọn 3 số lẻ giống Chế độ Hệ thống.
  - **Nhấp chuột phải** trên dòng chưa cân (**màu đen**) → chọn **`Xóa hợp chất Cân thêm chưa cân`** để xóa lượt lỡ quét nhầm.
  - Sửa lỗi quét QR theo **tên đơn chất** trên server LVL (không còn lỗi cột `IsActive`), hỗ trợ chuẩn hóa tên không dấu và khớp linh hoạt với nhãn nhà cung cấp.
- **Tối ưu khóa báo cáo `QIP_Chemical_ScanLock` (Chế độ Hệ thống):**
  - Chỉ ghi khóa khi quét **mã thùng hợp lệ** của đúng xưởng.
  - Nếu người dùng hủy, đổi hợp chất, bấm `Tìm Kiếm` hoặc đóng app khi **chưa lưu đơn chất nào** → tự động xóa đúng các dòng vừa ghi (không ảnh hưởng khóa của hợp chất khác đã cân trước đó).
  - Nếu đã lưu ít nhất 1 đơn chất (đang cân dở) → **giữ nguyên khóa** trong `QIP_Chemical_ScanLock`.
- **Hiển thị lỗi scan rõ ràng:** Mọi lỗi khi quét mã (`WC-SCAN-ERROR`, `WC-SCAN-UNRECOGNIZED`, `WC-SCAN-NOT-FOUND`) đều hiển thị chữ đỏ ngay trên thanh trạng thái đáy, không bị phím `Enter` thừa từ súng scan làm mất thông báo.

---

## 2. Đăng nhập & Giao diện chính

1. Mở **`Login_Weigh_Chemical.exe`** (phần mềm chỉ cho phép chạy 1 cửa sổ cùng lúc).
2. Chọn **Nhà máy (Factory)** và đăng nhập bằng **Mã thẻ / FaceID**.
3. Sau khi vào màn hình cân, giao diện gồm 4 vùng chính:
   - **Thanh điều khiển trên cùng:** `Ngày`, `Xưởng`, `Thời Gian` (ô 1 & ô 2 để gộp giờ), nút **`Tìm Kiếm`**, nút chuyển **`Chế độ: Hệ thống` / `Chế độ: Cân thêm`**, và bộ đếm **`Chất Đã Cân`**.
   - **Bảng tổng hợp (trên trái):** Danh sách hợp chất cần cân, định mức, tổng cân, mã thùng và trạng thái theo màu:
     - **Màu đen:** Chưa cân.
     - **Màu cam:** Đang cân dở (đã lưu một phần đơn chất).
     - **Màu xanh dương:** Đã cân hoàn tất.
   - **Bảng chi tiết theo chuyền (trên phải):** Thông tin chuyền (`Line`), lệnh (`RY`), `Article` và định mức sản xuất.
   - **Bảng chi tiết hợp chất – đơn chất (dưới):** Danh sách từng đơn chất, ĐVT (`g`/`kg`), định mức, tỉ lệ (`%`), tổng cân, chênh lệch, độ ẩm, nhiệt độ và người cân.
   - **Hai khung cân (`CÂN 1` / `CÂN 2`) & thanh thông báo đáy:** Hiển thị `Min`, `Định Mức`, `Max`, số cân trực tiếp và thông báo trạng thái kèm mã `WC-*`.

---

## 3. Chế độ Hệ thống (Cân theo kế hoạch)

### Quy trình cân chuẩn
1. Đảm bảo nút chế độ đang là **`Chế độ: Hệ thống`** (chữ xanh đậm).
2. Chọn **Ngày**, **Xưởng**, **Thời Gian** (ô 2 để **`Không gộp`**) và bấm **`Tìm Kiếm`** nếu cần tải lại.
3. Chọn một hợp chất chưa cân (**màu đen**) hoặc đang cân dở (**màu cam**) trên bảng tổng.
4. **Quét mã thùng** (`PK...`) thuộc đúng xưởng đang chọn.
5. **Quét mã đơn chất (`W...`) hoặc tem QR có tên (`Chemical Name: ...`)** theo đúng thứ tự:
   - Cân **chất chính / chất có tỉ lệ lớn** trước.
   - Cân **chất đông cứng / Bột B** sau cùng (định mức sẽ tự tính lại theo khối lượng thực tế đã cân của chất chính).
6. Đặt hóa chất lên cân (`Cân 1` hoặc `Cân 2`) nằm trong khoảng **Min – Max** (ô cân chuyển **màu xanh lá**) và giữ yên cho đến khi hết thời gian đếm ngược ổn định → hệ thống tự động lưu lên SQL Server và phát âm báo.
7. **Giữ nguyên mã thùng**, tiếp tục quét và cân đơn chất tiếp theo cho đến khi hợp chất hoàn tất (**màu xanh dương**).

### Cân lại (`Cân lại`)
- Chỉ dùng khi đơn chất đã có dữ liệu lưu trên SQL (`Tổng Cân > 0`).
- Chọn đúng đơn chất cần cân lại trên bảng chi tiết đơn chất và bấm nút **`Cân lại`** (nếu đang ở gộp giờ, phải chuyển về **`Không gộp`** và chọn đúng khung giờ lẻ đó trước).

---

## 4. Cân gộp nhiều khung giờ (`Combine_time`)

> Chỉ sử dụng ở **`Chế độ: Hệ thống`** (`Cân thêm` tự động khóa về `Không gộp`).

1. Chọn **Ngày**, **Xưởng**, chọn **khung giờ bắt đầu** ở ô Thời Gian 1 (vd: `8h30-9h30`).
2. Chọn **khung giờ kết thúc** ở ô Thời Gian 2 (vd: `10h30-11h30`) — hệ thống tự gộp **tất cả các khung giờ từ ô 1 đến ô 2**.
3. **Phân biệt màu dòng khi gộp:**
   - **Màu đen:** Tổng định mức của các khung giờ **chưa cân** → chọn dòng này để quét thùng và cân.
   - **Màu xanh dương:** Lịch sử các khung giờ **đã hoàn tất** (chỉ để xem; không quét hoặc bấm `Cân lại` trên dòng xanh này).
   - Nếu cùng 1 hợp chất có giờ đã cân và giờ chưa cân, bảng sẽ hiện **2 dòng riêng** (1 xanh, 1 đen); cân dòng đen sẽ **không ghi đè** các giờ đã hoàn tất.
4. Khi lưu, khối lượng thực cân được tự động **phân bổ về từng khung giờ đang chờ** theo tỷ lệ định mức (`Is_Extra = 2`).
5. Để quay lại cân từng khung giờ lẻ, chọn **`Không gộp`** ở ô Thời Gian 2.

---

## 5. Chế độ Cân thêm (`Outlist`)

Dùng để cân các hợp chất/đơn chất bổ sung ngoài kế hoạch sản xuất (lưu SQL với `Is_Extra = 1`, tách biệt hoàn toàn với Chế độ Hệ thống).

### Bước 1: Chuyển sang Chế độ Cân thêm
- Khi không đang cân dở, không có mã thùng trên màn hình và không còn cân tạm SQLite, bấm nút **`Chế độ: Hệ thống`**.
- Nút chuyển sang **`Chế độ: Cân thêm`** (nền **vàng nhạt**, chữ đỏ đậm) và bảng tổng chuyển nền **xanh nhạt**.

### Bước 2: Quét tạo hợp chất & nhập định mức
1. Có thể **quét ngay mã hợp chất (`W...`)** mà **chưa cần quét mã thùng trước**.
2. Hộp thoại **`Nhập Khối Lượng Định Mức - Cân Thêm`** hiện ra:
   - Nhập **khối lượng định mức tổng (kg)** (> 0, tối đa 6 số lẻ, vd: `1` hoặc `0.0004`).
   - Với hợp chất như `007V+2% B`, nhập **định mức tổng** cả 2 chất (vd: nhập `1` kg → hệ thống tự chia `98.04%` chất chính và `1.96%` Bột B).
   - Bấm **`Xác nhận (Enter)`** để tạo lượt cân (hoặc **`Hủy (Esc)`** để bỏ qua).
3. Kế hoạch định mức được lưu cục bộ trên máy tạo lượt (tắt app mở lại vẫn giữ nguyên).

### Bước 3: Quét mã thùng và cân từng đơn chất
1. **Quét mã thùng** (`PK...`) của đúng xưởng.
2. **Quét mã đơn chất (`W...`)** hoặc **tem QR tên đơn chất (`Chemical Name: ...`)**.
3. Cân và lưu từng đơn chất giống Chế độ Hệ thống.
4. Sau khi cân xong hoàn toàn lượt 1, có thể quét lại cùng mã hợp chất đó để tạo **lượt 2** với định mức mới.

### Bước 4: Xóa hợp chất Cân thêm chưa cân (nếu lỡ quét nhầm)
- Điều kiện xóa: dòng hợp chất phải còn **màu đen** (`Da_Can_Du = 0`, `Tổng Cân = 0`), **không** đang có mã thùng trên màn hình, **không** đang chọn/cân hợp chất đó và **không** còn lượt cân tạm SQLite.
- Nếu đang có mã thùng hoặc đang chọn hợp chất đó: bấm **`Hủy Thao Tác`** trước.
- **Nhấp chuột phải** vào dòng màu đen trên bảng tổng → chọn **`Xóa hợp chất Cân thêm chưa cân`** → bấm **`Yes`** xác nhận. *(Nếu hợp chất bị chia nhiều lượt từ cùng một lần tạo, hệ thống sẽ xóa toàn bộ các lượt cùng lần tạo đó khi tất cả đều chưa cân.)*

---

## 6. Chia tua > 15 kg, Chia mẻ (`n-1 / n-2`) & Trừ bì

- **Chia tua (> 15 kg):** Khi định mức đơn chất lớn hơn `15 kg`, phần mềm hướng dẫn cân từng tua. Các tua chưa hoàn tất được lưu tạm vào SQLite cục bộ theo đúng khóa `(Ngày | Giờ | Xưởng | Hợp chất | Đơn chất | Batch | Chế độ | Dải gộp)`. Sau mỗi tua cần nhấc hàng khỏi cân để cân về `0` ổn định rồi mới đặt tua tiếp theo. Tua cuối hoàn tất sẽ ghi tổng lên SQL Server và tự xóa dữ liệu tạm.
- **Chia mẻ (`n-1 / n-2`):** Các hợp chất có cấu hình trừ bì / chia mẻ sẽ tự tách thành từng dòng lượt (`BatchNo` / `SplitBatchNo`) độc lập trên bảng tổng; mỗi lượt cần cân và lưu riêng.
- **Trừ bì:** Nếu đơn chất có cấu hình trừ bì, nhãn định mức sẽ hiển thị thêm chữ **`Trừ Bì`** và giá trị `Min – Max` tự động cộng phần bì vào tua cuối.

---

## 7. Quy tắc tính Min – Max & Làm tròn hiển thị

- **Tỷ lệ sai số (`%`)** đọc từ bảng SQL **`dbo.Weigh_Chemical_Percentage`** (tự cập nhật sau tối đa 60 giây; mặc định dự phòng: Chất chính `10%`, Chất xử lý `3%`, Chất đông cứng `0.05%`, Bột B `0.02%`).
- **Chất chính & Chất xử lý:** Tính sai số phần trăm tương đối trên khối lượng tịnh (`Min/Max = netTarget × (1 ± per/100) + bì`).
- **Chất đông cứng & Bột B:** Khi đã cân chất chính, tính động theo khối lượng thực tế đã cân và cộng/trừ trực tiếp sai số lên tỷ lệ công thức (`Per_DM ± tol`).
- **Đơn vị & làm tròn:**
  - Hiển thị **gram (`g`)** (định mức ≤ `3 kg`): làm tròn **1 chữ số thập phân** (vd: `47.6 g`).
  - Hiển thị **kilogram (`kg`)** (định mức > `3 kg`): làm tròn **3 chữ số thập phân** (vd: `20.408 kg`).

---

## 8. Khóa báo cáo (`QIP_Chemical_ScanLock`) & Nút Hủy Thao Tác

- **Khóa báo cáo (`QIP_Chemical_ScanLock`)** chỉ áp dụng cho **Chế độ Hệ thống**:
  - Quét **mã thùng hợp lệ** → ghi khóa ngay vào `QIP_Chemical_ScanLock`.
  - Quét **mã thùng sai xưởng** → bị chặn, **không** ghi khóa.
  - Bấm **`Hủy Thao Tác`**, đổi dòng hợp chất khác, bấm **`Tìm Kiếm`** hoặc **đóng app** khi **chưa lưu đơn chất nào** → tự động xóa đúng các dòng vừa ghi ở lượt này (giữ nguyên khóa của hợp chất khác đã cân trước đó).
  - Khi **đã lưu ít nhất 1 đơn chất** (đang cân dở) → khóa được chốt giữ cố định, kể cả khi bấm `Hủy Thao Tác`.
- **Nút `Hủy Thao Tác` (`btn_clear`):**
  - Dừng lượt quét/cân hiện tại, xóa các tua cân tạm SQLite của lượt đang hủy và đưa màn hình về trạng thái sẵn sàng.
  - **Không bao giờ** hoàn tác hoặc xóa các đơn chất đã lưu thành công lên SQL Server.
  - Khi gặp lỗi **`WC-SAVE-UNKNOWN`** (chưa xác định kết quả lưu do mất mạng), nút Hủy sẽ bị chặn để bảo vệ dữ liệu tạm cho đến khi quản lý đối chiếu.

---

## 9. Bảng mã thông báo chẩn đoán (`WC-*`) & Cách xử lý

| Mã thông báo | Ý nghĩa | Hành động cần làm |
|---|---|---|
| **`WC-SCAN-READY`** | Quét hợp lệ, sẵn sàng cân | Đặt hóa chất lên cân trong khoảng Min – Max. |
| **`WC-SCAN-UNRECOGNIZED`** | Mã quét không đúng định dạng mã thùng, mã `W...` hoặc nhãn `Chemical Name:` | Kiểm tra lại tem nhãn; dùng tem chuẩn `W...` hoặc nhãn có `Chemical Name:`. |
| **`WC-SCAN-NOT-FOUND`** | Mã/tên đơn chất không thuộc hợp chất đang chọn | Kiểm tra lại dòng hợp chất đang chọn và tem hóa chất trước khi quét lại. |
| **`WC-SCAN-ERROR`** | Lỗi phát sinh trong lúc xử lý mã quét | Đọc nội dung đỏ ở thanh đáy / hộp thoại; chụp ảnh gửi IT nếu là lỗi SQL/mạng. |
| **`WC-SCAN-BUSY`** / **`WC-SCAN-SLOW`** | Mã quét trước đang xử lý hoặc phản hồi chậm | Chờ xử lý xong, **không** quét liên tục hoặc tắt app đột ngột. |
| **`WC-SAVE-OK`** | Đã lưu thành công lên SQL Server | Quét đơn chất còn lại (nếu chưa đủ) hoặc chuyển sang hợp chất mới. |
| **`WC-SAVE-REFRESH`** | **ĐÃ LƯU lên SQL**, nhưng tải lại màn hình bị lỗi | **Tuyệt đối không cân lại.** Bấm **`Tìm Kiếm`** để xác nhận dữ liệu trên màn hình. |
| **`WC-SAVE-UNKNOWN`** | Mất kết nối đúng lúc đang ghi SQL, chưa rõ kết quả | **Không cân lại và không bấm Hủy Thao Tác.** Chụp màn hình gửi quản lý đối chiếu lịch sử SQL. |
| **`WC-SAVE-REJECTED`** | SQL từ chối ghi (trùng mẻ / điều kiện CSDL) | Kiểm tra lịch sử đã cân, không tự cân lặp. |
| **`WC-MERGE-HISTORY`** | Chọn nhầm dòng lịch sử màu xanh khi gộp giờ | Chọn sang dòng màu đen chưa cân, hoặc chuyển về **`Không gộp`** để cân lại giờ lẻ. |
| **`WC-MERGE-PLAN-CHANGED`** | Định mức kế hoạch trên server vừa thay đổi | Chưa cân: bấm **`Tìm Kiếm`** tải lại. Đã cân dở: báo quản lý đối chiếu. |
| **`WC-OUTLIST-CANCEL-*`** | Chặn xóa hợp chất Cân thêm (đang bận / có mã thùng / đang chọn / còn cân tạm) | Bấm **`Hủy Thao Tác`** trước rồi nhấp chuột phải xóa lại. |
| **`WC-CONFIG-PERCENT`** | Không đọc được bảng sai số `Weigh_Chemical_Percentage` | Kiểm tra kết nối mạng/SQL và báo IT trước khi cân tiếp. |
