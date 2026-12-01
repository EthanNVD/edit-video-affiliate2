---
name: transitions
một câu: Chọn chuyển cảnh theo chênh lệch năng lượng giữa hai cảnh; mặc định là cắt cứng
nguồn: video-shotcraft / transition/shot-transitions, transition-hidden-cut, white-flash, wipe-transitions
---

Ghi `"trans"` ở **cảnh nhận** (hoặc ở câu: áp cho cảnh đầu của câu).

| trans | Hình | Âm | Dùng khi |
|---|---|---|---|
| (bỏ trống) | cắt cứng, có chớp trắng nếu là đầu câu | whoosh/swoosh luân phiên | mặc định |
| `whip` | lia ngang 0,2 s | swoosh | hai cảnh cùng năng lượng, cùng chủ thể |
| `zoom` | phóng xuyên 0,25 s | whoosh | từ hook sang giới thiệu (cao -> trung) |
| `flash` | trắng xoá 0,18 s | whoosh | đổi ý mạnh |
| `blur` | nhoè ngang 0,25 s | swoosh | hai cảnh chi tiết liên tiếp |
| `slice` | cắt lát ngang 0,25 s | swoosh | đổi góc nhìn cùng sản phẩm |
| `dissolve` | hoà tan 0,35 s | không | sau cú mạnh, hạ nhịp (sau giá đập) |
| `leak` | cắt cứng giấu trong vệt sáng ấm | swoosh nhẹ | phong cách ấm, sang |

## Luật
- Năng lượng chênh lớn (cao -> thấp) dùng `zoom`/`dissolve`; ngang nhau dùng `whip`/`slice`.
- Một video không dùng quá 4 loại chuyển cảnh, mỗi loại có lý do.
