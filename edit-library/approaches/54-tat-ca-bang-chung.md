# 54. Tất cả bằng chứng

**Ý tưởng một câu:** Dồn mọi bằng chứng vào một video: sao, lượt bán, hoàn tiền cùng xuất hiện.

## (a) Tổng quan

- **Phong cách (style):** `review-that` (Review thật)
- **Năng lượng:** Trung bình
- **Kiểu hook:** dồn mọi bằng chứng
- **Bằng chứng chính:** Sao + lượt bán + bảo hành
- **Cách lộ giá:** Hiện chậm ở câu giá
- **Kiểu CTA:** Kết bằng bảo hành

## (b) Hợp với / không hợp với

- **Hợp với:** Shop có đủ cả sao cao, bán nhiều, bảo hành tốt.
- **Không hợp với:** Shop chỉ có một điểm mạnh, dồn sẽ lộ điểm yếu.

## (c) Nhịp + năng lượng

- `gap_between_lines`: 0.3 giây; `tail`: 1.0 giây; `beat_snap`: bật.
- Nhạc: review.wav 100 BPM, volume 0.16.
- Diễn biến: Thay vì chọn một bằng chứng chủ đạo, cách này xếp cả ba: sao ở hook, lượt bán ở câu uy tín, hoàn tiền ở CTA. Mỗi bằng chứng một câu, không chen nhau trong cùng một khung hình.

## (d) Cảnh quay + hiệu ứng theo từng câu

| Câu | Effect | Trans | Overlay |
|---|---|---|---|
| Hook | `zoom_in` ★ | `cut` | badge "★ 4.8 SAO" |
| Giới thiệu | `zoom_in` | `whip` | marker "THE CARPENTER" |
| Chất liệu | `freeze` | `blur` | — |
| Form/dáng | `zoom_in` | `slice` | — |
| Uy tín | `static` ★ | `cut` | badge "ĐÃ BÁN 4354 CHIẾC" |
| Giá | `zoom_in` | `flash` | price |
| CTA | `zoom_in` ★ | `cut` | badge "KHÔNG VỪA HOÀN TIỀN" |

- Dấu ★: câu mang dấu ấn của cách này (câu được chọn khác mẫu nền của style).
- `src` trong sketch dưới đây lấy theo clip quần âu gốc (cận sản phẩm 0–9,5s và 25–29,5s; người bán nói 10–19,5s và 30–37,9s): **phải kiểm lại trên sheet.jpg của clip thật** trước khi render.

## (e) Chuyển cảnh

- Dùng: `cut`, `whip`, `blur`.
- Luật: tối đa 4 loại chuyển cảnh/video; chênh lệch năng lượng lớn thì dùng `zoom`/`dissolve`, ngang nhau thì `whip`/`slice`.

## (f) Phụ đề + hook chữ

- Phụ đề: karaoke, không nảy chữ (pop off), highlight xanh teal.
- Hook chữ: không lead_zoom, không flash, stagger 180ms; `hook_text`: "SAO CAO", "BÁN NHIỀU", "LẠI HOÀN TIỀN".
- Chữ đọc được tối thiểu 84 px ở khung 1920 (phụ đề), hook chữ không đặt ở y < 250.

## (g) Overlay

- Các overlay dùng trong video: badge "KHÔNG VỪA HOÀN TIỀN", badge "ĐÃ BÁN 4354 CHIẾC", badge "★ 4.8 SAO", marker "THE CARPENTER", price.
- Mỗi câu tối đa một overlay. Marker tối đa 2 lần/video, price-slam tối đa 1 lần/video.

## (h) Nhạc + màu (grade)

- Nhạc: review.wav 100 BPM, volume 0.16.
- Grade: `eq=contrast 1.04, saturation 1.02, brightness 0.01` (lấy từ style `review-that`).
- Loudness: -14 LUFS.

## (i) Sketch script.json tối thiểu

```json
{
  "product": "Quần âu nam The Carpenter",
  "source": "dau-vao/Quần âu nam The Carpenter/quan-au-the-carpenter.mp4",
  "style": "review-that",
  "voice": {
    "engine": "clonevoice",
    "voice": "Quốc Bảo",
    "speed": 1.2,
    "steps": 16
  },
  "hook_text": [
    "SAO CAO",
    "BÁN NHIỀU",
    "LẠI HOÀN TIỀN"
  ],
  "lines": [
    {
      "id": "hook",
      "trans": "cut",
      "speak": "Bốn phẩy tám sao, đã bán bốn nghìn ba trăm năm mươi bốn chiếc, không vừa còn được hoàn tiền.",
      "caption": "SAO CAO, BÁN NHIỀU",
      "shots": [
        {
          "src": 7.0,
          "effect": "zoom_in"
        }
      ],
      "overlay": {
        "type": "badge",
        "text": "★ 4.8 SAO",
        "y": 560
      }
    },
    {
      "id": "intro",
      "trans": "whip",
      "speak": "Đây là quần âu The Carpenter, gấp một ly, form suông ống đứng.",
      "caption": "QUẦN ÂU THE CARPENTER",
      "shots": [
        {
          "src": 8.5,
          "effect": "zoom_in"
        }
      ],
      "overlay": {
        "type": "marker",
        "text": "THE CARPENTER",
        "y": 560
      }
    },
    {
      "id": "material",
      "trans": "blur",
      "speak": "Vải dày dặn, co dãn thoải mái, mặc cả ngày vẫn lịch lãm.",
      "caption": "VẢI DÀY, CO DÃN",
      "shots": [
        {
          "src": 7.0,
          "effect": "freeze",
          "at": 0.5,
          "note": {
            "text": "XEM KỸ CHỖ NÀY",
            "x": 540,
            "y": 700,
            "r": 170
          }
        }
      ]
    },
    {
      "id": "form",
      "trans": "slice",
      "speak": "Ống đứng lên form trẻ trung, đi làm hay đi chơi đều hợp.",
      "caption": "FORM SUÔNG ỐNG ĐỨNG",
      "shots": [
        {
          "src": 2.0,
          "effect": "zoom_in"
        }
      ]
    },
    {
      "id": "trust",
      "trans": "cut",
      "speak": "Bốn phẩy tám sao, đã bán bốn nghìn ba trăm năm mươi bốn chiếc, shop Star Shop uy tín.",
      "caption": "4.8 SAO, ĐÃ BÁN 4354",
      "shots": [
        {
          "src": 5.5,
          "effect": "static"
        }
      ],
      "overlay": {
        "type": "badge",
        "text": "ĐÃ BÁN 4354 CHIẾC",
        "y": 560
      }
    },
    {
      "id": "price",
      "trans": "flash",
      "speak": "Giá chỉ ba trăm bảy mươi tám nghìn, đang giảm hai mươi mốt phần trăm, khách mới còn được giảm thêm bốn mươi mốt nghìn.",
      "caption": "CHỈ 378K, GIẢM 21%",
      "shots": [
        {
          "src": 2.0,
          "effect": "zoom_in"
        }
      ],
      "overlay": {
        "type": "price",
        "price": "378K",
        "old": "480.000đ",
        "tag": "GIẢM 21%",
        "y": 660,
        "land": 1.33
      }
    },
    {
      "id": "cta",
      "trans": "cut",
      "speak": "Bấm giỏ hàng, chọn size ngay, không vừa được hoàn tiền.",
      "caption": "BẤM GIỎ HÀNG NGAY",
      "shots": [
        {
          "src": 5.5,
          "effect": "zoom_in"
        }
      ],
      "overlay": {
        "type": "badge",
        "text": "KHÔNG VỪA HOÀN TIỀN",
        "y": 560
      }
    }
  ],
  "tiktok_caption": "Caption đăng TikTok",
  "hashtags": [
    "#quanaunam",
    "#thecarpenter"
  ]
}
```

## (j) Lưu ý

- Ba bằng chứng phải ở ba câu khác nhau, không dồn hai badge vào một câu.
- Câu hook đã nói cả ba số thì các câu sau không nhắc lại số nữa, chỉ kể lý do.
- **Luật chung:** mỗi thủ pháp chỉ làm nhân vật chính một lần trong video; cú va đập toàn khung (crash + paparazzi + price-slam) tối đa 3 lần; sau thông tin quan trọng (giá, thương hiệu, con số) giữ yên tối thiểu 1 giây trước khi cắt.
- **Che mặt người nói:** cảnh nào có mặt người bán đang nói thì dùng `zoom` 1.3–1.4 và `focus` y = 0.9–1.0; cảnh cận sản phẩm lấy `src` ở đoạn không có mặt.
- **Số trong `speak`:** viết bằng chữ theo `playbook/huong-dan-doc-so.md` (4.8 → "bốn phẩy tám", 4.354 → "bốn nghìn ba trăm năm mươi bốn chiếc").
