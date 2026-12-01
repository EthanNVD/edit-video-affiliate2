---
name: aff-video
description: Edit clip quay thô sản phẩm (không tiếng) thành video affiliate TikTok 9:16 có hook, giọng đọc, phụ đề, nhãn giá, hiệu ứng hình và âm thanh. Dùng khi người dùng bỏ clip vào dau-vao/ và nói "làm video", "edit clip", "chạy hết", hoặc muốn đổi phong cách.
---

# Quy trình (làm đúng thứ tự)

1. `python tools/make.py scan` → danh sách clip CHƯA LÀM.
2. Với mỗi clip: `python tools/make.py new "dau-vao/<Sản phẩm>/<clip>.mp4"`.
3. **Xem** `work/<SP>/<clip>/sheet.jpg` (2 khung/giây, có ghi giờ) và `clip.json` (thời lượng, info.txt).
   Ghi nhận: giây nào là cận chi tiết (logo, cúc, mác), giây nào toàn thân sản phẩm, tay chỉ form,
   **giây nào lộ mặt người đang nói** (phải cắt bằng zoom + focus thấp hoặc tránh dùng).
4. Lên khung theo `recipes/energy-arc.md`, chọn thủ pháp từ `recipes/README.md` (mỗi thủ pháp làm "nhân vật chính"
   một lần, cú va đập toàn khung ≤ 3), rồi viết `work/<SP>/<clip>/script.json` theo `playbook/script-format.md`.
5. `python tools/make.py render "work/<SP>/<clip>"` → `dau-ra/<SP>/<clip>.mp4` + `.txt` (caption, hashtag).
6. Kiểm tra: trích 4–6 khung (lệnh trong playbook) và **xem** — chữ không tràn, không lộ mặt nói, giá đúng.
Nhiều clip: viết hết script.json trước rồi `python tools/make.py render-all`.

# Luật nội dung (bắt buộc)

- **Chỉ dùng thông tin có trong tên thư mục, info.txt hoặc thấy rõ trong clip.** Không bịa công dụng,
  chất liệu, số lượng bán, giá, khuyến mãi. Không có giá thì không nói giá.
- Hook 3 giây đầu: một câu gây tò mò hoặc chạm nỗi đau + chữ hook 2–3 dòng (≤ 18 ký tự/dòng).
- Khung kịch bản 6–7 câu: hook → giới thiệu → chất liệu → form/công dụng → uy tín (nếu có số liệu) → giá/ưu đãi → kêu gọi bấm giỏ hàng.
- `speak` viết **số bằng chữ** cho giọng đọc ("ba trăm bảy mươi tám nghìn"); `caption` viết số ("378K").
- Các clip cùng một sản phẩm: **mỗi clip một hook và cách diễn đạt khác**, không chép lại.
- Không hứa hẹn tuyệt đối ("không bao giờ nhăn", "rẻ nhất thị trường"), không so sánh hạ thấp thương hiệu khác.

# Đổi phong cách

Phong cách nằm ở `styles/*.json` (nhịp, cỡ chữ, màu, nhạc, SFX). Người dùng nói "chữ to hơn", "nhạc nhỏ lại",
"bỏ flash" → sửa file style tương ứng, không sửa code. Phong cách mới: chép `chot-don.json` rồi đổi tên + giá trị,
đặt `"style": "<tên>"` trong script.json.

# Giọng đọc

`"voice"` trong script.json:
- `{"engine":"clonevoice","voice":"Quốc Bảo","speed":1.2,"steps":16}` (**mặc định**, speed 1.2 = nhịp bán hàng nhanh): giọng nam trung niên
  Quốc Bảo kèm sẵn trong repo (`python tools/setup_runtime.py` tải 1 lần: model + engine + 6 giọng preset).
  Windows chạy GPU Vulkan ~10 s/câu; Linux chạy CPU, chậm hơn nhiều (~phút/câu).
  Đổi `voice` sang giọng preset khác (Minh Khôi, Hà My, Thu Trang…). Model OmniVoice là **CC-BY-NC (phi thương mại)**.
- `{"engine":"edge","name":"vi-VN-NamMinhNeural","rate":"+3%"}`: giọng Microsoft, cần mạng, hay bị ngắt.
- `{"engine":"vieneu"}`: chạy trên máy, cần `hf auth login` + đồng ý điều khoản neucodec.
Giọng clone đọc tiếng Anh kém: viết phiên âm trong `speak` ("lắc xu ri, đờ các pen tơ"), giữ chữ gốc ở `caption`.
