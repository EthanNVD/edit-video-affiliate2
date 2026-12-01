# Hướng dẫn quản trị bản quyền CloneVoice

Dành cho chủ phần mềm: tạo key cho khách mới, cấp lại khi đổi máy, thu hồi, xóa, xem cảnh báo, phát hành bản mới.

---

## 1. Vào trang quản trị

1. Mở trình duyệt (Chrome, Edge…) và vào:

   **https://clonevoice-license.clonevoice-license.workers.dev/admin**

   Nên lưu trang này vào dấu trang (Ctrl + D).
2. Ô **Mật khẩu quản trị (ADMIN_TOKEN)**: mở file `D:\clonevoice\work\license-keys\admin-token.txt` bằng Notepad, sao chép toàn bộ dòng trong đó rồi dán vào ô này.
3. Bấm **Đăng nhập** (hoặc Enter).
4. Trình duyệt nhớ mật khẩu đến khi đóng tab. Mở lại tab mới thì dán lại.

Lưu ý:
- Không gửi mật khẩu này cho ai. Có nó là tạo và thu hồi được mọi key.
- Báo **"Sai mật khẩu quản trị"**: kiểm tra đã sao chép đủ cả dòng, không thừa dấu cách hay xuống dòng.
- Mở trang quản trị trên máy khác: mang theo mật khẩu (ví dụ lưu trong trình quản lý mật khẩu).

---

## 2. Tạo key cho khách mới

1. Ở khung **Tạo key mới**, điền:
   - **Tên khách:** ví dụ `Nguyễn Văn A`.
   - **SĐT / email:** để liên hệ khi khách cần hỗ trợ.
   - **Ghi chú:** ngày bán, số tiền, kênh bán, mã đơn… Ví dụ `30/11/2026 · 500k · Zalo · đơn #012`.
2. Bấm **Tạo key**.
3. Key hiện trong khung viền tím, dạng `CV-XXXXX-XXXXX-XXXXX-XXXXX`.
4. **Sao chép và gửi khách ngay.** Key **chỉ hiện một lần**: máy chủ chỉ lưu bản mã hóa một chiều, không xem lại được. Lỡ mất thì thu hồi key đó và tạo key mới.

**Mẫu tin nhắn gửi khách:**

> Key bản quyền CloneVoice của anh/chị: `CV-XXXXX-XXXXX-XXXXX-XXXXX`
> Giải nén file ZIP, mở `CloneVoice.exe`, nhập key và bấm Kích hoạt (cần mạng lần đầu).
> Mỗi key dùng cho 1 máy. Khi đổi máy, gửi em **mã máy** ở trang Thiết lập để được cấp key mới.

**Phía khách:** lần đầu mở app sẽ hiện ô nhập key. Kích hoạt xong, dòng của khách trong trang quản trị chuyển từ *Chưa kích hoạt* sang **Đang dùng**, kèm thời gian kích hoạt, IP và phiên bản app.

---

## 3. Đọc bảng key

| Cột | Ý nghĩa |
|---|---|
| **Key** | 5 ký tự cuối của key (ví dụ `…GPJNC`). Khách đọc 5 ký tự cuối là anh tìm được. |
| **Khách** | Tên, SĐT/email, ghi chú. |
| **Trạng thái** | *Chưa kích hoạt*: đã tạo, khách chưa nhập. **Đang dùng**: đã gắn vào một máy. *Đã thu hồi*: không dùng được nữa. |
| **Kích hoạt** | Lần đầu khách kích hoạt. |
| **Lần kiểm tra cuối** | Lần gần nhất app của khách liên lạc máy chủ (khoảng 3 ngày một lần), kèm IP. |
| **Phiên bản** | Phiên bản app khách đang dùng. |

**Tìm khách:** gõ tên, SĐT, ghi chú hoặc 5 ký tự cuối của key vào ô tìm kiếm.

---

## 4. Khách đổi máy: cấp key mới

Khách báo đổi máy, cài lại máy mà app đòi key, hoặc thay bo mạch chủ:

1. Tìm khách trong bảng.
2. Bấm **Cấp key mới** và xác nhận.
3. Hệ thống tự làm hai việc:
   - **Thu hồi key cũ.** Máy cũ bị khóa ở lần kiểm tra kế tiếp: thường trong vòng 3 ngày, chậm nhất 14 ngày nếu máy đó cố tình ngắt mạng.
   - **Tạo key mới** cùng tên, liên hệ và ghi chú. Key mới hiện ở khung tím phía trên.
4. Gửi key mới cho khách. Khách nhập key mới trên máy mới. Dữ liệu cũ (thư mục `data`: giọng, kế hoạch, bản thu) chép sang máy mới vẫn dùng được.

Khi nào **không cần** cấp key mới:
- Khách thay RAM, ổ phụ, card mạng, hoặc chỉ cài lại Windows: app vẫn nhận là máy cũ (cho phép đổi 1 trong 4 thành phần nhận dạng).
- Khách báo "quá 14 ngày chưa kiểm tra": chỉ cần nối mạng rồi mở lại app.

---

## 5. Thu hồi key

Dùng khi khách hoàn tiền, vi phạm điều khoản (chia sẻ key, dùng giọng lừa đảo…), hoặc key bị lộ.

1. Tìm khách, bấm **Thu hồi** (chữ đỏ).
2. Nhập lý do (ví dụ `Hoàn tiền 30/11`, `Chia sẻ key`), bấm OK.
3. Trạng thái chuyển **Đã thu hồi**:
   - Máy đang dùng key bị khóa phần tạo nội dung ở lần kiểm tra kế tiếp.
   - Mọi lần thử kích hoạt lại đều bị từ chối, và được ghi vào **Cảnh báo**.

Thu hồi **không hoàn tác được**. Muốn cho khách dùng lại thì tạo key mới.

---

## 6. Xóa hẳn key

Chỉ xóa được key **đã thu hồi**, để không lỡ tay cắt quyền khách đang dùng.

1. Thu hồi key trước (mục 5), nếu chưa thu hồi.
2. Ở dòng đó, bấm **Xóa hẳn** (chữ đỏ), rồi xác nhận.
3. Key biến mất khỏi bảng. **Nhật ký** của key vẫn được giữ trong cơ sở dữ liệu để làm bằng chứng nếu sau này có tranh chấp.

Nên xóa: key tạo thử, key tạo nhầm, key đã thay bằng key mới lâu rồi.
Không nên xóa: key thu hồi vì vi phạm. Giữ lại để còn tra tên khách khi gặp file âm thanh vi phạm (mục 8).

---

## 7. Cảnh báo và nhật ký

- **Nhật ký** (ở từng dòng): lịch sử key đó gồm tạo, kích hoạt, thu hồi, máy khác thử dùng…
- **Cảnh báo** (nút góc phải trên bảng): các sự kiện đáng chú ý trên mọi key.

| Sự kiện | Ý nghĩa | Nên làm |
|---|---|---|
| **Máy khác thử dùng key** | Key đang gắn một máy, có máy khác nhập key đó | Khách đổi máy thật: cấp key mới. Thấy lặp lại từ nhiều IP: key bị chia sẻ, nên thu hồi |
| **Dùng key đã thu hồi** | Máy vẫn cố dùng key đã thu hồi | Bình thường sau thu hồi. Lặp nhiều: có thể đang chia sẻ bản cũ |
| **Nhập key sai** | Ai đó nhập key không tồn tại | Thỉnh thoảng là gõ nhầm. Nhiều liên tục: có người dò key; máy chủ tự chặn quá 30 lần/giờ/IP |
| **Phiên bản chưa đăng ký** | App gửi mã phiên bản máy chủ không biết | Bản build chưa đăng ký khóa (mục 9), hoặc bản lạ không phải anh phát hành |

---

## 8. Truy ra khách từ một file âm thanh vi phạm

Mỗi file WAV do CloneVoice tạo đều chứa khối thông tin `cvai`, trong đó có **`license_id`** (mã bản quyền) và `installation_id`.

1. Mở file WAV bằng một trình xem dạng hex, hoặc nhờ người hỗ trợ kỹ thuật đọc khối `cvai`, rồi lấy `license_id`.
2. Mã đó là mã nội bộ của key trong cơ sở dữ liệu. Tra bằng lệnh sau (chạy trong `D:\clonevoice\server\license-worker`, thay `<license_id>`):

   ```bash
   npx wrangler d1 execute clonevoice-license --remote --command "SELECT customer, contact, note, status FROM licenses WHERE id = '<license_id>'"
   ```

3. Kết hợp với bản cam kết sử dụng giọng (`cam-ket.txt`) và sổ bằng chứng trên máy khách khi cần làm việc với cơ quan chức năng. Xem `docs/PHAP-LY-CLONE-GIONG.md`.

---

## 9. Phát hành bản app mới

Mỗi lần sửa app và muốn gửi bản mới cho khách, chạy trong `D:\clonevoice`:

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build-portable.ps1 -Offline -Zip
```

- Kết quả: `dist\CloneVoice-Release-win-x64.zip` để gửi khách.
- Script tự đăng ký khóa của bản mới lên máy chủ. Thấy dòng `Release … registered on https://clonevoice-license…` là được.
- Khách đang dùng bản cũ: giải nén bản mới, chép thư mục `data` cũ sang, mở app. App tự lấy giấy phép cho bản mới bằng key đã lưu, **không cần nhập lại key**.
- Thấy cảnh báo `Could not register release…`: kiểm tra mạng rồi chạy lại script. Đừng gửi bản chưa đăng ký, khách sẽ gặp lỗi "Phiên bản app này chưa được nhà phát hành đăng ký".

Bản anh tự dùng (không khóa, giữ dữ liệu ở `dist\CloneVoice\data`):

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build-portable.ps1 -Offline -Plain
```

---

## 10. Khách báo lỗi: tra nhanh

| Khách thấy | Nguyên nhân | Cách xử lý |
|---|---|---|
| "Key không đúng hoặc không tồn tại" | Gõ sai key, hoặc key đã bị xóa | Kiểm tra 5 ký tự cuối trong bảng; gửi lại key hoặc tạo key mới |
| "Key không đúng định dạng" | Thiếu ký tự | Key có dạng `CV-` + 4 nhóm 5 ký tự |
| "Key này đã được kích hoạt trên một máy khác" | Key đang gắn máy khác | Đổi máy thật: **Cấp key mới**. Nghi chia sẻ: hỏi khách |
| "Key này đã bị thu hồi" | Anh đã thu hồi | Tạo key mới nếu khách hợp lệ |
| "Đã quá 14 ngày chưa kiểm tra bản quyền" | Máy không có mạng quá lâu | Nối mạng, mở lại app |
| "Đồng hồ máy tính đang chậm…" | Ngày giờ máy bị chỉnh lùi | Chỉnh lại giờ tự động, nối mạng, mở lại app |
| "Phiên bản app này chưa được nhà phát hành đăng ký" | Bản build chưa đăng ký khóa | Chạy lại script phát hành (mục 9), gửi lại bản mới |
| "Không kết nối được máy chủ bản quyền" | Mất mạng, tường lửa chặn | Kiểm tra mạng; thử mở `https://clonevoice-license.clonevoice-license.workers.dev/health`, phải thấy `{"ok":true}` |
| "Thử quá nhiều lần" | Nhập sai quá 30 lần/giờ | Đợi 1 giờ |

Khi hỗ trợ, nhờ khách gửi **mã máy** (trang Thiết lập, dạng `3417-D6FE`) và **5 ký tự cuối của key**.

---

## 11. Giữ an toàn

- Thư mục `D:\clonevoice\work\license-keys\` chứa khóa ký giấy phép, mật khẩu quản trị và pepper. **Không gửi cho ai, không đưa lên GitHub.** Sao lưu bằng trình quản lý mật khẩu, hoặc file `.7z` có mật khẩu mạnh lưu trên USB.
- Mất `signing-key.jwk.json` hoặc `key-pepper.txt` thì không cấp được giấy phép cho các bản đã bán, và mọi key đã bán không kiểm tra được.
- Lộ `admin-token.txt` thì đổi ngay:
  1. Tạo mật khẩu mới dài, ngẫu nhiên.
  2. Chạy lệnh dưới trong `server\license-worker` rồi dán mật khẩu mới:

     ```bash
     npx wrangler secret put ADMIN_TOKEN
     ```

  3. Ghi mật khẩu mới vào `admin-token.txt`.
- Nên bật **Cloudflare Access** cho `/admin` (xem `server/license-worker/README.md`), để ngoài mật khẩu còn phải đăng nhập bằng email của anh.
