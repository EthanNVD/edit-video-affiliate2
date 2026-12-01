# 04. Đếm ngược 3-2-1

**Ý tưởng một câu:** Hook đếm ngược ba hai một rồi giá đập xuống đúng nhịp cuối.

## (a) Tổng quan

- **Phong cách (style):** `nang-dong` (Năng động)
- **Năng lượng:** Cao
- **Kiểu hook:** đếm ngược rồi đập giá
- **Bằng chứng chính:** Không dùng bằng chứng số ở hook
- **Cách lộ giá:** Đập ngay sau đếm ngược
- **Kiểu CTA:** Đếm ngược + CTA

## (b) Hợp với / không hợp với

- **Hợp với:** Sale ngắn hạn, flash sale, hàng sắp hết.
- **Không hợp với:** Hàng cao cấp, video cần điềm đạm.

## (c) Nhịp + năng lượng

- `gap_between_lines`: 0.1 giây; `tail`: 0.5 giây; `beat_snap`: bật.
- Nhạc: nang-dong.wav 128 BPM, volume 0.22.
- Diễn biến: Hook_text ba dòng đếm ngược, giọng đọc đếm theo, đúng nhịp cuối thì giá đập xuống kèm chớp. Tạo cảm giác 'sắp hết giờ' ngay từ giây đầu, hợp với sale có thời hạn.

## (d) Cảnh quay + hiệu ứng theo từng câu

| Câu | Effect | Trans | Overlay |
|---|---|---|---|
| Hook | `crash` ★ | `zoom` | — |
| Giới thiệu | `zoom_in` ★ | `whip` | marker "THE CARPENTER" |
| Chất liệu | `zoom_in` | `blur` | — |
| Form/dáng | `jumpcut` | `slice` | — |
| Uy tín | `zoom_in` | `whip` | badge "★ 4.8 | ĐÃ BÁN 4354" |
| Giá | `paparazzi` ★ | `flash` | price |
| CTA | `zoom_in` | `cut` | cta+arrow |

- Dấu ★: câu mang dấu ấn của cách này (câu được chọn khác mẫu nền của style).
- `src` trong sketch dưới đây lấy theo clip quần âu gốc (cận sản phẩm 0–9,5s và 25–29,5s; người bán nói 10–19,5s và 30–37,9s): **phải kiểm lại trên sheet.jpg của clip thật** trước khi render.

## (e) Chuyển cảnh

- Dùng: `zoom`, `flash`, `whip`.
- Luật: tối đa 4 loại chuyển cảnh/video; chênh lệch năng lượng lớn thì dùng `zoom`/`dissolve`, ngang nhau thì `whip`/`slice`.

## (f) Phụ đề + hook chữ

- Phụ đề: karaoke, nảy chữ (pop), tối đa 3 chữ/lần, highlight cam.
- Hook chữ: lead_zoom + flash, stagger 100ms; `hook_text`: "CHỈ CÒN", "3 GIÂY", "XEM GIÁ".
- Chữ đọc được tối thiểu 84 px ở khung 1920 (phụ đề), hook chữ không đặt ở y < 250.

## (g) Overlay

- Các overlay dùng trong video: badge "★ 4.8 | ĐÃ BÁN 4354", cta (+arrow), marker "THE CARPENTER", price.
- Mỗi câu tối đa một overlay. Marker tối đa 2 lần/video, price-slam tối đa 1 lần/video.

## (h) Nhạc + màu (grade)

- Nhạc: nang-dong.wav 128 BPM, volume 0.22.
- Grade: `eq=contrast 1.08, saturation 1.25, brightness 0.01` (lấy từ style `nang-dong`).
- Loudness: -14 LUFS.

## (i) Sketch script.json tối thiểu

```json
{
  "product": "Quần âu nam The Carpenter",
  "source": "dau-vao/Quần âu nam The Carpenter/quan-au-the-carpenter.mp4",
  "style": "nang-dong",
  "voice": {
    "engine": "clonevoice",
    "voice": "Quốc Bảo",
    "speed": 1.2,
    "steps": 16
  },
  "hook_text": [
    "CHỈ CÒN",
    "3 GIÂY",
    "XEM GIÁ"
  ],
  "lines": [
    {
      "id": "hook",
      "trans": "zoom",
      "speak": "Ba, hai, một, giá này thì không thể tin được, quần âu sang như hàng hiệu mà chưa tới bốn trăm nghìn.",
      "caption": "3 - 2 - 1, GIÁ SỐC",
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
          "effect": "zoom_in"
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
          "effect": "jumpcut"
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

- Đếm ngược chỉ dùng ở hook, không đếm lại ở giữa video.
- Giá đập phải rơi đúng nhịp cuối của đếm ngược, lệch 1 khung là mất lực.
- **Luật chung:** mỗi thủ pháp chỉ làm nhân vật chính một lần trong video; cú va đập toàn khung (crash + paparazzi + price-slam) tối đa 3 lần; sau thông tin quan trọng (giá, thương hiệu, con số) giữ yên tối thiểu 1 giây trước khi cắt.
- **Che mặt người nói:** cảnh nào có mặt người bán đang nói thì dùng `zoom` 1.3–1.4 và `focus` y = 0.9–1.0; cảnh cận sản phẩm lấy `src` ở đoạn không có mặt.
- **Số trong `speak`:** viết bằng chữ theo `playbook/huong-dan-doc-so.md` (4.8 → "bốn phẩy tám", 4.354 → "bốn nghìn ba trăm năm mươi bốn chiếc").
