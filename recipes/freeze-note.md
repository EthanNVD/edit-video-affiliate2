---
name: freeze-note
một câu: Cảnh đang chạy thì đứng hình (chớp 3 khung + màn trập), bút vàng khoanh tròn chi tiết, nhãn chữ bật lên
dùng khi: "Dừng lại xem cái này": chất vải, đường may, khoá kéo, chi tiết khác biệt
năng lượng: Trung bình cao (tương phản tốc độ)
tối đa: 2 lần/video
nguồn: video-shotcraft / rhythm/speed-ramp-freeze (định cách chú thích)
---

## Ghi trong script.json
```json
{ "src": 5.0, "effect": "freeze", "at": 1.3, "focus": [0.5, 0.6], "w": 1.4,
  "note": { "text": "VẢI 81 DÀY DẶN", "x": 560, "y": 980, "r": 170, "label_y": 700 } }
```
- `at`: giây đứng hình. Sau đó giữ ≥ 1,5 s (cảnh dài, `w` lớn) để người xem kịp đọc.
- `note.x/y/r`: tâm và bán kính vòng khoanh trên khung 1080×1920. Vòng hơi méo, xoay nhẹ cho giống nét tay.
- Tránh đặt vòng trùng vùng phụ đề (y 1150–1310).
