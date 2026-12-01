# Ghi chú pháp lý: clone giọng nói, cam kết người dùng và bằng chứng

_Tra cứu ngày 29/11/2026. Đây là ghi chú kỹ thuật để thiết kế phần mềm, **không phải tư vấn pháp lý**. Trước khi bán, nhờ luật sư rà soát bản cam kết và các điều khoản sử dụng._

## 1. Các luật liên quan

| Văn bản | Hiệu lực | Điểm liên quan đến CloneVoice |
|---|---|---|
| **Luật Trí tuệ nhân tạo** số 134/2025/QH15 | 01/03/2026 | **Điều 7** (hành vi bị cấm): lợi dụng AI để vi phạm pháp luật (k1); dùng yếu tố giả mạo, mô phỏng người thật để lừa dối, thao túng (k2b); tạo nội dung giả mạo nguy hại an ninh, trật tự (k2d); **tẩy xóa, làm sai lệch nhãn bắt buộc** (k5). **Điều 11** (minh bạch): **nhà cung cấp phải đánh dấu âm thanh do AI tạo ra ở định dạng máy đọc được** (k2); bên triển khai phải gắn nhãn dễ nhận biết khi mô phỏng giọng người thật (k4); Chính phủ quy định chi tiết hình thức gắn nhãn (k6). Phạt tối đa 2 tỷ đồng với tổ chức, 1 tỷ với cá nhân (theo tin Tuổi Trẻ 10/12/2025). |
| **Luật Bảo vệ dữ liệu cá nhân** số 91/2025/QH15 | 01/01/2026 | **Điều 9**: sự đồng ý phải tự nguyện, biết rõ loại dữ liệu và mục đích, thể hiện rõ ràng, **có thể in, sao chép hoặc ở định dạng kiểm chứng được**; mỗi mục đích đồng ý riêng; im lặng không phải là đồng ý. **Điều 31**: dữ liệu sinh trắc học (đặc điểm sinh học cá biệt để xác định một người) phải được bảo mật. Giọng nói dùng để nhân bản có thể bị coi là dữ liệu sinh trắc học. |
| **Luật Giao dịch điện tử** số 20/2023/QH15 | 01/07/2024 | **Điều 11**: thông điệp dữ liệu có giá trị làm chứng cứ; giá trị đó phụ thuộc vào **độ tin cậy của cách tạo và lưu trữ**, **cách bảo đảm toàn vẹn**, và **cách xác định người khởi tạo**. |
| Bộ luật Hình sự (cần luật sư xác nhận số điều theo bản sửa đổi mới nhất) | — | Các tội thường gặp khi dùng giọng giả: lừa đảo chiếm đoạt tài sản; sử dụng mạng máy tính, phương tiện điện tử để chiếm đoạt tài sản; làm nhục người khác; vu khống. |
| Bộ luật Dân sự 2015 | — | Bảo vệ danh dự, nhân phẩm, uy tín; bí mật đời tư; bồi thường thiệt hại ngoài hợp đồng. |

Nguồn đã đọc:
- [Điều 7 Luật Trí tuệ nhân tạo 2025](https://hethongphapluat.com/luat-tri-tue-nhan-tao-2025/dieu-7)
- [Điều 11 Luật Trí tuệ nhân tạo 2025](https://hethongphapluat.com/luat-tri-tue-nhan-tao-2025/dieu-11)
- [Luật 134/2025/QH15 trên Cổng văn bản Chính phủ (ngày hiệu lực)](https://vanban.chinhphu.vn/?pageid=27160&docid=216334&classid=1&typegroupid=3)
- [Tuổi Trẻ 10/12/2025: Quốc hội thông qua Luật Trí tuệ nhân tạo](https://tuoitre.vn/quoc-hoi-lan-dau-thong-qua-luat-tri-tue-nhan-tao-yeu-cau-gan-nhan-cac-san-pham-ai-20251210154340787.htm)
- [Luật Bảo vệ dữ liệu cá nhân 2025 (LuatVietnam)](https://luatvietnam.vn/dan-su/luat-bao-ve-du-lieu-ca-nhan-2025-so-91-2025-qh15-405135-d1.html)
- [Điều 11 Luật Giao dịch điện tử 2023](https://hethongphapluat.com/luat-giao-dich-dien-tu-2023/dieu-11)

## 2. Hệ quả cho người bán phần mềm

1. **Bản cam kết giúp chuyển trách nhiệm và tạo chứng cứ, nhưng không miễn nghĩa vụ của nhà cung cấp.** Anh vẫn có nghĩa vụ riêng, quan trọng nhất là đánh dấu máy đọc được cho âm thanh AI (Điều 11 khoản 2).
2. **Sự đồng ý phải có thật:** người dùng phải tự tích chọn (không tích sẵn), được xem toàn văn, và bản cam kết phải in được. App lưu bản `.txt` có thể in cho từng giọng.
3. **Thu thập dữ liệu để làm chứng cứ cũng là xử lý dữ liệu cá nhân.** Bản cam kết ghi rõ dữ liệu nào được ghi và vì sao (mục 4). Nếu sau này gửi bản ghi về máy chủ của anh, cần chính sách bảo mật và sự đồng ý riêng cho mục đích đó (Điều 9 khoản 4).
4. **Nghị định hướng dẫn hình thức gắn nhãn** (Điều 11 khoản 6) cần theo dõi. Khi ban hành, phải cập nhật định dạng đánh dấu trong file.

## 3. Bằng chứng: app ghi gì và mạnh đến đâu

Theo ba tiêu chí của Điều 11 Luật Giao dịch điện tử:

| Tiêu chí | Bản 0.5 đã làm | Còn yếu ở đâu | Cách tăng sức nặng |
|---|---|---|---|
| Xác định người khởi tạo | Một ô tích "Tôi đã đọc và đồng ý" (không tích sẵn); ghi tên máy, tài khoản Windows, mã cài đặt | Không có họ tên người dùng: chỉ biết máy và bản cài đặt nào đã đồng ý | Gắn với **mã bản quyền** lúc mua (họ tên, số điện thoại, giao dịch thanh toán): khi đó mỗi cam kết và mỗi file âm thanh truy được về người mua |
| Toàn vẹn | Sổ ghi `data/legal/ledger.jsonl` nối chuỗi SHA-256; mỗi giọng có `consent.json` và bản in `cam-ket.txt` | Sổ nằm trên máy người dùng: họ có thể xóa cả sổ | Gửi **mã băm** từng bản ghi về máy chủ của anh lúc kích hoạt hoặc khi clone (cần đồng ý riêng); bản ghi trên máy chủ không bị người dùng sửa |
| Truy nguyên file âm thanh | Mỗi WAV có khối `LIST/INFO` (nhãn AI) và khối `cvai` (JSON: mã cài đặt, mã giọng, mã cam kết, mã băm cam kết); sổ ghi mã băm SHA-256 của từng file | Chuyển sang MP3 hoặc cắt ghép là mất các khối này | **Watermark âm thanh không nghe thấy**, mang mã bản quyền, vẫn còn sau khi nén MP3 hoặc ghi lại qua loa. Khi một file lừa đảo xuất hiện, đọc watermark ra mã bản quyền để biết bản cài đặt nào đã tạo |

**Quy trình khi phát hiện vi phạm (gợi ý):**
1. Lấy file âm thanh vi phạm; đọc khối `cvai` (hoặc watermark khi đã có) để biết mã cài đặt, mã giọng, mã cam kết.
2. Đối chiếu với thông tin mua bản quyền tương ứng (khi đã có hệ thống bản quyền).
3. Yêu cầu người dùng hoặc cơ quan chức năng thu giữ máy: so mã băm file với sổ ghi; kiểm tra chuỗi băm còn nguyên; in `cam-ket.txt` của giọng đó.
4. Lập vi bằng (thừa phát lại) khi thu thập chứng cứ điện tử để tăng giá trị trước tòa.

## 4. Việc nên làm tiếp

1. Nhờ luật sư rà soát bản cam kết, bổ sung tên pháp nhân của nhà phát hành và luật áp dụng.
2. Làm **kích hoạt bản quyền** gắn danh tính người mua, và ghi mã bản quyền vào cam kết và file âm thanh.
3. Nghiên cứu **watermark âm thanh** chịu được nén MP3.
4. Theo dõi nghị định hướng dẫn gắn nhãn nội dung AI.
