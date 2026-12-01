# Project Brief: aff-video-studio

## Vấn đề
Anh Thắng (affiliate thời trang nam) có rất nhiều clip quay thô (liền mạch ~1 phút 12 giây, không lời) của nhiều
sản phẩm. Cần ra **70–100 video hoàn chỉnh mỗi ngày** (~40 giây, có hook, giọng đọc, hiệu ứng) mà không ngồi edit tay.

## Giải pháp
Repo chạy trên máy Windows: Claude app desktop xem cảnh trong clip, viết kịch bản bán hàng khớp từng cảnh;
code tự tạo giọng đọc, cắt ghép, zoom, phụ đề, nhãn giá, SFX, nhạc nền và xuất mp4 + caption.
**Mỗi clip thô → đúng 1 video.** Thư mục đầu vào: tên thư mục = tên sản phẩm (+ `info.txt` tuỳ chọn).

## Đối tượng
- Giai đoạn 1: bạn chạy trên máy bàn của bạn.
- Giai đoạn 2: chép sang máy anh Thắng, dạy anh ấy 3 việc: bỏ clip vào thư mục, nhắn Claude "làm video", duyệt kết quả.

## MVP (đã có, 01/12/2026)
1. Phong cách "Chốt đơn": hook chữ + zoom giật + flash + whoosh, phụ đề tô từ khoá, nhãn thương hiệu/uy tín/giá, mũi tên giỏ hàng.
2. Giọng đọc edge-tts (tạm), cache từng câu; nhạc nền + 6 SFX tạo bằng code; chuẩn âm lượng.
3. Lệnh `scan / new / render / render-all`, skill `aff-video` cho Claude, render ~20–30 giây/video trên i5-10400F.

## Đã thêm (01/12/2026, lần 2)
- Giọng clone qua engine CloneVoice (OmniVoice, GPU Vulkan), cache từng câu, tự khởi động lại engine sau 8 câu.
- 10 thẻ công thức trong `recipes/` (chuyển thể video-shotcraft): crash-zoom, jump-cut, paparazzi, freeze-note,
  chuyển cảnh xfade, karaoke, marker, price-slam, energy-arc; cắt bám phách nhạc; SFX luân phiên.

## Việc tiếp theo
- **Giấy phép giọng:** OmniVoice là CC-BY-NC. Trước khi làm video bán hàng thật, đổi sang model cho phép thương mại
  (VoxCPM2 Apache-2.0) hoặc giọng có giấy phép thương mại.
- Mở khoá VieNeu-TTS (giọng chạy trên máy) và thử chất lượng.
- Phong cách "Sang trọng" và "Review thật"; phong cách học từ video mẫu khi anh Thắng gửi.
- Chia phụ đề không tách cụm từ khoá ("hoàn tiền"); lồng phụ đề khớp từng chữ bằng faster-whisper.
- Thử batch 10 clip thật của anh Thắng, đo thời gian và giới hạn dùng Claude mỗi ngày.

## Không làm (giai đoạn 1)
- Tự đăng video lên TikTok.
- Tạo cảnh bằng AI video (Flow, Muse); chỉ edit cảnh quay thật.
- Dùng repo bên thứ ba có giấy phép không rõ (AutoDub Studio, LYGIA, model AudioCraft).
