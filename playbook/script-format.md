# script.json

```json
{
  "product": "<đúng tên thư mục sản phẩm>",
  "source": "dau-vao/<Sản phẩm>/<clip>.mp4",
  "style": "chot-don",
  "voice": { "engine": "clonevoice", "voice": "Quốc Bảo", "speed": 1.2, "steps": 16 },
  "hook_text": ["DÒNG 1", "DÒNG 2", "DÒNG 3 (tô vàng)"],
  "lines": [
    {
      "id": "hook",
      "trans": "zoom",
      "speak": "Câu cho giọng đọc, số viết bằng chữ, tên tiếng Anh viết phiên âm.",
      "caption": "Câu hiện phụ đề, số viết bằng số 400K.",
      "keywords": ["400K", "hàng hiệu"],
      "overlay": { "type": "marker", "text": "THE CARPENTER", "y": 560 },
      "shots": [
        { "src": 25.0, "effect": "crash", "at": 0.3, "zoom": 1.2, "zoom_to": 1.6, "focus": [0.45, 0.55] },
        { "src": 16.0, "effect": "jumpcut", "trans": "whip" }
      ]
    }
  ],
  "tiktok_caption": "Caption đăng TikTok",
  "hashtags": ["#..."]
}
```

Cách đọc số, giá, lượt bán, từ tiếng Anh trong `speak`: xem `huong-dan-doc-so.md`.

## shots: chọn cảnh cho từng câu
- `src`: giây bắt đầu trong clip gốc (đọc trên sheet.jpg). Thời lượng cảnh tự chia theo độ dài câu đọc,
  điểm cắt trong câu tự bám phách nhạc (`beat_snap`).
- `w`: tỉ trọng thời gian giữa các cảnh trong câu (mặc định 1).
- `effect`: `zoom_in`, `zoom_out`, `static`, `punch`, `crash`, `jumpcut`, `paparazzi`, `freeze`
  (thông số từng loại: `recipes/*.md`).
- `zoom`: phóng nền (1.0–1.5). `focus`: [x, y] 0–1, điểm giữ lại khi phóng.
  **Che mặt người đang nói:** `zoom` 1.3–1.4 và `focus` y = 0.9–1.0.
- `trans`: chuyển cảnh vào cảnh này (`whip`, `zoom`, `flash`, `blur`, `slice`, `dissolve`, `leak`). Đặt `trans`
  ở cấp câu để áp cho cảnh đầu câu. Xem `recipes/transitions.md`.
- `speed`: 0.9–1.15 nếu cần kéo/dồn cảnh.

## overlay: một nhãn cho mỗi câu (tuỳ chọn)
- `badge` / `stats`: `{ "type": "badge", "text": "...", "y": 560 }` (`★` được hỗ trợ)
- `marker`: `{ "type": "marker", "text": "≤16 KÝ TỰ", "y": 560 }`
- `price`: `{ "type": "price", "price": "378K", "old": "480.000đ", "tag": "GIẢM 21%", "y": 660, "land": 1.33 }`
- `cta`: `{ "type": "cta", "text": "BẤM GIỎ HÀNG\\NCHỌN SIZE NGAY", "x": 430, "y": 1420, "arrow": [100, 1470] }`
- `"hold": true` giữ nhãn tới hết video, `"delay"` trễ xuất hiện (giây).

## Vùng an toàn TikTok (khung 1080×1920)
Không đặt chữ quan trọng ở y < 250 (thanh trên), y > 1600 (tên kênh, caption) và x > 950 (nút tim, bình luận).
Phụ đề nằm ở y ≈ 1230: vòng khoanh, nhãn tránh dải 1150–1310.

## Kiểm tra sau render
```
ffmpeg -v error -y -i "dau-ra/<SP>/<clip>.mp4" -vf "select='eq(n\,10)+eq(n\,60)+eq(n\,200)+eq(n\,400)+eq(n\,600)+eq(n\,800)',scale=270:480,tile=6x1" -vsync vfr -frames:v 1 check.jpg
```
Xem: không lộ mặt người đang nói, chữ không tràn, giá đúng, vòng khoanh đúng chỗ.
