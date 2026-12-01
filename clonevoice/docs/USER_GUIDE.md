# Hướng dẫn sử dụng CloneVoice 0.5

CloneVoice đọc văn bản thành giọng nói ngay trên máy tính của bạn: dùng giọng có sẵn, giọng Microsoft của Windows, hoặc giọng bạn tự clone từ một bản thu ngắn. Không cần cài Python, .NET hay CUDA; giải nén thư mục rồi mở `CloneVoice.exe`.

## 1. Kích hoạt bản quyền

- Lần đầu mở app sẽ hiện ô **Nhập key bản quyền**. Nhập key dạng `CV-XXXXX-XXXXX-XXXXX-XXXXX` rồi bấm **Kích hoạt** (cần mạng).
- **Mỗi key dùng cho một máy tính.** Key đã kích hoạt trên máy này sẽ không dùng được trên máy khác.
- Sau khi kích hoạt, app tự kiểm tra lại bản quyền **mỗi 3 ngày** khi có mạng và chạy được **offline tối đa 14 ngày**. Quá 14 ngày chưa kiểm tra thì app tạm dừng tạo nội dung đến khi có mạng lại.
- Trạng thái bản quyền (key, mã máy, ngày kiểm tra tiếp) xem ở trang **Thiết lập**.
- Thay RAM, ổ phụ hay cài lại Windows thường **không** cần kích hoạt lại.
- **Đổi sang máy khác:** liên hệ người bán kèm **mã máy** để được cấp key mới; key cũ sẽ bị thu hồi. Bạn có thể chép theo thư mục `data` (giọng, kế hoạch, bản thu) sang máy mới và dùng tiếp sau khi nhập key mới.
- Không chỉnh lùi đồng hồ máy tính: app sẽ yêu cầu kiểm tra bản quyền online.

## 2. Chọn giọng

**Giọng có sẵn (tiếng Việt):** Hà My, Thu Trang, Bà Ngọc, Minh Khôi, Quốc Bảo, Ông Hùng. Đây là giọng tổng hợp bằng AI, không phải giọng của người thật, dùng được ngay và không cần ký cam kết.

**Giọng Microsoft (Windows):** David, Zira, Mark (tiếng Anh), và **Microsoft An** (tiếng Việt). Nếu máy chưa có giọng tiếng Việt, vào **Thư viện giọng** → bấm **Cài giọng tiếng Việt** và đồng ý quyền quản trị khi Windows hỏi. Giọng Microsoft chạy rất nhanh, kể cả trên máy không có card đồ họa.

**Clone giọng của bạn** (trang **Clone giọng**):
1. Chọn bản thu WAV hoặc MP3 **5–10 giây**, một người nói, không nhạc nền.
2. Đặt tên giọng và **chép đúng từng chữ** người nói đọc trong bản thu (bắt buộc).
3. Đọc và tích **"Tôi đã đọc và đồng ý Cam kết sử dụng giọng nói"**.
4. Bấm **Clone & lưu vào thư viện**.

Chỉ clone giọng của chính bạn hoặc giọng đã được chủ giọng đồng ý. Không dùng giọng để lừa đảo, giả danh hay vi phạm pháp luật. Bản cam kết đã đồng ý của mỗi giọng xem được bằng nút **Xem bản cam kết** trong Thư viện giọng.

## 3. Tạo nội dung

Trang **Tạo nội dung**: chọn giọng, nhập văn bản, bấm **Tạo giọng đọc**. Văn bản dài được tự chia đoạn và ghép lại thành một file WAV. Thẻ **Chế độ chạy** chọn thiết bị (Tự động, CPU, NVIDIA, AMD) và chất lượng:
- **Nhanh:** 8 bước.
- **Cân bằng:** 16 bước, khuyên dùng trên CPU.
- **Chất lượng cao:** 32 bước.

## 4. Kế hoạch: tạo nhiều kịch bản

Trang **Kế hoạch**:
- **Thêm từng kịch bản:** nhập tên và nội dung, bấm **Thêm vào bảng**.
- **Thêm nhiều file:** bấm **Chọn file…** hoặc **Chọn thư mục…**. Mỗi file `.txt` là một kịch bản; mỗi file `.srt` là một bản lồng tiếng khớp mốc thời gian phụ đề. Các file được xếp theo tên (Tập 2 trước Tập 10) và dùng chung giọng, tốc độ đã chọn.
- Tích **Chạy ngay sau khi thêm** để thêm xong là chạy luôn.
- Trong lúc kế hoạch đang chạy vẫn thêm, sửa, xóa hay đổi thứ tự được các mục chưa chạy.
- Mỗi mục xong có nút **Nghe** và **Lưu WAV**. Mục lỗi bấm ↻ để thử lại.

**Lồng tiếng theo SRT:** mỗi câu bắt đầu đúng mốc thời gian. Câu dài được đọc lấn sang khoảng trống trước câu sau; nếu vẫn không vừa thì được đọc nhanh hơn cho vừa. File WAV dài đúng bằng mốc cuối của phụ đề.

## 5. Nội dung do AI tạo ra

Mỗi file WAV có ghi thông tin máy đọc được rằng đây là âm thanh do AI tạo ra, kèm mã nhận diện bản quyền, theo Luật Trí tuệ nhân tạo. Khi đăng nội dung mô phỏng giọng người thật, hãy ghi rõ đây là nội dung tạo bằng AI. Không xóa hay sửa các thông tin này.

## 6. Khi gặp sự cố

- Nhật ký nằm ở `data\logs` (`app.log`, `license.log`, `engine-worker-01.log`).
- Trên CPU, tạo giọng clone chậm (vài phút cho một câu); dùng card đồ họa NVIDIA hoặc AMD, hoặc giọng Microsoft, sẽ nhanh hơn nhiều.
- Báo lỗi bản quyền: gửi người bán **mã máy** ở trang Thiết lập.
