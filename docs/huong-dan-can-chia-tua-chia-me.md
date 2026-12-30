# Hướng dẫn cân và xử lý từng tình huống

Dùng cho bộ ứng dụng đã sửa lỗi phần dư và khôi phục tua tạm do quản lý cấp. Các ví dụ dưới minh họa cách sử dụng; dùng định mức/công thức thực tế trên màn hình, không tự thay tỷ lệ hoặc cấu hình để làm giống ví dụ.

## 1. Chuẩn bị trước khi cân

1. Đăng nhập đúng người cân. Kiểm tra cân kết nối, không báo lỗi và đã về0.
2. Chọn đúng ngày, xưởng, khung giờ rồi tải dữ liệu.
3. Chọn chế độ trước khi scan thùng:
   - **Hệ thống:** cân chất trong kế hoạch; có thể dùng gộp giờ theo quyền/quy trình hiện tại.
   - **Cân thêm:** cân ngoài danh sách; không gộp giờ. Scan mã hợp chất/hóa chất, nhập định mức bằngkg khi chương trình yêu cầu.
4. Scan đúng mã thùng. Chọn đúng hợp chất/dòng mẻ, rồi scan đơn chất theo thứ tự chương trình yêu cầu.
5. Đọc Min–Định Mức–Max và đơn vị. Số gram hiển thị1 số lẻ, kg3 số lẻ. Tua nhỏ có thể hiển thịgram riêng dù tổng chất lớn hơn3kg.

## 2. Cân thông thường

- Dưới Min hoặc vượt Max: nền đỏ, điều chỉnh lượng cân; chưa được tính hoàn tất.
- Trong Min–Max: nền xanh. Giữ cân ổn định và chờ bộ đếm/lưu tự động.
- Chỉ chuyển bước khi có thông báo lưu thành công. Nền xanh hoặc thông báo “Đã lưu mẻ ... Tổng tạm...” chưa đồng nghĩa toàn bộ đơn chất đã lưu xong.
- Scan sai đơn chất đang cân: dừng scan, kiểm tra mã trên màn hình và cân tiếp đúng chất. Scan lại đúng chất đang cân không tạo lượt mới.

## 3. Tình huống A — chia tua cho đơn chất trên15kg (me-15)

1. Khi scan đơn chất có định mức>15kg, chọn sốkg mỗi tua trong hộp thoại. Chất110g không mở hộp thoại này.
2. Cân tua đầu trong Min–Max và chờ chương trình nhận tua.
3. Đọc thông báo “Tổng tạm/Còn mẻ”. Tua trung gian mới được lưu tạm; tiếp tục giữ đúng thùng và đúng chất.
4. Lấy tải xuống để cân về0 ổn định, rồi cân tua tiếp. Không để nguyên tải và chờ chương trình tính thêm một lần nữa.
5. Tua cuối bù theo thực cân đã nhận. Ví dụ tổng30kg, chọn15kg/tua; tua đầu thực cân14.5kg hợp lệ thì tua sau có đích15.5kg. Đọc Min–Max mới trên màn hình; mỗi tua đều có sai số cho phép theo cấu hình.
6. Khi có thông báo cân thành công toàn bộ đơn chất mới chuyển sang đơn chất tiếp theo.

**Tua cuối rất nhỏ:** ví dụ đơn chất30.0004kg, hai tua đầu đã nhận15+15kg thì còn0.4g. Ô Min–Định Mức–Max chuyển sanggram cho tua nhỏ; dùng cân có độ chia phù hợp và được phép trong quy trình tại máy. Cân tiếp0.4g theo Min–Max; không bỏ qua phần này hoặc tự coi đã xong. Nếu máy chỉ có cânkg không đo được phần đó, dừng và báo quản lý bố trí cân phù hợp.

## 4. Tình huống B — có các dòng n-1, n-2, n-3 trên grid (me-n)

1. Mỗi dòng là một mẻ riêng. Chọn đúng dòng n-1, scan và cân đủ các đơn chất của mẻ đó.
2. Đợi lưu thành công, sau đó chọn dòng n-2 và cân tương tự; tiếp tục đến mẻ cuối.
3. Scan không tự lưu một mẻ đầy. Mỗi mẻ vẫn phải cân thật.
4. Mẻ cuối nhỏ vẫn phải cân. Ví dụ minh họa cấu hình1kg/mẻ và thành phần100%: tổng2.0004kg thành1kg+1kg+0.4g. Với công thức thực tế khác, lượng từng dòng sẽ khác; làm theo định mức hiển thị.
5. Cân xong n-1 không có nghĩa n-2 đã hoàn tất. Kiểm tra đúng dòng và thông báo trước khi chuyển mẻ.
6. Một dòng n có đơn chất>15kg vẫn có thể chia thêm tua như tình huốngA; hoàn tất các tua của đúng dòng đó trước khi chuyển dòng khác.

## 5. Tình huống C — tiếp tục sau gián đoạn

- Dùng đúng máy đã tạo lượt, đúng ngày/xưởng/giờ, đúng chất/dòng mẻ và scan đúng thùng ban đầu.
- Nếu còn tua tạm và thông tin khớp, chương trình giữ sốkg/tua đã chọn và cộng tiếp thực cân cũ; không nhập một kế hoạch khác để thay thế.
- Nếu báo **định mức đã thay đổi/thiếu định mức gốc**: dừng, giữ hiện trạng và báo quản lý kiểm tra. Dữ liệu tạm được giữ; không tự xóa hoặc sửa định mức để bỏ cảnh báo.
- Nếu báo **mã thùng khác với tua đã cân**: kiểm tra thùng thực tế và scan đúng thùng ban đầu. Không chuyển lượng đã cân sang thùng khác chỉ để vượt cảnh báo.
- Nếu báo **đơn vị/thông tin tua tạm không hợp lệ**: dừng và báo quản lý.
- Nếu báo **lượt Cân thêm dở trên máy khác/thiếu định mức gốc**: trở lại máy đã tạo lượt. Không sao chép file dữ liệu giữa các máy hoặc tạo lượt mới để né cảnh báo.

## 6. Tình huống D — Cân thêm và cân lại cùng chất

1. Chọn Cân thêm trước khi scan thùng. Combo gộp giờ không dùng trong chế độ này.
2. Scan thùng, scan mã hợp chất/hóa chất W/WP, nhập định mứckg>0. Ví dụ0.4g tương ứng0.0004kg ở hộp nhập định mức.
3. Scan và cân thật từng đơn chất theo màn hình. Chất còn thiếu thành phần phải hoàn tất trước khi đổi hợp chất khác.
4. Khi toàn bộ lượt đã hoàn tất, scan thùng cho lượt tiếp theo, scan lại mã hợp chất và nhập định mức mới. Chương trình tạo lượt khác; không ghi đè lượt đã xong.
5. Nếu muốn trở lại Hệ thống, hoàn tất lượt và chuyển chế độ trước khi scan thùng tiếp. Khi đã scan thùng/đang xử lý, chương trình sẽ chặn chuyển chế độ.

## 7. Khi có lỗi hoặc muốn hủy

| Tình huống | Người cân cần làm |
|---|---|
| Mất mạng, timeout, “Lưu cân thất bại” | Ngừng thao tác; chụp ảnh thông báo và báo quản lý. Cần kiểm tra lượt đã vào hệ thống hay chưa trước khi cân lại. |
| Báo trùng mẻ/đã có dữ liệu cân | Tải/kiểm tra lịch sử theo hướng dẫn quản lý; không đổi mã thùng hoặc tạo lượt khác chỉ để lưu lại cùng lượng. |
| Chưa cân đủ thành phần nhưng scan hợp chất khác | Hoàn tất hợp chất đang cân hoặc yêu cầu quản lý xử lý hủy. Không đổ lẫn hợp chất khác vào thùng hiện tại. |
| Muốn hủy khi còn tua tạm | Hủy có thể xóa các tua tạm của đơn chất đang chọn; phải được quản lý kiểm tra lượng thực tế trước. Các lượt đã lưu lên hệ thống không tự bị xóa bởi nútHủy. |
| Không xác định được đã lưu hay chưa | Giữ nguyên thùng/lượng cân, ghi nhận tình trạng, báo quản lý; không cân lại từ đầu. |

Không coi việc đóng/mở ứng dụng hoặc bấmHủy là cách xử lý chung cho mọi lỗi lưu. Khi cần giữ tua tạm để đối chiếu, chờ quản lý hướng dẫn trước.

## 8. Bảng nghiệm thu tại máy

Các ca dưới chưa được xác nhận bằng thiết bị thật. Phần mềm đã kiểm thử với dữ liệu cô lập; quản lý chọn dữ liệu test phù hợp và đánh dấu kết quả thực tế. Lượng bên dưới là định mức đơn chất hoặc cấu hình minh họa, không dùng để tự thay công thức sản xuất.

| Ca | Thao tác | Kết quả mong đợi | Kết quả tại máy |
|---|---|---|---|
| 1 | Cân110g | Không hỏi chia tua>15kg; hiển thịg1 số lẻ | Chưa test |
| 2 | Đơn chất30kg, chuẩn15kg; tua đầu14.5kg hợp lệ | Đích tua sau15.5kg; có Min–Max | Chưa test |
| 3 | Giữ tải sau tua đầu, chưa đưa cân về0 | Không tự nhận lại cùng tua | Chưa test |
| 4 | Đơn chất30.0004kg; nhận15+15kg | Còn0.4g, cân đủ rồi lưu tổng, không kẹt ở0 | Chưa test |
| 5 | Grid tổng2.0004kg, cấu hình tương ứng1kg/mẻ | Đủ3 dòng1kg,1kg,0.4g; tổng không thiếu | Chưa test |
| 6 | Cân xong n-1 rồi chọn n-2 | n-2 còn chờ, nhận scan/cân riêng | Chưa test |
| 7 | Khôi phục tua cùng định mức/thùng | Tiếp tục từ lượng đã nhận, không cộng lẫn mẻ khác | Chưa test |
| 8 | Có tua tạm, định mức bị đổi hoặc scan thùng khác | Bị chặn và giữ dữ liệu tạm | Chưa test |
| 9 | Trong lúc cân scan sai chất | Có cảnh báo; đúng chất đang cân thì không cảnh báo sai | Chưa test |
| 10 | Ngoài Min–Max; sau đó vào khoảng và giữ ổn định | Đỏ khi ngoài khoảng; trong khoảng chờ ổn định/lưu đúng | Chưa test |
| 11 | Cân thêm xong, scan lại cùng hợp chất | Nhập định mức và tạo lượt mới; lượt cũ vẫn còn | Chưa test |
| 12 | Đổi Cân thêm/Hệ thống, có gộp giờ | Cân thêm tắt gộp; trở lại Hệ thống dùng gộp theo quy trình | Chưa test |

Mỗi ca nên ghi: ngày/xưởng/giờ, chế độ, mã hợp chất/đơn chất, dòng mẻ, mã thùng, định mức, sốkg/tua, thực cân từng tua, thông báo và ảnh kết quả. 

## Nội dung ngắn có thể gửi người dùng

### Thông báo lưu/tải có remark

Chụp rõ mã trong ngoặc vuông, mã lượt sau dấu# và phiên bản/build trong popup. Tra chi tiết tại [hướng dẫn remark](diagnostics-save-load.md).

| Thông báo | Người vận hành làm gì |
|---|---|
| WC-SAVE-PARTIAL | Mới nhận tua tạm; đưa cân về0 và cân tua tiếp theo. |
| WC-SAVE-OK | Đã lưu và cập nhật xong; tiếp tục theo chất/mẻ trên màn hình. |
| WC-SAVE-REFRESH-… kèm ĐÃ LƯU | Không cân lại. Bấm Tìm Kiếm để đọc lại kết quả; thao tác này không ghi thêm. |
| WC-SAVE-NOT-SAVED / REJECTED | Dừng, đọc nguyên nhân và báo quản lý; giữ dữ liệu tua tạm để đối chiếu. |
| WC-SAVE-UNKNOWN | Chưa xác định server đã ghi hay chưa. Không cân lại/hủy tua; quản lý kiểm tra lịch sử trước khi tiếp tục. |
| WC-LOAD-REPORT | Lỗi tải bảng; không có nghĩa lượt cân trước chưa lưu. Kiểm tra kết nối rồi tải lại. |
| WC-SCAN-RECIPE-CHANGED | Công thức/định mức không khớp dữ liệu đã tải; chưa bắt đầu lượt cân mới, cần tải lại. |

Nếu kế hoạch hoặc máy khác đã cập nhật dữ liệu, bấm Tìm Kiếm khi không đang cân để đồng bộ toàn bảng. Sau mỗi lần lưu, hệ thống chỉ tự cập nhật hợp chất/mẻ vừa cân.

### Gộp giờ có chất đã cân và chưa cân

Với hợp chất được phép gộp (TimeUse=2), bảng giữ lại các giờ đã cân đủ bằng dòng màu xanh, có Khung giờ nguồn; phần chưa cân ở các giờ khác hiện thành dòng đen. Ví dụ cùng chất A=4kg đã lưu, B=6kg chưa cân: dòng xanh A giữ4kg đã cân; dòng đen B có định mức6kg và tổng cân0. Chọn dòng đen để scan/cân B, hệ thống chỉ lưu vào B và giữ nguyên A. Nhiều giờ chưa cân vẫn cộng để cân chung, rồi phân bổ về đúng những giờ đó.

Dòng xanh lịch sử chỉ xem, không scan/ghi/xóa bằng Cân lại trong chế độ gộp; thông báo WC-MERGE-HISTORY chỉ rõ trường hợp này. Nếu cần cân lại giờ đã lưu, chuyển Không gộp và chọn đúng giờ để dùng quy trình Cân lại hiện có. Đã scan nhưng chưa lưu đủ thành phần là cân dở, không coi là hoàn tất; cân dở ngoài phiên và chất trừ bì vẫn giữ điều kiện chặn gộp trước đây.

Chọn đúng ngày–xưởng–giờ và chế độ trước khi scan thùng. Với chất>15kg, chọnkg/tua, cân theo Min–Max; sau mỗi tua đưa cân về0 rồi mới cân tiếp. Tua cuối bù lượng thực cân trước, kể cả phần nhỏ bằnggram. Những dòng n-1/n-2 là mẻ riêng, mỗi mẻ đều phải scan và cân đủ các đơn chất. Chỉ chuyển bước khi có thông báo lưu thành công toàn bộ. Khi báo đổi định mức, sai thùng, trùng mẻ hoặc lỗi lưu, dừng và báo quản lý; không tự cân lại hoặc xóa dữ liệu tạm.
