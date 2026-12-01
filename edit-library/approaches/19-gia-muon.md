# 19. Giá muộn

**Ý tưởng một câu:** Không nhắc giá tới tận câu giá: hook, chất liệu, uy tín đi trước, giá là phần thưởng cuối.

## (a) Tổng quan

- **Phong cách (style):** `chot-don` (Chốt đơn)
- **Năng lượng:** Trung bình cao
- **Kiểu hook:** không nhắc giá tới câu giá
- **Bằng chứng chính:** Sao và lượt bán
- **Cách lộ giá:** Đập ở câu giá
- **Kiểu CTA:** Mũi tên + CTA

## (b) Hợp với / không hợp với

- **Hợp với:** Hàng tốt nhưng giá không phải rẻ nhất, cần thuyết phục trước.
- **Không hợp với:** Hàng giảm sâu, giá là lý do mua chính.

## (c) Nhịp + năng lượng

- `gap_between_lines`: 0.2 giây; `tail`: 0.8 giây; `beat_snap`: bật.
- Nhạc: upbeat.wav 118 BPM, volume 0.20.
- Diễn biến: Giữ giá lại tới cuối để người xem đánh giá sản phẩm bằng chất lượng trước. Hook không nhắc giá, các câu giữa nói vải, form, đánh giá; tới câu giá thì đập xuống, cảm giác 'đáng hơn tưởng tượng'.

## (d) Cảnh quay + hiệu ứng theo từng câu

| Câu | Effect | Trans | Overlay |
|---|---|---|---|
| Hook | `crash` | `zoom` | — |
| Giới thiệu | `zoom_in` | `whip` | marker "THE CARPENTER" |
| Chất liệu | `freeze` | `blur` | — |
| Form/dáng | `zoom_in` | `slice` | — |
| Uy tín | `zoom_in` | `whip` | badge "★ 4.8 | ĐÃ BÁN 4354" |
| Giá | `paparazzi` ★ | `flash` | price |
| CTA | `zoom_in` | `cut` | cta+arrow |

- Dấu ★: câu mang dấu ấn của cách này (câu được chọn khác mẫu nền của style).
- `src` trong sketch dưới đây lấy theo clip quần âu gốc (cận sản phẩm 0–9,5s và 25–29,5s; người bán nói 10–19,5s và 30–37,9s): **phải kiểm lại trên sheet.jpg của clip thật** trước khi render.

## (e) Chuyển cảnh

- Dùng: `whip`, `blur`, `flash`, `zoom`.
- Luật: tối đa 4 loại chuyển cảnh/video; chênh lệch năng lượng lớn thì dùng `zoom`/`dissolve`, ngang nhau thì `whip`/`slice`.

## (f) Phụ đề + hook chữ

- Phụ đề: karaoke, nảy chữ (pop), tối đa 4 chữ/lần, highlight vàng.
- Hook chữ: lead_zoom + flash, stagger 140ms; `hook_text`: "ĐẸP THẾ NÀY", "GIÁ BAO NHIÊU?", "ĐOÁN ĐI".
- Chữ đọc được tối thiểu 84 px ở khung 1920 (phụ đề), hook chữ không đặt ở y < 250.

## (g) Overlay

- Các overlay dùng trong video: badge "★ 4.8 | ĐÃ BÁN 4354", cta (+arrow), marker "THE CARPENTER", price.
- Mỗi câu tối đa một overlay. Marker tối đa 2 lần/video, price-slam tối đa 1 lần/video.

## (h) Nhạc + màu (grade)

- Nhạc: upbeat.wav 118 BPM, volume 0.20.
- Grade: `eq=contrast 1.06, saturation 1.15, brightness 0.01` (lấy từ style `chot-don`).
- Loudness: -14 LUFS.

## (i) Sketch script.json tối thiểu

```json
{
  "product": "Quần âu nam The Carpenter",
  "source": "dau-vao/Quần âu nam The Carpenter/quan-au-the-carpenter.mp4",
  "style": "chot-don",
  "voice": {
    "engine": "clonevoice",
    "voice": "Quốc Bảo",
    "speed": 1.2,
    "steps": 16
  },
  "hook_text": [
    "ĐẸP THẾ NÀY",
    "GIÁ BAO NHIÊU?",
    "ĐOÁN ĐI"
  ],
  "lines": [
    {
      "id": "hook",
      "trans": "zoom",
      "speak": "Nhìn form này, nhìn vải này, đoán thử xem chiếc quần này giá bao nhiêu?",
      "caption": "ĐOÁN GIÁ ĐI",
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
      "trans": "whip",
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
      "trans": "flash",
      "speak": "Giá chỉ ba trăm bảy mươi tám nghìn, đang giảm hai mươi mốt phần trăm, khách mới còn được giảm thêm bốn mươi mốt nghìn.",
      "caption": "CHỈ 378K, GIẢM 21%",
      "shots": [
        {
          "src": 2.0,
          "effect": "paparazzi",
          "levels": [
            1.15,
            1.45,
            1.8
          ],
          "focus": [
            0.54,
            0.72
          ]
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
        "type": "cta",
        "text": "BẤM GIỎ HÀNG\\NCHỌN SIZE NGAY",
        "x": 430,
        "y": 1420,
        "arrow": [
          100,
          1470
        ]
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

- Hook và các câu giữa tuyệt đối không nhắc số tiền, kể cả 'rẻ' hay 'chưa tới 400K'.
- Câu giá phải đập mạnh vì cả video dồn vào đó, dùng paparazzi + price-slam cùng lúc.
- **Luật chung:** mỗi thủ pháp chỉ làm nhân vật chính một lần trong video; cú va đập toàn khung (crash + paparazzi + price-slam) tối đa 3 lần; sau thông tin quan trọng (giá, thương hiệu, con số) giữ yên tối thiểu 1 giây trước khi cắt.
- **Che mặt người nói:** cảnh nào có mặt người bán đang nói thì dùng `zoom` 1.3–1.4 và `focus` y = 0.9–1.0; cảnh cận sản phẩm lấy `src` ở đoạn không có mặt.
- **Số trong `speak`:** viết bằng chữ theo `playbook/huong-dan-doc-so.md` (4.8 → "bốn phẩy tám", 4.354 → "bốn nghìn ba trăm năm mươi bốn chiếc").
