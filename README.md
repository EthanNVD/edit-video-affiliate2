# aff-video-studio — bản portable (edit-video-affiliate2)

Biến **clip quay thô sản phẩm** (không cần tiếng) thành **video affiliate TikTok 9:16** có hook, giọng đọc,
phụ đề tô từ khoá, nhãn thương hiệu/giá/lượt bán, mũi tên giỏ hàng, zoom, flash, whoosh, nhạc nền tự nhỏ khi có giọng.

Khác với bản gốc: **giọng đọc kèm sẵn trong repo**. Chỉ cần clone repo này, chạy setup 1 lần,
agent (hoặc người) trên máy mới là đủ giọng — không cần app CloneVoice riêng, không cần ổ D:.

## Cài lần đầu (máy mới)

```bash
pip install numpy scipy soundfile edge-tts
python tools/setup_runtime.py   # tải model OmniVoice 1,35 GB + engine audio.cpp + 6 giọng preset (kiểm SHA256)
python tools/make.py setup      # tạo SFX/nhạc, chép font
```

Cần ffmpeg (bản có libass) trong PATH. Windows và Linux đều chạy được.

## Dùng hằng ngày
1. Bỏ clip vào `dau-vao/<Tên sản phẩm>/` (mỗi thư mục một sản phẩm, nhiều clip). Thêm `info.txt` nếu có giá, ưu đãi.
2. Mở Claude app desktop ở thư mục này, nói: **"làm video cho các clip mới"**.
3. Lấy video ở `dau-ra/<Tên sản phẩm>/`, kèm file `.txt` caption + hashtag.

## Lệnh
| Lệnh | Việc |
|---|---|
| `python tools/setup_runtime.py` | tải/kiểm tra model + engine + giọng (chạy 1 lần, chạy lại để bổ sung đồ thiếu) |
| `python tools/make.py setup` | tạo SFX/nhạc, chép font (chạy 1 lần) |
| `python tools/make.py scan` | clip nào chưa làm |
| `python tools/make.py new <clip>` | tạo dự án + ảnh lưới cảnh |
| `python tools/make.py render <work/SP/clip>` | dựng một video |
| `python tools/make.py render-all` | dựng mọi clip đã có kịch bản |

## Phong cách
`styles/chot-don.json` (mặc định). Thêm phong cách mới bằng cách chép file và đổi giá trị.

## Thủ pháp dựng
Xem `recipes/README.md`: crash-zoom, jump-cut, chụp liên thanh, đứng hình khoanh tròn, 7 kiểu chuyển cảnh,
phụ đề karaoke, bút dạ gạch chân, giá đập xuống, khung năng lượng cả video.
Chuyển thể từ video-shotcraft (Apache-2.0), viết lại cho video quay thật.

## Giọng đọc
- `clonevoice` (**mặc định, giọng Quốc Bảo**): giọng preset nam trung niên, kèm sẵn trong repo.
  Engine audio.cpp (OmniVoice) chạy trong `runtime/` của repo. Windows chạy GPU Vulkan ~10 s/câu
  (nạp model ~25 s); Linux chạy CPU, chậm hơn nhiều (theo số liệu của repo CloneVoice: 1 câu ngắn
  16 bước mất ~4 phút trên i5-10400F; máy yếu hơn thì lâu hơn nữa). Đổi giọng bằng
  `"voice": "<tên giọng>"` trong script.json (Hà My, Thu Trang, Bà Ngọc, Minh Khôi, Ông Hùng).
  Model OmniVoice theo giấy phép CC-BY-NC. Repo này dùng cá nhân, offline, phi thương mại.
  Repo này nên để ở chế độ riêng tư.
- `edge` (tạm): giọng Microsoft NamMinh/HoaiMy, cần mạng, đôi khi bị ngắt (tự thử lại 5 lần).
- `vieneu`: chạy trên máy. Cần `hf auth login` và bấm đồng ý ở huggingface.co/neuphonic/distill-neucodec
  và huggingface.co/neuphonic/neucodec-onnx-decoder-int8.

Nhạc và SFX trong `assets/` được tạo bằng code (`tools/sfx.py`), không dính bản quyền.
Muốn dùng nhạc khác: bỏ file `.wav` có giấy phép vào `assets/music/` và đổi `music.file` trong style.

## Phong cách — mỗi video một kiểu

Repo có 4 phong cách trong `styles/`, chọn bằng `"style"` trong `script.json`:
`chot-don` (mặc định, bán nhanh), `sang-trong` (chậm, hàng cao cấp),
`review-that` (review tin cậy), `nang-dong` (nhanh, hàng trẻ/trend). Mỗi kiểu
khác nhau ở nhịp cắt, phụ đề, màu chữ, nhạc nền và độ tương phản — không chỉ
khác hiệu ứng. Luật: không dùng cùng một phong cách cho 2 video liên tiếp,
chọn theo mood sản phẩm. Chi tiết: `playbook/chon-style.md`.

## Trong repo có gì
- `tools/` — pipeline dựng video (`make.py` là lệnh duy nhất) + `setup_runtime.py` (tải runtime giọng).
- `clonevoice/` — toàn bộ mã nguồn repo CloneVoice (C#/.NET app + tài liệu), kèm để tham chiếu.
  Giọng và engine không nằm trong git mà do `setup_runtime.py` tải về (xem `tools/runtime_manifest.json`).
- `runtime/` (tạo bởi setup, không đưa vào git) — model, engine, giọng preset đã tải về.

## Nguồn
- Pipeline dựng video: repo gốc edit-video-affiliate (không sửa repo gốc; đây là bản portable riêng).
- Giọng/engine/model: repo CloneVoice + audio.cpp v0.9.1 + model OmniVoice Q8 (HuggingFace).
