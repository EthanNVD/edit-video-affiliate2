# Project Brief: CloneVoice 0.5 — bản thương mại

_Ngày: 2026-11-28 · Nguồn: buổi brainstorm với chủ dự án. Brief gốc của dự án vẫn ở [BRIEF.md](BRIEF.md)._

## Vấn đề

- Người làm nội dung (YouTube, sách nói, lồng tiếng video) cần đọc hàng loạt kịch bản bằng một giọng đã clone, và cần lồng tiếng khớp mốc thời gian của phụ đề.
- Bản 0.4.0 chỉ thêm được nhiều file `.txt` qua một nút, chưa chọn được cả thư mục, phải bấm chạy riêng, và chưa hỗ trợ SRT.
- Model OmniVoice đang dùng có giấy phép **CC-BY-NC**: không được dùng trong phần mềm bán cho khách.

## Giải pháp

Phần mềm Windows chạy hoàn toàn trên máy khách (không phí API): bỏ vào một thư mục kịch bản hoặc phụ đề, chọn một giọng, bấm chạy, nhận về loạt file WAV. Với SRT, file WAV dài đúng bằng phụ đề, mỗi câu nằm đúng mốc thời gian.

## Đối tượng

Khách mua phần mềm: người làm YouTube, kênh sách nói, người lồng tiếng/biên dịch video. Không rành kỹ thuật, dùng Windows phổ thông, có hoặc không có GPU.

## MVP Features

1. **Model cho phép thương mại** _(làm trước tiên, chặn việc bán)_
   - Khảo sát các model audio.cpp hỗ trợ có giấy phép thương mại, tiếng Việt và clone giọng (ứng viên cần kiểm tra: VieNeu, CosyVoice3, Qwen3-TTS…).
   - So sánh chất lượng tiếng Việt, tốc độ CPU/GPU và việc hỗ trợ ép độ dài câu (cần cho SRT).
   - Kiểm tra giấy phép của toàn bộ thành phần đóng gói kèm.

2. **Thêm hàng loạt vào Kế hoạch**
   - Chọn nhiều file **hoặc** cả một thư mục; app lấy mọi file `.txt` và `.srt` bên trong.
   - Xếp theo tên file, thứ tự số tự nhiên (Tập 2 đứng trước Tập 10).
   - Mặc định tất cả dùng chung giọng và tốc độ đang chọn; vẫn sửa được từng dòng trong bảng.
   - Có tùy chọn **"Thêm và chạy ngay"**.
   - Vẫn giữ cách thêm từng kịch bản một (tên + nội dung).

3. **Lồng tiếng theo SRT**
   - Mỗi file `.srt` là một dòng trong bảng Kế hoạch, có nhãn "SRT · số câu · tổng thời lượng"; trộn được với `.txt` trong cùng kế hoạch.
   - Kết quả: **một file WAV** dài đúng mốc kết thúc của câu cuối.
   - Quy tắc canh thời gian, ưu tiên khớp chuẩn:
     1. Mỗi câu **luôn bắt đầu đúng mốc** trong SRT.
     2. Câu đọc tự nhiên dài hơn khung được lấn sang khoảng trống, nhưng phải dừng trước câu kế tiếp (chừa ~0,1 giây).
     3. Vẫn không vừa thì ép nhanh bằng `duration_sec` cho vừa đúng chỗ trống.
     4. Lệch nhỏ còn lại thì cắt hoặc đệm im lặng; không bao giờ đè lên câu sau.
   - Đọc được SRT có BOM, xuống dòng kiểu Windows và Unix, câu nhiều dòng; bỏ thẻ định dạng như `<i>` hoặc `{\an8}`.
   - Báo lỗi rõ khi mốc thời gian sai, chồng nhau hoặc file không phải SRT.
   - Tiến độ hiển thị theo câu (ví dụ 57/182 câu); dùng chung cơ chế tự khởi động lại và tiếp tục từ chỗ dở như văn bản thường.

4. **Sẵn sàng bán**
   - Kích hoạt bản quyền (license key) dùng được khi không có mạng sau lần kích hoạt đầu.
   - Giao diện gọn theo 3 bước **Giọng → Kịch bản → Chạy**; thiết lập kỹ thuật (số luồng, số bước, độ dài đoạn) ẩn vào mục Nâng cao, mặc định tự chọn theo máy.
   - Điều khoản sử dụng và xác nhận có quyền dùng giọng trước khi clone.
   - Gói phát hành gọn (một file ZIP hoặc trình cài đặt) kèm hướng dẫn ngắn.

## Đã có từ 0.4.0 (dùng lại)

- Bảng Kế hoạch: chạy tuần tự, sửa ngay trong bảng, nghe/lưu WAV, ước tính thời gian.
- CPU tối ưu (dùng hết luồng), Vulkan tự khởi động lại và tiếp tục đoạn dở.
- Engine dùng thư mục tạm cạnh app (không phụ thuộc ổ C:).

## Đã kiểm chứng

- **Ép độ dài câu:** OmniVoice `duration_sec` hoạt động. Cùng một câu, yêu cầu 2,0 giây ra 2,2 giây; yêu cầu 5,0 giây ra 4,9 giây (sai số khoảng ±0,2 giây, app tự cắt/đệm). Model mới cần có khả năng tương đương.
- **NVIDIA/CUDA:** chủ dự án đã tự thử trên máy NVIDIA và chạy tốt.

## Rủi ro

- **Model:** nếu chưa có model thương mại đạt chất lượng tiếng Việt thì chưa bán được.
- **Tốc độ CPU:** rất chậm (một SRT 10 phút có 150–250 câu, có thể mất vài giờ). Nên khuyến nghị khách dùng GPU (NVIDIA đã chạy tốt).
- **Vulkan (AMD):** engine audio.cpp v0.9.1 tự abort sau khoảng 15–25 lượt; app đã tự hồi phục nhưng chưa chạy trọn một văn bản dài để xác nhận.
- **Pháp lý khi clone giọng:** cần điều khoản và lời cam kết của người dùng.

## Không làm (Out of scope)

- Trang chi tiết từng câu SRT (nghe hoặc tạo lại riêng từng câu).
- Xuất MP3, ghép thẳng vào video, xuất SRT mới.
- Bản macOS, bản web hoặc đám mây.
