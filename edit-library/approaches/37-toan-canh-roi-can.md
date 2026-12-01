# 37. Toàn cảnh rồi cận

**Ý tưởng một câu:** Mở bằng toàn cảnh rồi crash vào cận chi tiết, từ rộng tới hẹp.

## (a) Tổng quan

- **Phong cách (style):** `sang-trong` (Sang trọng)
- **Năng lượng:** Trung bình
- **Kiểu hook:** toàn cảnh rồi cận
- **Bằng chứng chính:** Demo toàn cảnh
- **Cách lộ giá:** Hiện chậm ở câu giá
- **Kiểu CTA:** CTA lặng

## (b) Hợp với / không hợp với

- **Hợp với:** Cần cho thấy bối cảnh trước (người mặc ở đâu, mặc với gì).
- **Không hợp với:** Clip gốc chỉ có cận cảnh, không có toàn cảnh.

## (c) Nhịp + năng lượng

- `gap_between_lines`: 0.45 giây; `tail`: 1.2 giây; `beat_snap`: tắt.
- Nhạc: sang-trong.wav 82 BPM, volume 0.14.
- Diễn biến: Đi từ rộng vào hẹp: toàn cảnh người mặc, rồi crash vào đường may và mác. Người xem hiểu bối cảnh trước, rồi mới bị kéo vào chi tiết đắt giá.

## (d) Cảnh quay + hiệu ứng theo từng câu

| Câu | Effect | Trans | Overlay |
|---|---|---|---|
| Hook | `zoom_out` ★ | `dissolve` | — |
| Giới thiệu | `zoom_in` | `dissolve` | marker "THE CARPENTER" |
| Chất liệu | `crash` ★ | `dissolve` | — |
| Form/dáng | `zoom_out` | `dissolve` | — |
| Uy tín | `zoom_in` | `dissolve` | badge "★ 4.8 | ĐÃ BÁN 4354" |
| Giá | `zoom_in` | `dissolve` | price |
| CTA | `zoom_in` | `dissolve` | cta |

- Dấu ★: câu mang dấu ấn của cách này (câu được chọn khác mẫu nền của style).
- `src` trong sketch dưới đây lấy theo clip quần âu gốc (cận sản phẩm 0–9,5s và 25–29,5s; người bán nói 10–19,5s và 30–37,9s): **phải kiểm lại trên sheet.jpg của clip thật** trước khi render.

## (e) Chuyển cảnh

- Dùng: `dissolve`, `zoom`, `leak`.
- Luật: tối đa 4 loại chuyển cảnh/video; chênh lệch năng lượng lớn thì dùng `zoom`/`dissolve`, ngang nhau thì `whip`/`slice`.

## (f) Phụ đề + hook chữ

- Phụ đề: trơn (plain), không karaoke, không nảy chữ, highlight vàng gold.
- Hook chữ: không lead_zoom, không flash, stagger 220ms; `hook_text`: "NHÌN TOÀN CẢNH", "RỒI NHÌN", "CHI TIẾT NÀY".
- Chữ đọc được tối thiểu 84 px ở khung 1920 (phụ đề), hook chữ không đặt ở y < 250.

## (g) Overlay

- Các overlay dùng trong video: badge "★ 4.8 | ĐÃ BÁN 4354", cta, marker "THE CARPENTER", price.
- Mỗi câu tối đa một overlay. Marker tối đa 2 lần/video, price-slam tối đa 1 lần/video.

## (h) Nhạc + màu (grade)

- Nhạc: sang-trong.wav 82 BPM, volume 0.14.
- Grade: `eq=contrast 1.03, saturation 0.92, brightness 0.02` (lấy từ style `sang-trong`).
- Loudness: -14 LUFS.

## (i) Sketch script.json tối thiểu

```json
{
  "product": "Quần âu nam The Carpenter",
  "source": "dau-vao/Quần âu nam The Carpenter/quan-au-the-carpenter.mp4",
  "style": "sang-trong",
  "voice": {
    "engine": "clonevoice",
    "voice": "Quốc Bảo",
    "speed": 1.2,
    "steps": 16
  },
  "hook_text": [
    "NHÌN TOÀN CẢNH",
    "RỒI NHÌN",
    "CHI TIẾT NÀY"
  ],
  "lines": [
    {
      "id": "hook",
      "trans": "dissolve",
      "speak": "Quần âu mặc lên sang như hàng hiệu mà giá chưa tới bốn trăm nghìn, tin được không?",
      "caption": "SANG NHƯ HÀNG HIỆU, CHƯA TỚI 400K",
      "shots": [
        {
          "src": 7.0,
          "effect": "zoom_out"
        }
      ]
    },
    {
      "id": "intro",
      "trans": "dissolve",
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
      "trans": "dissolve",
      "speak": "Vải dày dặn, co dãn thoải mái, mặc cả ngày vẫn lịch lãm.",
      "caption": "VẢI DÀY, CO DÃN",
      "shots": [
        {
          "src": 7.0,
          "effect": "crash",
          "zoom": 1.35,
          "zoom_to": 1.6,
          "focus": [
            0.45,
            0.9
          ]
        }
      ]
    },
    {
      "id": "form",
      "trans": "dissolve",
      "speak": "Ống đứng lên form trẻ trung, đi làm hay đi chơi đều hợp.",
      "caption": "FORM SUÔNG ỐNG ĐỨNG",
      "shots": [
        {
          "src": 2.0,
          "effect": "zoom_out"
        }
      ]
    },
    {
      "id": "trust",
      "trans": "dissolve",
      "speak": "Bốn phẩy tám sao, đã bán bốn nghìn ba trăm năm mươi bốn chiếc, shop Star Shop uy tín.",
      "caption": "4.8 SAO, ĐÃ BÁN 4354",
      "shots": [
        {
          "src": 5.5,
          "effect": "zoom_in"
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
      "trans": "dissolve",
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
      "trans": "dissolve",
      "speak": "Bấm giỏ hàng, chọn size ngay, không vừa được hoàn tiền.",
      "caption": "BẤM GIỎ HÀNG NGAY",
      "shots": [
        {
          "src": 5.5,
          "effect": "zoom_in"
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

- Crash thứ hai ở câu chất liệu là lần crash thứ 2, không crash thêm lần nào nữa.
- Toàn cảnh mở đầu phải có người mặc đầy đủ, không phải toàn cảnh quần treo.
- **Luật chung:** mỗi thủ pháp chỉ làm nhân vật chính một lần trong video; cú va đập toàn khung (crash + paparazzi + price-slam) tối đa 3 lần; sau thông tin quan trọng (giá, thương hiệu, con số) giữ yên tối thiểu 1 giây trước khi cắt.
- **Che mặt người nói:** cảnh nào có mặt người bán đang nói thì dùng `zoom` 1.3–1.4 và `focus` y = 0.9–1.0; cảnh cận sản phẩm lấy `src` ở đoạn không có mặt.
- **Số trong `speak`:** viết bằng chữ theo `playbook/huong-dan-doc-so.md` (4.8 → "bốn phẩy tám", 4.354 → "bốn nghìn ba trăm năm mươi bốn chiếc").
