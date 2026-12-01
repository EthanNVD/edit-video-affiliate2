# 40. Máy tĩnh quan sát

**Ý tưởng một câu:** Không zoom, không crash: máy tĩnh toàn bộ, sản phẩm tự nói.

## (a) Tổng quan

- **Phong cách (style):** `review-that` (Review thật)
- **Năng lượng:** Thấp
- **Kiểu hook:** máy tĩnh toàn bộ
- **Bằng chứng chính:** Demo tĩnh
- **Cách lộ giá:** Hiện chậm, đứng yên
- **Kiểu CTA:** CTA thường

## (b) Hợp với / không hợp với

- **Hợp với:** Muốn cảm giác thật như camera giám sát/review không dàn dựng.
- **Không hợp với:** Sản phẩm cần năng lượng, cần đẩy.

## (c) Nhịp + năng lượng

- `gap_between_lines`: 0.3 giây; `tail`: 1.0 giây; `beat_snap`: bật.
- Nhạc: review.wav 100 BPM, volume 0.16.
- Diễn biến: Máy tĩnh là lựa chọn ngược dòng: không một cú zoom, chỉ có cắt cứng giữa các cảnh tĩnh. Cảm giác như đang xem review thật, không dàn dựng — và chính sự tĩnh đó tạo độ tin cậy.

## (d) Cảnh quay + hiệu ứng theo từng câu

| Câu | Effect | Trans | Overlay |
|---|---|---|---|
| Hook | `static` ★ | `cut` | — |
| Giới thiệu | `static` ★ | `cut` | marker "THE CARPENTER" |
| Chất liệu | `static` ★ | `cut` | — |
| Form/dáng | `static` ★ | `cut` | — |
| Uy tín | `static` ★ | `cut` | badge "★ 4.8 | ĐÃ BÁN 4354" |
| Giá | `static` ★ | `flash` | price |
| CTA | `static` ★ | `cut` | cta |

- Dấu ★: câu mang dấu ấn của cách này (câu được chọn khác mẫu nền của style).
- `src` trong sketch dưới đây lấy theo clip quần âu gốc (cận sản phẩm 0–9,5s và 25–29,5s; người bán nói 10–19,5s và 30–37,9s): **phải kiểm lại trên sheet.jpg của clip thật** trước khi render.

## (e) Chuyển cảnh

- Dùng: `cut`, `flash`.
- Luật: tối đa 4 loại chuyển cảnh/video; chênh lệch năng lượng lớn thì dùng `zoom`/`dissolve`, ngang nhau thì `whip`/`slice`.

## (f) Phụ đề + hook chữ

- Phụ đề: karaoke, không nảy chữ (pop off), highlight xanh teal.
- Hook chữ: không lead_zoom, không flash, stagger 180ms; `hook_text`: "KHÔNG ZOOM", "KHÔNG PHÓNG", "CHỈ THẬT".
- Chữ đọc được tối thiểu 84 px ở khung 1920 (phụ đề), hook chữ không đặt ở y < 250.

## (g) Overlay

- Các overlay dùng trong video: badge "★ 4.8 | ĐÃ BÁN 4354", cta, marker "THE CARPENTER", price.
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
    "KHÔNG ZOOM",
    "KHÔNG PHÓNG",
    "CHỈ THẬT"
  ],
  "lines": [
    {
      "id": "hook",
      "trans": "cut",
      "speak": "Quần âu mặc lên sang như hàng hiệu mà giá chưa tới bốn trăm nghìn, tin được không?",
      "caption": "SANG NHƯ HÀNG HIỆU, CHƯA TỚI 400K",
      "shots": [
        {
          "src": 7.0,
          "effect": "static"
        }
      ]
    },
    {
      "id": "intro",
      "trans": "cut",
      "speak": "Đây là quần âu The Carpenter, gấp một ly, form suông ống đứng.",
      "caption": "QUẦN ÂU THE CARPENTER",
      "shots": [
        {
          "src": 8.5,
          "effect": "static"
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
      "trans": "cut",
      "speak": "Vải dày dặn, co dãn thoải mái, mặc cả ngày vẫn lịch lãm.",
      "caption": "VẢI DÀY, CO DÃN",
      "shots": [
        {
          "src": 7.0,
          "effect": "static"
        }
      ]
    },
    {
      "id": "form",
      "trans": "cut",
      "speak": "Ống đứng lên form trẻ trung, đi làm hay đi chơi đều hợp.",
      "caption": "FORM SUÔNG ỐNG ĐỨNG",
      "shots": [
        {
          "src": 2.0,
          "effect": "static"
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
        "text": "★ 4.8 | ĐÃ BÁN 4354",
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
          "effect": "static"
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
          "effect": "static"
        }
      ],
      "overlay": {
        "type": "cta",
        "text": "BẤM GIỎ HÀNG\\NCHỌN SIZE NGAY",
        "x": 430,
        "y": 1420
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

- Máy tĩnh chỉ hiệu quả khi cảnh gốc đã đẹp và đủ thông tin; cảnh nhạt mà tĩnh sẽ buồn ngủ.
- Giọng đọc phải gánh nhịp vì hình không tạo nhịp — câu chữ cần chắc và ngắn.
- **Luật chung:** mỗi thủ pháp chỉ làm nhân vật chính một lần trong video; cú va đập toàn khung (crash + paparazzi + price-slam) tối đa 3 lần; sau thông tin quan trọng (giá, thương hiệu, con số) giữ yên tối thiểu 1 giây trước khi cắt.
- **Che mặt người nói:** cảnh nào có mặt người bán đang nói thì dùng `zoom` 1.3–1.4 và `focus` y = 0.9–1.0; cảnh cận sản phẩm lấy `src` ở đoạn không có mặt.
- **Số trong `speak`:** viết bằng chữ theo `playbook/huong-dan-doc-so.md` (4.8 → "bốn phẩy tám", 4.354 → "bốn nghìn ba trăm năm mươi bốn chiếc").
