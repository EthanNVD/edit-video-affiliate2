# Máy chủ bản quyền CloneVoice (Cloudflare Workers + D1)

> **Đã triển khai (30/11/2026):** `https://clonevoice-license.clonevoice-license.workers.dev`. Trang quản trị: `…/admin`, mật khẩu là nội dung `work\license-keysdmin-token.txt`. Cơ sở dữ liệu D1 `clonevoice-license` ở vùng APAC. Bước 1–6 bên dưới đã làm xong; bước 7 (Cloudflare Access) chưa làm.
>
> Cloudflare chặn User-Agent mặc định của Python (`Python-urllib`, lỗi 403). App và PowerShell không bị chặn; script tự viết thì đặt User-Agent riêng.

Cấp giấy phép ký số cho từng máy, gửi khóa mở phần lõi đã mã hóa, và có trang quản trị để tạo, thu hồi, cấp lại key. Chạy trên gói **miễn phí** của Cloudflare.

## Những gì đã có sẵn trên máy phát triển

Thư mục `work\license-keys\` (không đưa vào git, không đưa vào gói phát hành) chứa:
- `signing-key.jwk.json`: **khóa bí mật** ký giấy phép. Chỉ đặt vào secret của Worker.
- `public-key.spki.b64`: khóa công khai, đã nhúng trong app.
- `key-pepper.txt`: secret để băm key trong cơ sở dữ liệu.
- `admin-token.txt`: mật khẩu trang quản trị.

**Sao lưu cả thư mục này ra nơi an toàn** (USB mã hóa, trình quản lý mật khẩu):
- Mất `signing-key.jwk.json` thì không cấp được giấy phép mới cho các bản app đã phát hành.
- Mất `key-pepper.txt` thì mọi key đã bán không kiểm tra được nữa.

## Triển khai lần đầu

Chạy các lệnh trong thư mục `server\license-worker`.

1. Tạo tài khoản Cloudflare miễn phí, rồi đăng nhập (mở trình duyệt):

   ```bash
   npx wrangler login
   ```

2. Tạo cơ sở dữ liệu, sau đó chép `database_id` được in ra vào `wrangler.toml`:

   ```bash
   npx wrangler d1 create clonevoice-license
   ```

3. Tạo bảng:

   ```bash
   npx wrangler d1 execute clonevoice-license --remote --file=schema.sql
   ```

4. Đặt 3 secret. Mỗi lệnh hỏi giá trị: dán **toàn bộ nội dung** file tương ứng trong `work\license-keys\`.

   ```bash
   npx wrangler secret put SIGNING_KEY
   ```

   ```bash
   npx wrangler secret put KEY_PEPPER
   ```

   ```bash
   npx wrangler secret put ADMIN_TOKEN
   ```

   `SIGNING_KEY` ← `signing-key.jwk.json`, `KEY_PEPPER` ← `key-pepper.txt`, `ADMIN_TOKEN` ← `admin-token.txt`.

5. Triển khai, rồi ghi lại địa chỉ dạng `https://clonevoice-license.<tên-bạn>.workers.dev`:

   ```bash
   npx wrangler deploy
   ```

6. Ghi địa chỉ đó (không có dấu `/` ở cuối) vào `work\license-keys\server-url.txt`.

7. (Nên làm) Trên Cloudflare Dashboard → Zero Trust → Access, tạo ứng dụng bảo vệ đường dẫn `/admin` chỉ cho email của bạn. Gói miễn phí cho tối đa 50 người. Trang quản trị vẫn đòi mật khẩu `ADMIN_TOKEN`; Access là lớp thứ hai.

8. Kiểm tra máy chủ thật (tạo một key thử tên "Khách thử", có thể thu hồi sau):

   ```bash
   node scripts/smoke-test.mjs https://clonevoice-license.<tên-bạn>.workers.dev <admin-token> <public-key>
   ```

## Phát hành một bản app

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build-portable.ps1 -Offline -Zip
```

Script chạy theo các bước:
1. Build phần lõi có bắt buộc bản quyền.
2. Làm rối mã (Obfuscar).
3. Mã hóa phần lõi, giao diện, bản cam kết và giọng có sẵn bằng một khóa mới.
4. Nhúng gói đã mã hóa vào exe.
5. Kiểm tra không lọt file đọc được.
6. **Tự đăng ký khóa của bản này lên máy chủ** (dùng `server-url.txt` và `admin-token.txt`).

Kết quả nằm ở `dist\CloneVoice-Release` và `dist\CloneVoice-Release-win-x64.zip`. Gói phát hành **không** chứa thư mục `data` của bạn.

Mỗi lần build tạo một mã phiên bản mới (ví dụ `0.5.0-27a19e37`), lưu kèm khóa trong `work\releases\`. Nếu script báo không đăng ký được, hãy đăng ký lại trước khi gửi bản cho khách; nếu không, khách sẽ nhận lỗi "Phiên bản app này chưa được nhà phát hành đăng ký".

Bản dùng riêng không khóa (dữ liệu của bạn ở `dist\CloneVoice\data`):

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build-portable.ps1 -Offline -Plain
```

## Bán hàng hằng ngày (trang quản trị `https://…workers.dev/admin`)

- **Tạo key:** nhập tên, SĐT/email, ghi chú (ngày bán, số tiền), bấm **Tạo key**, rồi sao chép key gửi khách. Key chỉ hiện một lần; máy chủ chỉ lưu bản băm.
- **Khách đổi máy:** bấm **Cấp key mới** ở dòng của khách. Key cũ bị thu hồi; máy cũ bị khóa ở lần kiểm tra kế tiếp, chậm nhất 14 ngày nếu máy đó cố tình ngắt mạng.
- **Thu hồi:** khi khách vi phạm hoặc hoàn tiền.
- **Cảnh báo:** liệt kê máy khác thử dùng key đã kích hoạt, dùng key đã thu hồi, nhập key sai, và phiên bản chưa đăng ký.
- **Truy vết file vi phạm:** mỗi file WAV có khối `cvai` chứa `license_id`. Tìm `license_id` đó trong cơ sở dữ liệu là ra khách đã mua.

## Thử trên máy (không cần Cloudflare)

`.dev.vars` chứa secret thử. Lệnh dưới chạy máy chủ ở `http://127.0.0.1:8787`; bản build mặc định (khi chưa có `server-url.txt`) trỏ về địa chỉ này.

```bash
npx wrangler dev --local --port 8787
```

## Mức bảo vệ

Xem `docs/BRIEF-BAN-QUYEN.md`:
- **Không giả được key hay giấy phép**, cũng không mở được phần lõi khi chưa có key thật.
- **Người rất giỏi có key thật** vẫn có thể trích phần lõi từ bộ nhớ, nhưng key đó lộ ra và bị thu hồi.
- Mỗi bản build dùng một khóa mã hóa riêng.
