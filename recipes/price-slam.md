---
name: price-slam
một câu: Giá cũ hiện -> vạch đỏ gạch ngang -> giá mới từ 280 % đập xuống, rung khung, tia tập trung, tách màu 3 khung
dùng khi: Câu báo giá. Đây là đỉnh năng lượng của video
năng lượng: Đỉnh
tối đa: **1 lần/video**
nguồn: video-shotcraft / ui-entrance/product-card-progressive-assemble + effects/slam-entrance-moves (score-slam)
       + effects/impact-feedback (anime-impact)
---

```json
"overlay": { "type": "price", "price": "378K", "old": "480.000đ", "tag": "GIẢM 21%", "y": 660, "land": 1.33 }
```
- `land`: giây (tính từ đầu câu) giá đập xuống. Đi cùng `paparazzi` thì đặt 1.33 (lần chớp thứ 3).
- Âm thanh tự động theo câu "riser -> thump -> ding -> lấp lánh" (sound-design §4.3).
- **Chỉ dùng giá có trong info.txt.** Không có giá gốc thì bỏ `old`, không có % giảm thì bỏ `tag`.
