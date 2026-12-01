# Project Brief: Bản quyền và bảo vệ CloneVoice

_Ngày: 2026-11-30 · Nguồn: buổi brainstorm với chủ dự án._

## Vấn đề

- Cần bán CloneVoice theo từng máy mà không bị chia sẻ key, chép sang máy khác hoặc crack dễ dàng.
- Hiện tại `CloneVoice.exe` là .NET: ILSpy hoặc dnSpy đọc được gần như nguyên mã nguồn. Giao diện (`ui/*.html, *.js`), bản cam kết và giọng có sẵn nằm dạng file rời. Chưa có bản quyền.

## Giải pháp

Máy chủ bản quyền miễn phí trên **Cloudflare Workers + D1** cấp giấy phép ký số gắn với từng máy. **Phần lõi của app được mã hóa**, chỉ giải mã được bằng khóa mà máy chủ cấp khi kích hoạt hợp lệ.

## Đối tượng

- **Khách mua bản quyền:** dùng Windows, nhập key một lần.
- **Chủ phần mềm (quản trị):** tạo key, xem máy, thu hồi, cấp lại.

## Quyết định đã chốt

| Câu hỏi | Chọn |
|---|---|
| Kích hoạt | **Online**, qua máy chủ bản quyền |
| Nền tảng máy chủ | **Cloudflare Workers + D1** (gói miễn phí), trang quản trị bảo vệ bằng Cloudflare Access (miễn phí) |
| Kiểu bán | **Mua đứt theo máy:** 1 key = 1 máy, dùng mãi |
| Đổi máy | Chủ phần mềm **thu hồi key cũ và cấp key mới** trong trang quản trị |
| Làm rối mã | **Chỉ công cụ miễn phí** |

## MVP Features

1. **Máy chủ bản quyền (Cloudflare Worker + D1)**
   - API `activate` và `refresh`: nhận key + dấu vân tay máy, trả **giấy phép ký số ECDSA P-256** (key, mã máy, ngày cấp, hạn kiểm tra lại, phiên bản) cùng **khóa giải mã phần lõi đã được bọc riêng cho máy đó**.
   - Mỗi key chỉ gắn một máy. Máy khác thử kích hoạt thì bị từ chối và ghi cảnh báo.
   - Giới hạn số lần thử theo IP để chống dò key. Key dạng ngẫu nhiên dài, không đoán được.
   - Trang quản trị: tạo key (kèm tên, SĐT/email khách, ghi chú, ngày bán), xem máy đã gắn và lần kiểm tra cuối, **thu hồi**, cấp key mới, xem nhật ký và cảnh báo.
   - Khóa bí mật để ký chỉ nằm trong secret của Worker, không bao giờ vào app.

2. **Phía app: kích hoạt và kiểm tra định kỳ**
   - Màn hình nhập key khi chưa kích hoạt. Chưa có giấy phép hợp lệ thì phần lõi không chạy.
   - **Dấu vân tay máy chịu lỗi:** ghép 4 thành phần (mã Windows `MachineGuid`, bo mạch chủ, CPU, ổ hệ thống), khớp 3/4 là đúng máy. Thay RAM, ổ phụ hay card mạng không cần cấp lại key.
   - Kiểm tra lại với máy chủ **mỗi 3 ngày**; chạy offline tối đa **14 ngày**. Key bị thu hồi thì app khóa ở lần kiểm tra tiếp theo.
   - Giấy phép lưu mã hóa bằng **DPAPI** (theo máy), chép sang máy khác vô dụng.
   - Phát hiện chỉnh lùi đồng hồ để kéo dài thời gian offline.
   - Chỉ tin giấy phép có chữ ký đúng (khóa công khai nhúng trong app). Trả lời "OK" giả từ máy chủ giả không có tác dụng.

3. **Mã hóa phần mềm**
   - **Lớp 2 — phần lõi gắn bản quyền (lớp chính):**
     - Tách app thành hai phần. Vỏ (`CloneVoice.exe`) gồm cửa sổ, kích hoạt, tải phần lõi. Phần lõi (`CloneVoice.Engine`) gồm tạo giọng, SRT, kế hoạch, cam kết và bằng chứng.
     - Phần lõi được mã hóa **AES-256-GCM** bằng một khóa riêng cho mỗi phiên bản phát hành, rồi nhúng vào exe.
     - Khóa này chỉ máy chủ giữ; khi kích hoạt hoặc kiểm tra lại, máy chủ gửi khóa đã được bọc riêng cho dấu vân tay máy.
     - App giải mã và nạp phần lõi **trong bộ nhớ**, không ghi bản giải mã ra đĩa.
   - **Lớp 3 — giấu tài nguyên:** giao diện, bản cam kết và giọng có sẵn được nhúng mã hóa vào exe, không còn là file rời.
   - **Lớp 1 — làm rối mã miễn phí:** dùng Obfuscar (đổi tên) cho cả vỏ lẫn phần lõi trước khi đóng gói single-file. Đây là lớp phụ.
   - **Tự kiểm tra toàn vẹn:** vỏ kiểm tra mã băm của chính mình và phần lõi; kiểm tra bản quyền đặt ở nhiều chỗ (lúc mở, trước mỗi lượt tạo, trong luồng tạo).

4. **Truy vết khi bị rò rỉ**
   - Ghi **mã bản quyền** vào khối nguồn gốc `cvai` của mọi file âm thanh, vào sổ bằng chứng và vào cam kết sử dụng giọng.
   - File lậu xuất hiện thì đọc ra key gốc để thu hồi, kết hợp với hệ thống bằng chứng đã có.

## Mức bảo vệ thực tế

- **Rất chắc:** không tạo được key hay giấy phép giả; không chép được giấy phép sang máy khác; chưa có key thật thì không đọc và không chạy được phần lõi; file âm thanh truy được về key.
- **Làm khó, không tuyệt đối:** khi app đang chạy, phần lõi đã giải mã nằm trong bộ nhớ, nên cracker giỏi **có key thật** vẫn có thể trích ra. Khi đó key gốc bị lộ và bị thu hồi; bản crack không nhận được phiên bản mới, vì mỗi phiên bản dùng khóa mã hóa khác.
- Làm rối mã miễn phí yếu. Có thể nâng lên công cụ trả phí sau mà không phải đổi thiết kế.

## Rủi ro và lưu ý

- **Model OmniVoice là giấy phép phi thương mại:** vẫn phải đổi model trước khi bán thật (xem `BRIEF-v0.5.md`).
- **Bỏ chế độ portable:** app không còn chạy được khi chép sang máy khác. Hướng dẫn sử dụng phải sửa lại.
- **Cảnh báo SmartScreen** khi khách tải về chạy lần đầu: cần chứng thư ký mã (trả phí hằng năm). Để sau.
- **Gói miễn phí của Cloudflare** đủ cho hàng chục nghìn lượt kiểm tra mỗi ngày. Cần có tài khoản Cloudflare của chủ phần mềm; khóa bí mật ký giấy phép phải sao lưu an toàn, mất là không cấp được giấy phép mới.
- **Bằng chứng và dữ liệu cá nhân:** máy chủ lưu tên, liên hệ khách và dấu vân tay máy (dạng băm). Cần chính sách bảo mật ngắn và sự đồng ý khi kích hoạt (Luật Bảo vệ dữ liệu cá nhân, Điều 9).

## Không làm (Out of scope)

- Thanh toán tự động: chủ phần mềm tạo key bằng tay sau khi nhận chuyển khoản.
- Thuê bao theo thời hạn, bản dùng thử.
- Công cụ làm rối mã trả phí, chứng thư ký mã.
- Kích hoạt offline thủ công.

## Trạng thái triển khai (2026-11-30)

Đã làm xong và chạy thử trên máy chủ cục bộ (`wrangler dev`):

| Phần | Nơi | Kiểm chứng |
|---|---|---|
| Máy chủ: kích hoạt, gia hạn, thu hồi, cấp lại, giới hạn thử, trang quản trị | `server/license-worker` | `scripts/smoke-test.mjs`: chữ ký, mở khóa phần lõi, thay 1 linh kiện vẫn nhận, máy khác bị từ chối (409), phiên bản lạ (426), key sai (404), thu hồi (403), cấp lại chạy trên máy mới, cảnh báo được ghi |
| App: dấu vân tay 4 thành phần, kích hoạt, DPAPI, chống lùi đồng hồ, gia hạn nền 6 giờ | `src/CloneVoice.App/Licensing` | Không key → thoát; sửa 1 byte `license.bin` → bị từ chối; máy chủ giả trả giấy phép giả → "sai chữ ký"; lùi đồng hồ → đòi kiểm tra online; bản build mới tự xin giấy phép bằng key đã lưu |
| Phần lõi mã hóa AES-256-GCM, nạp trong bộ nhớ; ui/legal/presets trong gói | `EnginePayload`, `tools/CloneVoice.Packer` | Exe không chứa `CloneVoice.Core.dll`, không chứa chữ giao diện/cam kết; clone OmniVoice, giọng có sẵn, SRT bằng giọng Windows đều chạy |
| Cổng bản quyền thứ hai trong phần lõi | `CloneVoice.Core/LicenseGate.cs` | Bản phát hành build với `EnforceLicense=true` |
| Làm rối mã (Obfuscar, miễn phí) | `scripts/build-portable.ps1` | Bỏ qua kiểu ẩn danh và `PresetVoice` (JSON); lỗi phát hiện khi chạy thử đã sửa |
| Mã bản quyền trong file âm thanh, sổ bằng chứng, cam kết | `ApplicationService` | `license_id` có trong khối `cvai` và `ledger.jsonl` |

**Chưa làm:** triển khai lên Cloudflare (cần tài khoản của chủ phần mềm, xem `server/license-worker/README.md`); thu hồi giữa chu kỳ 3 ngày chỉ có hiệu lực ở lần kiểm tra kế tiếp (chưa thử kịch bản thu hồi phía app, đã thử phía máy chủ).
