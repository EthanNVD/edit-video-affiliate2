# CloneVoice Portable

Ứng dụng Windows cá nhân để clone giọng từ mẫu WAV hoặc MP3 và đọc văn bản thành âm thanh bằng audio.cpp; hỗ trợ CPU và các gói GPU phù hợp, mang thư mục sang máy khác.

**Bản 0.2 đã có `.exe`, engine native, model OmniVoice Q8 và chọn 1–20 luồng tạo nội dung.** Mở `dist/CloneVoice/CloneVoice.exe`; mang **toàn bộ thư mục** `dist/CloneVoice` sang máy khác.

- [Brief và yêu cầu portable](docs/BRIEF.md)
- [Nguồn khảo sát và giới hạn kỹ thuật](docs/RESEARCH.md)
- [Hướng dẫn sử dụng](docs/USER_GUIDE.md)
- [Mã giao diện thật](src/CloneVoice.App/ui/index.html)
- [Preview giai đoạn brainstorm](docs/ui-preview.html): giữ làm tham chiếu, chưa kết nối engine.

Đã xác nhận: Windows cửa sổ riêng; dùng cá nhân phi thương mại; AMD ở máy hiện tại, NVIDIA ở máy khác, CPU fallback; app tự chuẩn bị thành phần còn thiếu trên máy sử dụng. Shell dùng C#/.NET 10 WinForms + WebView2; phần AI là audio.cpp C++. Runtime .NET nằm trong bản tự chứa, không cần cài .NET/Python/Node/SDK trên máy dùng.

Giọng lưu xuống đĩa bằng đường dẫn tương đối; văn bản nháp giữ trong `data/draft.json` để đổi cổng hoặc chuyển máy vẫn còn. Model được giữ trong server giữa các lượt, WAV dài được chia/ghép theo đoạn, dừng tác vụ sẽ dừng engine thật và không xuất file dở. Tải lại/tiếp tục tải có checksum SHA256 và kiểm tra file bị thiếu.

Luồng đã tách theo yêu cầu mới: **Clone giọng → Thư viện giọng → Tạo nội dung**. Clone chỉ chọn mẫu, đặt tên và lưu hồ sơ giọng; không cần văn bản hoặc tạo WAV lời đọc. Sau đó chọn giọng đã lưu để đọc bất kỳ nội dung mới. Model được chuẩn bị khi tạo nội dung, không nạp trước để lưu hồ sơ giọng.

Nhận mẫu **WAV và MP3**. App tự giải mã MP3 và chuẩn hóa mẫu thành WAV PCM16 mono để lưu trong thư viện, không cần cài công cụ chuyển đổi. File tạo từ văn bản vẫn xuất WAV.

Trong **Tạo nội dung** có ô **Số luồng** với mũi tên lên/xuống, chọn **1–20** đoạn tạo đồng thời; mặc định 1. Lượt tạo dùng tối đa số đã chọn, giới hạn theo số đoạn và bộ nhớ. Kết quả ghép theo đúng thứ tự văn bản. Số luồng thực tế hiển thị trong tiến trình; ngân sách luồng tính toán CPU ở thiết lập nâng cao được chia giữa các engine.

## Kiểm chứng

- Core: 7/7 bài kiểm tra; bootstrap: 4/4, gồm sửa gói thiếu DLL, tải tiếp/tải lại và chống đường dẫn ZIP ra ngoài app.
- Clone native thật trên CPU và RX 580 Vulkan. Core CPU đã tạo hai đoạn tiếng Việt rồi ghép WAV và lưu metadata.
- Bản `.exe` đã đóng gói tạo WAV tiếng Việt thật qua API và giao diện, gồm lượt 32 bước trên Vulkan; trình duyệt phát được WAV, HTTP Range hoạt động, token không hợp lệ bị từ chối, bản thảo còn sau reload.
- UI được kiểm tra trạng thái và bố cục nhiều kích thước; không dùng dữ liệu giả trong production.
- CPU i5-10400F chạy được nhưng chậm: bài thử 4 bước/4 luồng tạo 5,32 giây âm thanh mất khoảng 8 phút 53 giây. Không áp dụng kết quả này cho mọi cấu hình hoặc thiết lập.
- NVIDIA có gói CUDA 12.4 và runtime đã khóa phiên bản để app tải khi cần; chưa kiểm thử trên máy NVIDIA. Windows 10 và máy sạch khác chưa được kiểm thử thực tế.
- Bản tự chứa đã mở được ở thư mục khác khi DOTNET_ROOT trỏ tới nơi không tồn tại và PATH không có dotnet/Node; thư viện giọng, kết quả và bản thảo vẫn còn. Đây không thay thế kiểm thử trên một Windows sạch khác.
- Theo yêu cầu mới của người dùng, đã dừng thử nghiệm bổ sung. Sau khi tách Clone/Thư viện/Tạo nội dung, thêm đầu vào MP3 và số luồng đồng thời chỉ build và đóng gói lại, không chạy thêm bài thử tạo giọng hoặc thử nhập MP3. Các kết quả kiểm chứng trên thuộc bản chạy tuần tự trước đó.

## Build và test

Máy phát triển cần .NET SDK 10; NuGet tải WebView2 và runtime publish vào `work/packages`.

```powershell
dotnet run --project tests/CloneVoice.Core.Tests -c Release
dotnet run --project tests/CloneVoice.Bootstrap.Tests -c Release
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build-portable.ps1 -Offline -Zip
```

`-Offline` đóng gói CPU, Vulkan, model và Fixed WebView2 từ các gói đã kiểm tra trong `work`. Gói CUDA được tải vào thư mục app nếu cần; không thay driver hệ thống. Giọng demo dùng mẫu công khai `assets/resources/b.wav` của audio.cpp; dùng để thử luồng, không phải dữ liệu cá nhân người dùng.

Bản 0.2.2 bỏ trần 50.000/100.000 ký tự và giới hạn HTTP body cho nội dung/bản nháp, bỏ các mốc 20 phút nạp model và 45 phút tạo đoạn, đặt native busy_timeout_ms=0. Văn bản dài vẫn được chia đoạn. Metadata kết quả dài được đọc lại không bị trần 20 MB. Không chạy thêm suy luận hoặc thử nghiệm theo yêu cầu người dùng; kiểm tra biên dịch và nội dung gói phát hành.


Bản0.3.0: kế hoạch kịch bản lưu trên đĩa, giọng/tốc độ/thiết lập mỗi mục, sửa/xóa/sắp thứ tự, chạy tuần tự phía desktop, WAV riêng, lỗi một mục tiếp tục mục sau, dừng/khôi phục các mục chưa hoàn tất. Không giới hạn ký tự và không tự ngắt theo thời gian như v0.2.2. Đã biên dịch; không chạy thử suy luận/hàng đợi theo chỉ dẫn dừng thử nghiệm trước đó.


## Bản 0.4.0

- **Sửa lỗi không tạo được:** audio.cpp giải nén tokenizer (~11 MB) vào `%TEMP%` trên ổ C:. Khi ổ C: đầy, model không nạp được. Engine giờ dùng `data/cache/engine` cạnh app, kiểm tra dung lượng trống trước khi nạp và báo rõ lỗi. Khi engine crash, log ghi mã thoát (ví dụ thiếu lệnh CPU, hết bộ nhớ).
- `WebView2Loader.dll` và DLL native nằm cạnh exe (không tự giải nén vào `%TEMP%`).
- **Tối ưu CPU** (đo trên i5-10400F, 6 nhân/12 luồng, không AVX-512): chỉ bản audio.cpp *cpu-portable* chạy được (bản `cpu` thường dừng với Illegal instruction). 12 luồng nhanh hơn 6 luồng ~29% và hơn 10 luồng ~5% → mặc định dùng tất cả luồng logic. 2 tiến trình song song × 6 luồng chỉ nhanh hơn ~5% nhưng tốn gấp đôi RAM → khuyến nghị 1 tiến trình. Mỗi bước tạo tỉ lệ với độ dài mẫu giọng: mẫu 5,4 giây nhanh gấp ~2,7 lần mẫu 14 giây → app cảnh báo mẫu dài hơn 12 giây.
- **Chế độ chạy** thay ô "1–20 luồng": chọn chất lượng (8/16/32 bước) và số tiến trình song song, kèm giải thích và giới hạn RAM thực tế. Ước tính RAM mỗi tiến trình sửa từ ~4,5 GB về ~3,7 GB (đo thực tế ~3,2 GB).
- **Trang Kế hoạch** riêng dạng bảng: thêm từng kịch bản (tên + nội dung) hoặc chọn nhiều file .txt cùng lúc (mỗi file một kịch bản); sửa tên, giọng, tốc độ, nội dung ngay trong bảng; sắp thứ tự, thử lại, nghe/lưu WAV; thống kê, tiến độ và ước tính thời gian còn lại. Sửa lỗi id trùng khiến nút "Thêm vào kế hoạch" ở Tạo nội dung không hoạt động.
- Kiểm chứng: Core 7/7, Bootstrap 4/4; bản đóng gói chạy thật 2 kịch bản tiếng Việt liên tiếp trên CPU (16 bước, 12 luồng, mẫu 5,4 giây): ~4 phút mỗi câu ngắn ~3,5 giây âm thanh, model nạp một lần.
- **Vulkan (RX 580):** đo trên máy này nhanh hơn CPU ~35 lần (câu ngắn 16 bước: 6,9 giây so với ~240 giây). Lỗi "Mất kết nối" là `audiocpp_server.exe` tự abort (`0xC0000409`) sau khoảng 15–25 đoạn trong cùng tiến trình (Windows Event Log, tái hiện ở phút 31); cùng đoạn đó chạy trong tiến trình mới thì thành công. App giờ khởi động lại engine Vulkan sau mỗi 10 đoạn, khi engine crash thì khởi động lại và tiếp tục đoạn đang dở (giữ các đoạn đã xong), chỉ chuyển CPU khi GPU lỗi lặp lại mà không tiến thêm đoạn nào; CPU cũng tiếp tục chứ không làm lại từ đầu. Chưa chạy lại một văn bản dài trọn vẹn trên Vulkan với cơ chế mới.

## Bản 0.5 (đang làm): thêm hàng loạt và lồng tiếng SRT

- Trang Kế hoạch có **Chọn file…** (nhiều file) và **Chọn thư mục…**: lấy mọi file `.txt` và `.srt`, xếp theo tên (Tập 2 trước Tập 10), dùng chung giọng và tốc độ, bỏ qua file khác loại; ô **"Chạy ngay sau khi thêm"** thêm và chạy trong một bước.
- **Lồng tiếng SRT:** mỗi file `.srt` là một mục trong bảng (nhãn "SRT · số câu · thời lượng"), ra một WAV dài đúng mốc cuối. Câu bắt đầu đúng mốc; được lấn sang khoảng trống tới trước câu sau 0,1 giây; nếu ước lượng (theo tốc độ nói của chính giọng mẫu) không vừa thì gọi `duration_sec`, đọc tự nhiên mà tràn thì tạo lại bằng `duration_sec`; phần lệch còn lại cắt kèm làm mờ 15 ms. Dùng chung cơ chế tiếp tục/khởi động lại engine.
- Kiểm chứng: Core 10/10, Bootstrap 4/4; chạy thật trên CPU (8 bước, mẫu 5,4 giây) một SRT 3 câu: WAV đúng 7,0 giây, các câu bắt đầu ở 0,5 / 3,0 / 5,5 giây, câu dài dừng ở 5,3 giây trước câu sau. Chưa có kích hoạt bản quyền và chưa đổi model thương mại.
- **Cam kết sử dụng giọng nói (bắt buộc):** khi clone, người dùng phải tích một ô "Tôi đã đọc và đồng ý" (không tích sẵn, xem được toàn văn); giọng chưa đồng ý không tạo được nội dung, giọng cũ có nút "Ký cam kết" trong Thư viện. Nội dung cam kết: `src/CloneVoice.App/legal/cam-ket-su-dung-giong-v1.txt`. Bằng chứng: `data/legal/ledger.jsonl` (sổ nối chuỗi SHA-256, phát hiện sửa/xóa), `data/voices/<id>/consent.json` và bản in `cam-ket.txt`; mỗi WAV có nhãn AI (`LIST/INFO`) và khối nguồn gốc `cvai` (mã cài đặt, mã giọng, mã cam kết). Ghi chú pháp lý: [docs/PHAP-LY-CLONE-GIONG.md](docs/PHAP-LY-CLONE-GIONG.md). Test: Core 11/11.
- **Kế hoạch khi đang chạy:** thêm, sửa, xóa, đổi thứ tự các mục chưa chạy trong lúc kế hoạch đang chạy (mục mới tự được làm tiếp); chỉ mục đang tạo bị khóa. Đang tạo một bản lẻ mà bấm "Chạy kế hoạch" (hoặc tích "Chạy ngay") thì kế hoạch tự bắt đầu khi bản đó xong; bấm Dừng sẽ hủy lượt chờ. Test: Core 12/12.
- Thư viện giọng của máy này: đổi tên ABOOKS22 → Minh An, Demo-audio.cpp → Morgan, voicecloneTWOSIDEOFWAR → Alex; bản trùng dài 28,5 giây "Aboooks2" chuyển vào `data/archive/voices/` (chép lại vào `data/voices/` để khôi phục).
- **Giọng Microsoft có sẵn (Windows):** dùng `Windows.Media.SpeechSynthesis` để đọc bằng giọng đã cài trong Windows (David, Zira, Mark; tiếng Việt "Microsoft An" sau khi thêm gói giọng tiếng Việt trong Cài đặt Windows → Giọng nói). Chạy offline, không clone, không cần cam kết; dùng được ở Tạo nội dung, Kế hoạch, SRT (đọc nhanh hơn khi câu dài hơn khung). App nhắm `net10.0-windows10.0.19041.0`. Đã thử thật: 2 mục kế hoạch (văn bản + SRT) bằng Microsoft David xong trong 3,3 giây, SRT đúng 5,0 giây và đúng mốc. Danh sách giọng Windows được đọc khi mở app (cài giọng mới thì mở lại app). Test: Core 13/13, Bootstrap 4/4.
- **Cài giọng tiếng Việt một chạm:** nút trong Thư viện giọng chạy `Add-WindowsCapability Language.TextToSpeech~~~vi-VN` qua UAC (người dùng phải đồng ý), rồi làm mới danh sách giọng; log ở `data/logs/install-vietnamese-voice.log`. Chưa chạy thật vì cần người dùng bấm UAC.
- **Giọng tiếng Việt có sẵn (đóng gói trong tool):** 6 giọng tổng hợp do OmniVoice tạo từ mô tả, không phải người thật — Hà My (nữ trẻ), Thu Trang (nữ trung niên), Bà Ngọc (nữ lớn tuổi), Minh Khôi (nam trẻ), Quốc Bảo (nam trung niên), Ông Hùng (nam lớn tuổi, rất trầm). File ở `src/CloneVoice.App/presets/` (manifest ghi mô tả + seed 20261129, 32 bước). Lần mở đầu tiên app thêm vào thư viện; xóa thì không tự thêm lại (`data/preset-voices.json`). Không cần cam kết; file tạo ra ghi `voice_kind: preset`. Thử thật: Hà My tạo 3,6 giây trên Vulkan trong 46 giây (kể cả nạp model), cao độ khớp mẫu (270 Hz). Script đóng gói giờ publish vào `work/publish-stage` rồi chép sang `dist` (publish chồng trực tiếp từng làm mất ui/legal/presets). Test: Core 14/14, Bootstrap 4/4.
- **Giọng nữ có sẵn làm lại cho khác nhau:** tạo 26 phương án (7 mô tả × 4 seed) trên GPU, đo cao độ, ngữ điệu, độ sáng và MFCC, chọn bộ ba xa nhau nhất (loại âm sắc quá tối và cao độ > 330 Hz): Hà My 308 Hz (high pitch, seed 44444), Thu Trang 255 Hz (middle-aged low, seed 3333), Bà Ngọc 205 Hz (elderly very low, seed 11); khoảng cách nhỏ nhất 8,65 so với 2,05 của bộ cũ. App tự cập nhật giọng có sẵn đã thêm khi gói đổi mẫu (giữ tên người dùng đặt), thứ tự theo manifest. Thêm nút "Ký cam kết cho tất cả" (mỗi giọng vẫn có bản ghi riêng). Script đóng gói chỉ chép file WebView2 thiếu/khác. Test: Core 14/14, Bootstrap 4/4.
- **Bản quyền và bảo vệ (0.5):** máy chủ Cloudflare Workers + D1 (`server/license-worker`, hướng dẫn triển khai trong README của thư mục đó), giấy phép ký ECDSA theo máy, phần lõi + giao diện + giọng có sẵn mã hóa AES-256-GCM trong exe, làm rối mã Obfuscar, cổng bản quyền trong phần lõi, mã bản quyền trong mọi WAV. `scripts/build-portable.ps1` mặc định ra bản có khóa ở `dist\CloneVoice-Release` (không kèm `data`); `-Plain` ra bản dùng riêng ở `dist\CloneVoice`. Clone giọng giờ bắt buộc có lời chép (engine từ chối nếu thiếu). Chi tiết và kết quả thử: `docs/BRIEF-BAN-QUYEN.md`.
