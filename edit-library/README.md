# Thư viện cách edit — 54 cách dựng video affiliate TikTok

Mỗi cách là một **cách dựng hoàn chỉnh** cho một video 30 giây: hook, nhịp, phụ đề,
bằng chứng, cách lộ giá, CTA, nhạc và màu — tất cả đều chạy được bằng pipeline hiện tại
(`tools/render.py` + `styles/*.json` + `recipes/*.md`), không cần thêm code.

## Mục lục — 54 cách

| # | Cách | Ý tưởng một câu | Năng lượng | Hợp với | Style |
|---|---|---|---|---|---|
| 01 | [Crash vào mác](approaches/01-crash-vao-mac.md) | Hook crash-zoom thẳng vào mác thương hiệu, 6 khung chạm đích rung nhẹ. | Cao | Quần áo có logo/mác đẹp, phụ kiện da, giày | `chot-don` |
| 02 | [Paparazzi mở đầu](approaches/02-paparazzi-mo-dau.md) | Mở video bằng 3 chớp trắng liên thanh như máy ảnh, mỗi chớp một cỡ khung. | Cao | Sản phẩm ra mắt, hàng hot, cần cảm giác sự kiện | `chot-don` |
| 03 | [Jump-cut ba nấc](approaches/03-jumpcut-ba-nhat.md) | Hook nhảy cứng 3 nấc phóng to cùng một khung hình, nhịp bùm bùm bùm. | Cao | Hàng trẻ, trend, áo phông, phụ kiện streetwear | `nang-dong` |
| 04 | [Đếm ngược 3-2-1](approaches/04-dem-nguoc-ba-hai-mot.md) | Hook đếm ngược ba hai một rồi giá đập xuống đúng nhịp cuối. | Cao | Sale ngắn hạn, flash sale, hàng sắp hết | `nang-dong` |
| 05 | [Câu hỏi sốc](approaches/05-cau-hoi-soc.md) | Hook là một câu hỏi gây sốc, crash-zoom vào mặt sản phẩm ngay sau dấu hỏi. | Cao | Sản phẩm có điểm khác biệt rõ, giá rẻ bất ngờ | `chot-don` |
| 06 | [Giá đập ngay câu đầu](approaches/06-gia-dap-ngay-cau-dau.md) | Giá đập xuống ngay ở hook, không chờ tới câu giá. | Cao | Hàng giảm sâu, giá là lý do mua lớn nhất | `nang-dong` |
| 07 | [Sao mở đầu](approaches/07-sao-mo-dau.md) | Badge 4,8 sao xuất hiện ngay câu đầu, cả video chứng minh vì sao được 4,8 sao. | Trung bình | Shop có đánh giá cao, hàng đã bán nhiều | `review-that` |
| 08 | [Lượt bán mở đầu](approaches/08-luot-ban-mo-dau.md) | Badge lượt bán 4.354 chiếc mở đầu, cả video trả lời 'vì sao bán chạy'. | Trung bình | Hàng bán chạy thật, số lượt bán ấn tượng | `review-that` |
| 09 | [Trích dẫn khách](approaches/09-trich-dan-khach.md) | Marker trích một câu khen thật của khách làm hook, cả video chứng minh câu khen đó. | Trung bình | Shop có đánh giá chữ hay, sản phẩm được khen cụ thể | `review-that` |
| 10 | [So sánh cũ mới](approaches/10-so-sanh-cu-moi.md) | Đặt hàng hiệu đắt tiền cạnh sản phẩm rồi so: giống form, khác giá. | Trung bình cao | Hàng 'hao hao hàng hiệu', giá rẻ hơn nhiều | `review-that` |
| 11 | [Bảo hành mở đầu](approaches/11-bao-hanh-mo-dau.md) | Mở bằng cam kết hoàn tiền, cả video chứng minh shop dám bảo hành vì hàng tốt. | Trung bình | Shop có chính sách hoàn tiền/đổi trả thật | `review-that` |
| 12 | [Con số khủng](approaches/12-con-so-khung.md) | Một con số duy nhất phóng to làm chủ đạo: 4.354 chiếc đã bán. | Trung bình cao | Hàng có một con số thật ấn tượng (lượt bán, sao, % giảm) | `chot-don` |
| 13 | [Chậm chất liệu](approaches/13-cham-chat-lieu.md) | Cả video chậm lại ở chất liệu: freeze khoanh vải, zoom chậm để mắt kịp sờ. | Thấp | Vải đẹp, chất liệu là điểm bán chính | `sang-trong` |
| 14 | [Cận cảnh đường may](approaches/14-can-canh-duong-may.md) | Mở bằng cận đường may và mác, chứng minh hàng kỹ bằng chi tiết nhỏ. | Thấp | Hàng may kỹ, đường may/mác là bằng chứng chất lượng | `sang-trong` |
| 15 | [Mặc thử trước sau](approaches/15-mac-thu-truoc-sau.md) | Trước sau khi mặc: quần thường so với quần này lên form khác hẳn. | Trung bình | Quần áo mặc lên người mới thấy khác biệt | `sang-trong` |
| 16 | [Mở hộp unboxing](approaches/16-mo-hop-unboxing.md) | Mở gói hàng thật, lấy quần ra, trải ra xem: cảm giác nhận hàng thật. | Trung bình | Shop gói hàng đẹp, khách thích cảm giác khui hộp | `review-that` |
| 17 | [Kể chuyện người mặc](approaches/17-ke-chuyen-nguoi-mac.md) | Kể một ngày của người mặc: đi làm, đi chơi, vẫn lịch lãm. | Trung bình | Quần áo đa dụng, mặc được nhiều dịp | `sang-trong` |
| 18 | [Hình trước tiếng sau](approaches/18-hinh-truoc-tieng-sau.md) | Hook chỉ có hình và 2 chữ, giọng đọc vào sau 2 giây. | Thấp | Sản phẩm đẹp nhìn là hiểu, cần cảm giác điện ảnh | `sang-trong` |
| 19 | [Giá muộn](approaches/19-gia-muon.md) | Không nhắc giá tới tận câu giá: hook, chất liệu, uy tín đi trước, giá là phần thưởng cuối. | Trung bình cao | Hàng tốt nhưng giá không phải rẻ nhất, cần thuyết phục trước | `chot-don` |
| 20 | [Neo giá rồi hạ](approaches/20-neo-gia-roi-ha.md) | Giá gốc 480 nghìn hiện to làm neo, rồi giá mới 378 nghìn đập xuống. | Cao | Có giá gốc cao hơn rõ rệt, % giảm thật | `chot-don` |
| 21 | [Tiết kiệm mở đầu](approaches/21-tiet-kiem-mo-dau.md) | Hook nói số tiền tiết kiệm được: 'tiết kiệm 102 nghìn'. | Cao | Mức giảm tuyệt đối lớn, khách nhạy cảm với số tiền tiết kiệm | `nang-dong` |
| 22 | [Khách mới giảm thêm](approaches/22-khach-moi-giam-them.md) | Hook nhắm khách mới: giảm thêm 41 nghìn cho đơn đầu. | Trung bình cao | Shop có ưu đãi khách mới thật, muốn kéo đơn đầu | `nang-dong` |
| 23 | [Rẻ như hàng hiệu](approaches/23-re-nhu-hang-hieu.md) | So giá với hàng hiệu: form giống, giá bằng một phần nhỏ. | Trung bình | Hàng có form giống hàng hiệu, giá thấp hơn nhiều | `sang-trong` |
| 24 | [Giá vang lại cuối](approaches/24-gia-vang-lai-cuoi.md) | Giá xuất hiện ở câu giá rồi vang lại một lần nữa ở CTA. | Trung bình cao | Giá là điểm nhớ chính, muốn khách nhớ giá khi bấm giỏ | `chot-don` |
| 25 | [Cắt theo phách](approaches/25-cat-theo-phach.md) | Mọi cú cắt rơi đúng phách trống 128 BPM, video như nhảy theo nhạc. | Cao | Nhạc mạnh, hàng trẻ, cần cảm giác dồn dập | `nang-dong` |
| 26 | [Chậm đung đưa](approaches/26-cham-dung-dung.md) | Nhịp chậm 82 BPM, mỗi câu giữ lâu, khoảng thở dài giữa các câu. | Thấp | Hàng cao cấp, khách lớn tuổi, cần cảm giác thư thả | `sang-trong` |
| 27 | [Ngắt nhịp giữa](approaches/27-ngat-nhip-giua.md) | Đang kể đều thì jump-cut 3 nấc ngắt nhịp ở giữa video, kéo chú ý trở lại. | Cao | Video dài, sợ người xem rời ở giữa | `chot-don` |
| 28 | [Tốc độ tăng dần](approaches/28-toc-do-tang-dan.md) | Nửa đầu chậm rãi, nửa sau tăng tốc dần tới cao trào ở câu giá. | Trung bình cao | Hàng cần kể chuyện trước rồi mới chốt, sale có cao trào | `chot-don` |
| 29 | [Khoảng thở sau uy tín](approaches/29-khoang-tho-sau-uy-tin.md) | Sau câu uy tín giữ yên 1 giây cho con số ngấm, rồi mới vào giá. | Thấp | Số liệu uy tín mạnh (sao cao, bán nhiều), cần người xem ghi nhớ | `sang-trong` |
| 30 | [Cắt cứng xuyên suốt](approaches/30-cat-cung-xuyen-suot.md) | Không dùng chuyển cảnh mềm nào: mọi cú cắt đều là cắt cứng đúng phách. | Cao | Hàng trẻ, phong cách thô, trực diện | `nang-dong` |
| 31 | [Chữ to mở đầu](approaches/31-chu-to-mo-dau.md) | Hook_text 3 dòng chữ to phóng vào, dòng cuối tô vàng, lead_zoom. | Cao | Muốn nhấn thông điệp bằng chữ, sản phẩm có câu slogan ngắn | `chot-don` |
| 32 | [Chữ hiện từng dòng](approaches/32-chu-hien-tung-dong.md) | Hook_text hiện từng dòng lệch nhau (stagger), như đang gõ từng câu. | Trung bình cao | Muốn hook chữ mà không quá ồn ào | `chot-don` |
| 33 | [Từ khóa phóng to](approaches/33-tu-khoa-phong-to.md) | Từ khóa trong phụ đề karaoke phóng 115% khi giọng đọc tới, mắt bị kéo vào từ đó. | Trung bình cao | Có 2-3 từ khóa muốn nhấn (giá, form, vải) | `chot-don` |
| 34 | [Gạch chân thương hiệu](approaches/34-gach-chan-thuong-hieu.md) | Marker bút dạ gạch chân tên thương hiệu hai lần: hook và câu giới thiệu. | Trung bình | Muốn khách nhớ tên thương hiệu, thương hiệu là điểm bán | `review-that` |
| 35 | [Bảng giá tĩnh](approaches/35-bang-gia-tinh.md) | Giá hiện ra và đứng yên lâu như bảng giá treo tường, không đập, không chớp. | Trung bình | Khách cần nhìn rõ giá, giá không cần sốc | `review-that` |
| 36 | [Phụ đề trơn chậm](approaches/36-phu-de-tron-cham.md) | Phụ đề trơn không karaoke, hiện cả câu, đọc như xem phim. | Thấp | Hàng cao cấp, khách lớn tuổi, người xem thích đọc cả câu | `sang-trong` |
| 37 | [Toàn cảnh rồi cận](approaches/37-toan-canh-roi-can.md) | Mở bằng toàn cảnh rồi crash vào cận chi tiết, từ rộng tới hẹp. | Trung bình | Cần cho thấy bối cảnh trước (người mặc ở đâu, mặc với gì) | `sang-trong` |
| 38 | [Cận cảnh mở đầu](approaches/38-can-canh-mo-dau.md) | Mở bằng cận mác/vải, không cho thấy toàn cảnh cho tới câu giới thiệu. | Thấp | Chi tiết đẹp, muốn tạo tò mò 'đây là cái gì' | `sang-trong` |
| 39 | [Lia máy liên tục](approaches/39-lia-may-lien-tuc.md) | Mọi chuyển cảnh đều là whip lia ngang, video chạy như đang lia máy theo sản phẩm. | Cao | Nhiều góc quay khác nhau của cùng sản phẩm, cần nối nhanh | `nang-dong` |
| 40 | [Máy tĩnh quan sát](approaches/40-may-tinh-quan-sat.md) | Không zoom, không crash: máy tĩnh toàn bộ, sản phẩm tự nói. | Thấp | Muốn cảm giác thật như camera giám sát/review không dàn dựng | `review-that` |
| 41 | [Zoom chậm xuyên suốt](approaches/41-zoom-cham-xuyen-suot.md) | Mọi câu đều zoom_in chậm đều, như đang tiến lại gần sản phẩm suốt video. | Thấp | Hàng sang, muốn cảm giác tiến lại gần, thân mật dần | `sang-trong` |
| 42 | [Đổi góc liên tục](approaches/42-doi-goc-lien-tuc.md) | Mỗi câu một góc quay khác, slice nối các góc như đang đi vòng quanh sản phẩm. | Trung bình cao | Clip gốc có nhiều góc quay khác nhau | `chot-don` |
| 43 | [Mũi tên giỏ hàng](approaches/43-mui-ten-gio-hang.md) | CTA có mũi tên vàng nhấp nháy chỉ thẳng vào giỏ hàng, không thể bỏ qua. | Cao | Mọi sản phẩm bán trên TikTok Shop | `chot-don` |
| 44 | [Đếm ngược hết sale](approaches/44-dem-nguoc-het-sale.md) | CTA đếm ngược: sale sắp hết, bấm ngay kẻo lỡ. | Cao | Sale có thời hạn thật, hàng sắp hết | `nang-dong` |
| 45 | [Kết bằng hoàn tiền](approaches/45-ket-bang-hoan-tien.md) | Câu cuối không hô mua mà nhắc cam kết: không vừa được hoàn tiền. | Trung bình | Khách còn lưỡng lự về size và chất lượng | `review-that` |
| 46 | [Kết lặng](approaches/46-ket-lang.md) | Kết thúc lặng: nhạc nhỏ dần, tail dài, màn hình dừng ở sản phẩm. | Thấp | Hàng cao cấp, muốn kết thúc như một thước phim | `sang-trong` |
| 47 | [Lặp lại thương hiệu](approaches/47-lap-lai-thuong-hieu.md) | Kết thúc nhắc lại tên thương hiệu bằng marker, khách nhớ tên shop khi bấm. | Trung bình | Muốn khách nhớ tên shop để quay lại mua lần sau | `chot-don` |
| 48 | [Kết bằng câu hỏi](approaches/48-ket-bang-cau-hoi.md) | Câu cuối là câu hỏi: 'Còn chần chừ gì nữa?' — người xem tự trả lời bằng cú bấm. | Trung bình | Khách đã xem hết video, chỉ cần một cú hích cuối | `review-that` |
| 49 | [Đảo thứ tự](approaches/49-dao-thu-tu.md) | Đảo ngược kịch bản: giá trước, chất liệu sau, giới thiệu cuối cùng. | Trung bình cao | Muốn phá khuôn 7 câu quen thuộc, khách đã xem nhiều video cùng mẫu | `chot-don` |
| 50 | [Một cảnh một ý](approaches/50-mot-canh-mot-y.md) | Mỗi câu đúng một cảnh tĩnh, không hiệu ứng thừa: tối giản tuyệt đối. | Thấp | Muốn phong cách tối giản, tin vào nội dung hơn hiệu ứng | `review-that` |
| 51 | [Nửa đầu chậm nửa sau nhanh](approaches/51-nua-dau-cham-nua-sau-nhanh.md) | Nửa đầu sang trọng chậm rãi, nửa sau chốt đơn dồn dập. | Trung bình cao | Hàng vừa sang vừa cần chốt nhanh, muốn cả hai cảm giác | `chot-don` |
| 52 | [Mở đầu bằng lời khen](approaches/52-mo-dau-bang-loi-khen.md) | Hook là một lời khen thẳng: 'Đẹp quá, nhìn phát mê luôn.' | Trung bình cao | Sản phẩm đẹp bắt mắt, khen là thật lòng | `chot-don` |
| 53 | [Không giá đến cuối](approaches/53-khong-gia-den-cuoi.md) | Không một con số giá nào tới tận CTA: cả video chỉ nói về đẹp và tốt. | Trung bình | Hàng sang, muốn khách yêu sản phẩm trước khi biết giá | `sang-trong` |
| 54 | [Tất cả bằng chứng](approaches/54-tat-ca-bang-chung.md) | Dồn mọi bằng chứng vào một video: sao, lượt bán, hoàn tiền cùng xuất hiện. | Trung bình | Shop có đủ cả sao cao, bán nhiều, bảo hành tốt | `review-that` |

## Cách chọn

1. **Chọn theo mood sản phẩm, không chọn theo thói quen.** Hàng sang thì nhóm chậm
   (sang-trọng); hàng trẻ/trend thì nhóm nhanh (nang-dong); cần tin cậy thì nhóm
   review-that; cần chốt nhanh thì chot-don.
2. **Xoay vòng, không lặp.** Không dùng cùng một cách cho 2 video liên tiếp của cùng
   một shop hay cùng một dòng sản phẩm. Đi hết một vòng 9 nhóm rồi mới quay lại.
3. **Một video chỉ có một thủ pháp chính.** Mỗi cách đã chọn sẵn thủ pháp chủ đạo
   (ghi ở mục (d) trong file của cách đó); các câu còn lại làm nền, không tranh vai chính.
4. **Đổi cả nhạc và màu, không chỉ đổi hiệu ứng.** Mỗi cách gắn với một style file
   (nhạc + phụ đề + grade khác nhau), nên đổi cách là đổi luôn cảm giác tổng thể.

## Mỗi cách ánh xạ vào script.json + style như thế nào

| Thành phần trong file cách | Ghi vào đâu |
|---|---|
| `style` | `"style": "<tên>"` trong `script.json` (4 file trong `styles/`) |
| Nhịp (gap/tail/beat_snap) | Lấy từ file style đó, không ghi riêng trong script |
| Effect + trans từng câu | `shots[].effect` và `trans` ở cấp câu trong `script.json` |
| Overlay từng câu | `overlay` ở cấp câu (`marker` / `price` / `badge` / `cta`) |
| Phụ đề + hook chữ | Lấy từ file style (`caption.mode`, `hook.lead_zoom`, `hook_text`) |
| Nhạc + màu | Lấy từ file style (`music.file`, `music.bpm`, `grade`) |
| Lời đọc + phụ đề | `lines[].speak` (số viết bằng chữ) và `lines[].caption` (số viết bằng số) |

Sketch `script.json` tối thiểu nằm ở mục (i) trong mỗi file cách. `src` trong sketch
lấy theo clip quần âu gốc — khi dùng cho sản phẩm khác phải đọc lại `sheet.jpg`
của clip đó để chọn giây cận/toàn cho đúng.

## Luật chung cho mọi cách (tóm tắt từ recipes/README.md)

- Mỗi thủ pháp chỉ làm nhân vật chính một lần trong video.
- Cú va đập toàn khung (crash + paparazzi + price-slam) tối đa 3 lần/video.
- Sau thông tin quan trọng (giá, thương hiệu, con số) giữ yên tối thiểu 1 giây.
- Phụ đề tối thiểu 84 px ở khung 1920; chữ quan trọng tránh y < 250 và y > 1600.
- Che mặt người đang nói: `zoom` 1.3–1.4, `focus` y = 0.9–1.0.
- Số trong `speak` viết bằng chữ theo `playbook/huong-dan-doc-so.md`.
- Render xong kiểm 4–6 khung: không lộ mặt người nói, chữ không tràn, giá đúng.

## Thêm một cách mới

1. Copy một file trong `approaches/` gần nhất với ý mới, đổi số thứ tự và slug.
2. Giữ nguyên mẫu 10 mục (a)–(j); chỉ thay nội dung.
3. Chỉ dùng các cơ chế đã có: effect `crash` / `jumpcut` / `paparazzi` / `freeze` /
   `zoom_in` / `zoom_out` / `static`; trans `whip` / `zoom` / `flash` / `blur` /
   `slice` / `dissolve` / `leak` / `cut`; overlay `marker` / `price` / `badge` / `cta`;
   caption `karaoke` hoặc `plain`; nhạc trong `assets/music/`; style trong `styles/`.
4. Kiểm tra giới hạn: crash ≤ 2, jump-cut ≤ 2, paparazzi ≤ 1, freeze ≤ 2,
   marker ≤ 2, price-slam ≤ 1, va đập toàn khung ≤ 3.
5. Thêm một dòng vào bảng mục lục ở trên.

## Nguồn và giấy phép

Thư viện này **tổng hợp và diễn đạt lại** ý tưởng từ hai repo tham khảo, không sao chép
nguyên văn đoạn dài nào:

- **video-shotcraft** (Vincentwei1021/video-shotcraft) — giấy phép **Apache-2.0**.
  Đóng góp chính: luật nhịp và thẩm mỹ (giữ yên sau thông tin quan trọng, tốc độ đến
  từ gia tốc, va đập toàn khung tối đa 3 lần, một thủ pháp một lần làm chính),
  đồng bộ cắt theo phách nhạc, thiết kế âm thanh (riser → thump → lấp lánh),
  và ý tưởng các thẻ phân cảnh (mở đầu, chữ, nhịp, chuyển cảnh, kết thúc).
- **vie-agentic-skills** (huytran1120/vie-agentic-skills) — giấy phép **MIT**,
  bản quyền 2026 Huy Tran. Đóng góp chính: hướng dẫn làm video quảng cáo sản phẩm
  theo phương pháp video-as-code và các skill video trong catalog.
  - Các skill `agency-*` trong catalog (tiktok-strategist, video-optimization-specialist,
    content-creator, short-video-editing-coach, …) — giấy phép **MIT**, bản quyền 2025
    AgentLand Contributors. Đóng góp chính: hook 3 giây, nhịp vlog, phối nhạc theo
    phách mạnh, phụ đề burned-in, tối ưu giữ chân người xem.
  - Bộ 12 skill biên tập DaVinci Resolve trong `docs/video-editor.md` — giấy phép
    **CC BY-NC 4.0**, tác giả appariciojunior (chỉ dùng phi thương mại). Đóng góp chính:
    cắt thô từ transcript, giữ nhịp tự nhiên, ducking nhạc khi có giọng nói.
  - Skill `claude-awesome-video-creation` — giấy phép **MIT**, bản quyền SHI Haochen
    và Leonxlnx. Đóng góp chính: quy tắc nhịp và kiểm thử QA bằng khung hình.
  - Skill `watch` (claude-video) — giấy phép **MIT**, bản quyền 2026 Bradley Bonanno.
    Đóng góp chính: phương pháp xem và bóc tách video tham khảo theo từng khung hình.
