---
name: crash-zoom
một câu: Toàn cảnh -> lùi đà 6 khung -> đẩy gấp 6 khung vào chi tiết, chạm đích thì rung (nặng) hoặc nảy (đàn hồi)
dùng khi: Hook mở đầu, "điểm mặt" chi tiết đắt giá (logo, đường may, mác)
năng lượng: Cao (cú va tức thời)
tối đa: 2 lần/video, không dùng cả rung lẫn nảy trong cùng một cú
nguồn: video-shotcraft / camera/crash-zoom-punch
---

## Ghi trong script.json
```json
{ "src": 25.0, "effect": "crash", "at": 0.3, "zoom": 1.2, "zoom_to": 1.6,
  "focus": [0.45, 0.55], "land": "shake" }
```
- `at`: giây trong cảnh bắt đầu đẩy (giữ toàn cảnh trước đó ≥ 0,3 s để mắt kịp nhìn).
- `zoom`: phóng nền (che mặt người nói, che mép xấu). `zoom_to`: độ phóng cuối (1,5–2,0).
- `focus`: điểm đích [x, y] 0–1. `land`: `shake` (rung 14 px tắt dần ~6 khung) hoặc `bounce` (vượt 5 % rồi về).
- Tự gắn âm: whoosh lúc đẩy + impact lúc chạm.

## Bẫy
- Đích phải là chi tiết sắc nét; clip mờ thì `zoom_to` ≤ 1,6.
- Đẩy > 10 khung thì thành zoom thường, mất lực.
