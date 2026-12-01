# Thẻ công thức cảnh (recipes)

Mỗi thẻ là một thủ pháp dựng **đã có sẵn trong code**, Claude chỉ việc ghi tên vào `script.json`.
Chuyển thể từ thư viện [video-shotcraft](https://github.com/Vincentwei1021/video-shotcraft) (Apache-2.0, xem
`ATTRIBUTION.md`), viết lại cho **video quay thật** bằng ffmpeg + phụ đề ASS thay vì Remotion.

| Nhóm | Thẻ | Ghi trong script.json | Năng lượng | Tối đa/video |
|---|---|---|---|---|
| Máy quay | [crash-zoom](crash-zoom.md) | shot `"effect": "crash"` | Cao | 2 |
| Nhịp | [jump-cut](jump-cut.md) | shot `"effect": "jumpcut"` | Cao | 2 |
| Nhịp | [chụp liên thanh](paparazzi.md) | shot `"effect": "paparazzi"` | Đỉnh | **1** |
| Nhịp | [đứng hình khoanh tròn](freeze-note.md) | shot `"effect": "freeze"` + `note` | Trung bình cao | 2 |
| Máy quay | zoom chậm | `zoom_in` / `zoom_out` / `static` | Thấp | không giới hạn |
| Chuyển cảnh | [chuyển cảnh](transitions.md) | `"trans"`: whip, zoom, flash, blur, slice, dissolve, leak | tuỳ loại | — |
| Chữ | [phụ đề karaoke](karaoke.md) | style `caption.mode = "karaoke"` | — | — |
| Chữ | [bút dạ gạch chân](marker.md) | overlay `"type": "marker"` | Trung bình | 2 |
| Chữ | [giá đập xuống](price-slam.md) | overlay `"type": "price"` | Đỉnh | **1** |
| Chữ | hook phóng chữ | style `hook.lead_zoom` | Cao | 1 (đầu video) |
| Cả video | [cung năng lượng](energy-arc.md) | thứ tự câu | — | — |

## Luật chung (rút từ aesthetic-rules của shotcraft)

1. **Mỗi thủ pháp chỉ làm "nhân vật chính" một lần** trong video (P4). Lặp lại thì lần thứ hai làm mờ lần đầu.
2. **Cú va đập toàn khung ≤ 3 lần/video** (R4): crash có rung, chụp liên thanh, giá đập. Còn lại chỉ động ở lớp chữ.
3. **Sau thông tin quan trọng phải có khoảng thở** (R1): giá, thương hiệu đứng yên ≥ 1 giây trước khi cắt.
4. **Tốc độ đến từ gia tốc, không phải chạy nhanh đều** (R2): đẩy gấp 6 khung có lùi đà, không zoom đều đều.
5. **Không rung tay giả** (Q3). Chỉ rung đúng khoảnh khắc va đập, tắt trong ~6 khung.
6. **Chữ đọc được tối thiểu ~4,5 % chiều cao khung** (Q11): phụ đề ≥ 84 px ở khung 1920.
7. **Âm thanh gắn đúng khung hành động** (S2, S4): whoosh/swoosh luân phiên, giảm âm lượng dần; giá đập theo câu
   riser → thump → lấp lánh.
8. **Tự kiểm khung hình trước khi giao** (P1): trích 8–16 khung, xem từng khung.
