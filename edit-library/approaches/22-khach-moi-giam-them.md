# 22. Khách mới giảm thêm

**Ý tưởng một câu:** Hook nhắm khách mới: giảm thêm 41 nghìn cho đơn đầu.

## (a) Tổng quan

- **Phong cách (style):** `nang-dong` (Năng động)
- **Năng lượng:** Trung bình cao
- **Kiểu hook:** ưu đãi khách mới ở hook
- **Bằng chứng chính:** Sao và lượt bán
- **Cách lộ giá:** Đập ở câu giá
- **Kiểu CTA:** Mũi tên + CTA

## (b) Hợp với / không hợp với

- **Hợp với:** Shop có ưu đãi khách mới thật, muốn kéo đơn đầu.
- **Không hợp với:** Không có ưu đãi khách mới.

## (c) Nhịp + năng lượng

- `gap_between_lines`: 0.1 giây; `tail`: 0.5 giây; `beat_snap`: bật.
- Nhạc: nang-dong.wav 128 BPM, volume 0.22.
- Diễn biến: Khách mới là đối tượng dễ chốt nhất nếu có thêm ưu đãi riêng. Hook gọi thẳng 'khách mới', câu giá nhắc lại 41 nghìn, CTA nhấn 'đơn đầu tiên'.

## (d) Cảnh quay + hiệu ứng theo từng câu

| Câu | Effect | Trans | Overlay |
|---|---|---|---|
| Hook | `zoom_in` ★ | `whip` | badge "KHÁCH MỚI -41K" |
| Giới thiệu | `crash` | `whip` | marker "THE CARPENTER" |
| Chất liệu | `zoom_in` | `blur` | — |
| Form/dáng | `jumpcut` | `slice` | — |
| Uy tín | `zoom_in` | `whip` | badge "★ 4.8 | ĐÃ BÁN 4354" |
| Giá | `zoom_in` ★ | `flash` | price |
| CTA | `zoom_in` | `cut` | cta+arrow |

- Dấu ★: câu mang dấu ấn của cách này (câu được chọn khác mẫu nền của style).
- `src` trong sketch dưới đây lấy theo clip quần âu gốc (cận sản phẩm 0–9,5s và 25–29,5s; người bán nói 10–19,5s và 30–37,9s): **phải kiểm lại trên sheet.jpg của clip thật** trước khi render.

## (e) Chuyển cảnh

- Dùng: `whip`, `flash`, `blur`.
- Luật: tối đa 4 loại chuyển cảnh/video; chênh lệch năng lượng lớn thì dùng `zoom`/`dissolve`, ngang nhau thì `whip`/`slice`.

## (f) Phụ đề + hook chữ

- Phụ đề: karaoke, nảy chữ (pop), tối đa 3 chữ/lần, highlight cam.
- Hook chữ: lead_zoom + flash, stagger 100ms; `hook_text`: "KHÁCH MỚI", "GIẢM THÊM", "41 NGHÌN".
- Chữ đọc được tối thiểu 84 px ở khung 1920 (phụ đề), hook chữ không đặt ở y < 250.

## (g) Overlay

- Các overlay dùng trong video: badge "KHÁCH MỚI -41K", badge "★ 4.8 | ĐÃ BÁN 4354", cta (+arrow), marker "THE CARPENTER", price.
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
    "KHÁCH MỚI",
    "GIẢM THÊM",
    "41 NGHÌN"
  ],
  "lines": [
    {
      "id": "hook",
      "trans": "whip",
      "speak": "Khách mới mua lần đầu còn được giảm thêm bốn mươi mốt nghìn nữa, tính ra hời thêm một bậc.",
      "caption": "KHÁCH MỚI GIẢM 41K",
      "shots": [
        {
          "src": 7.0,
          "effect": "zoom_in"
        }
      ],
      "overlay": {
        "type": "badge",
        "text": "KHÁCH MỚI -41K",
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
          "effect": "crash",
          "zoom": 1.35,
          "zoom_to": 1.6,
          "focus": [
            0.45,
            0.9
          ]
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

- Ưu đãi khách mới phải đúng info.txt, không tự bịa mức giảm.
- Nói rõ điều kiện nếu có (đơn đầu, áp mã), không nói chung chung gây hiểu lầm.
- **Luật chung:** mỗi thủ pháp chỉ làm nhân vật chính một lần trong video; cú va đập toàn khung (crash + paparazzi + price-slam) tối đa 3 lần; sau thông tin quan trọng (giá, thương hiệu, con số) giữ yên tối thiểu 1 giây trước khi cắt.
- **Che mặt người nói:** cảnh nào có mặt người bán đang nói thì dùng `zoom` 1.3–1.4 và `focus` y = 0.9–1.0; cảnh cận sản phẩm lấy `src` ở đoạn không có mặt.
- **Số trong `speak`:** viết bằng chữ theo `playbook/huong-dan-doc-so.md` (4.8 → "bốn phẩy tám", 4.354 → "bốn nghìn ba trăm năm mươi bốn chiếc").
