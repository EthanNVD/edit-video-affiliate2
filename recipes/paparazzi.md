---
name: paparazzi
một câu: Đứng hình, 3 lần chớp trắng như máy ảnh, mỗi lần một cỡ khung (toàn -> vừa -> cận), dồn dập 22f -> 18f
dùng khi: Khoảnh khắc "đăng quang": lộ giá, lộ con số bán chạy. Kết hợp với giá đập xuống ở lần chớp thứ 3
năng lượng: Đỉnh (cú mạnh nhất video)
tối đa: **1 lần/video**
nguồn: video-shotcraft / rhythm/beat-cut-moves (paparazzi-flash)
---

## Ghi trong script.json
```json
{ "src": 29.8, "effect": "paparazzi", "levels": [1.15, 1.45, 1.8], "focus": [0.5, 0.75], "w": 2.2 }
```
- Lần chớp ở khung 0, 22, 40 của cảnh (≈ 0 s, 0,73 s, 1,33 s). Mỗi lần có tiếng màn trập + dư chấn 1.03 -> 1.
- Sau chuỗi chớp **phải giữ yên ≥ 2 giây** (đặt `w` lớn), không thì ba cú chớp thành loạn.
- Ghép với overlay giá: `"land": 1.33` để giá đập đúng lần chớp thứ 3.
- Chọn khung nguồn sắc nét và không có mặt người (đứng hình nên lỗi gì cũng lộ).
