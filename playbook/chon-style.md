# Chọn phong cách cho mỗi video — đừng lặp một kiểu

Repo có 4 phong cách đầy đủ trong `styles/` (chọn bằng `"style": "<tên file>"`
trong `script.json`). Mỗi phong cách khác nhau ở nhịp cắt, phụ đề, màu chữ,
nhạc nền, độ tương phản — không chỉ khác hiệu ứng.

## 4 phong cách

| Phong cách | Nhịp | Phụ đề | Nhạc | Hợp với |
|---|---|---|---|---|
| `chot-don` (mặc định) | Nhanh, cắt theo phách 118 BPM | karaoke, nảy chữ, vàng | upbeat 118 BPM | Bán nhanh, chốt đơn, giá rẻ |
| `sang-trong` | Chậm, khoảng thở 0.45s | trơn, không karaoke, vàng gold | chậm 82 BPM | Hàng cao cấp, giá cao, cần cảm giác đắt tiền |
| `review-that` | Vừa, chắc chắn | karaoke, không nảy chữ, xanh teal | vừa 100 BPM | Review, so sánh, nói chất liệu và độ bền |
| `nang-dong` | Rất nhanh, 128 BPM | karaoke, nảy chữ, cam | nhanh 128 BPM | Hàng trẻ, trend, cần cảm giác gấp gáp |

## Luật xoay phong cách

1. **Không dùng cùng một phong cách cho 2 video liên tiếp** của cùng một shop
   hay cùng một dòng sản phẩm. Xoay vòng: chốt đơn → review thật → sang trọng
   → năng động → …
2. **Chọn theo mood sản phẩm, không chọn theo thói quen.** Quần âu công sở
   sang thì `sang-trong` hoặc `review-that`; áo trend giá rẻ thì `nang-dong`
   hoặc `chot-don`.
3. **Mỗi phong cách có bộ công thức riêng** (ghi trong `description` của file
   style). Ví dụ `sang-trong` chỉ dùng zoom chậm, dissolve, marker, freeze-note;
   không dùng crash-zoom, jump-cut, paparazzi, price-slam. Đừng bê nguyên bộ
   hiệu ứng của chốt đơn sang phong cách khác.
4. **Đổi cả nhạc, không chỉ đổi hiệu ứng.** Nhạc của mỗi phong cách đã tạo sẵn
   trong `assets/music/` khi chạy `make.py setup` (sang-trong.wav 82 BPM,
   review.wav 100 BPM, nang-dong.wav 128 BPM, upbeat.wav 118 BPM).
5. Muốn thêm phong cách mới: copy một file trong `styles/`, đổi tên, sửa các
   thông số theo mẫu trong file đó, rồi ghi `"style": "<tên mới>"` trong
   `script.json`. Không cần sửa code render.

## Khai thác thư viện công thức

Thư viện `recipes/` có 9 thẻ (crash-zoom, jump-cut, paparazzi, freeze-note,
transitions, karaoke, marker, price-slam, energy-arc). Mỗi video chọn một
**bộ 3–4 thẻ chủ đạo** khác nhau, thay vì dùng đủ 9 thẻ mọi lần:

- Chốt đơn: crash-zoom + paparazzi + price-slam + karaoke.
- Sang trọng: freeze-note + marker + dissolve + zoom chậm.
- Review thật: freeze-note + marker + jump-cut nhẹ + karaoke không nảy.
- Năng động: crash-zoom + jump-cut + paparazzi + price-slam, cắt theo phách.

Giữ luật chung trong `recipes/README.md`: mỗi thủ pháp chỉ làm nhân vật chính
một lần trong video; cú va đập toàn khung tối đa 3 lần.
