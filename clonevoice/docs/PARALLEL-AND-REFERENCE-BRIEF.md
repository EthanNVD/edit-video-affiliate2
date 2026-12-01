# Brainstorm: tăng tốc tạo nội dung và chuẩn bị mẫu giọng

Ngày: 12/10/2026. Đây là đề xuất thiết kế; bản portable hiện tại vẫn tạo từng đoạn tuần tự. Không chạy thêm suy luận, benchmark hoặc thử nhập file trong lần khảo sát này.

**Cập nhật sau brainstorm:** người dùng chọn ô số 1–20 luồng. Bản 0.2 đã triển khai worker engine riêng, hàng đợi đoạn có thứ tự, giới hạn RAM/tổng luồng CPU, giảm số worker khi không nạp được model và thử lại bằng một worker khi xử lý song song lỗi. Giao diện hiển thị số luồng thực tế; thiết lập thiếu trong dữ liệu cũ mặc định là 1. Code được biên dịch và đóng gói, chưa chạy thử suy luận song song theo yêu cầu dừng thử nghiệm của người dùng. Các đoạn khảo sát bên dưới mô tả bản tuần tự trước thay đổi.

## Hiện trạng đã đọc từ code

- `TextChunker.Split` chia văn bản theo câu/đoạn và giới hạn ký tự, mặc định Core là 250 ký tự mỗi đoạn; dùng thiết lập đã lưu nếu người dùng thay đổi.
- `ApplicationService.GenerateAsync` chờ `SynthesizeAsync` hoàn thành từng đoạn trong vòng `for`, sau đó ghép các WAV theo thứ tự.
- Một `NativeSpeechEngine` quản lý một process server, một model ID, cùng model giữ trong bộ nhớ giữa các đoạn/lượt.
- Thiết lập `Threads` là luồng tính toán của engine cho một đoạn; app chưa có thiết lập số đoạn chạy đồng thời.
- Server audio.cpp được khóa v0.9.1. Luồng server hiện dùng `ServerState` và khóa xử lý theo model. Nhiều HTTP request đến cùng model vẫn chờ nhau.
- v0.9.1 có framework `--parallel-jobs` thử nghiệm, nhưng catalogue model hiện có capacity một; bật cờ không tự cho OmniVoice chạy 2–4 slot.

Nguồn: [server v0.9.1](https://github.com/0xShug0/audio.cpp/blob/v0.9.1/app/server/README.md#experimental-parallel-model-slots), [khóa xử lý model](https://github.com/0xShug0/audio.cpp/blob/v0.9.1/app/server/runtime.cpp#L2165-L2195), [admission capacity](https://github.com/0xShug0/audio.cpp/blob/v0.9.1/app/server/audited_model_slots.h#L16-L43).

## Thiết kế đề xuất cho portable hiện tại

Thêm mục **Số đoạn chạy cùng lúc: Tự động / 1 / 2 / 3 / 4**, giữ mục **Luồng CPU** riêng. Giá trị chọn và số thực tế được hiển thị, ví dụ “Đang dùng 2, đã xong 5/12 đoạn”.

Các worker chạy engine riêng, mỗi worker có process, cổng loopback, cấu hình, model ID và nhật ký riêng. Dùng chung file model trên đĩa nhưng bộ nhớ của model và dữ liệu tính toán trong các process có thể bị nhân lên. Gói portable vẫn dùng cùng binary đã có; không cần thêm Python hoặc SDK ở máy người dùng.

1. Chia văn bản và gán số thứ tự cố định cho các đoạn.
2. Mở tối đa N worker được chọn, giới hạn bởi số đoạn thực tế và tài nguyên khả dụng.
3. Worker rảnh nhận đoạn tiếp theo. Kết quả ghi vào đúng tên/số đoạn, độc lập với thứ tự hoàn thành.
4. Cập nhật tiến độ bằng số đoạn hoàn thành; không dùng thứ tự đoạn đang chạy để giả định tiến độ.
5. Chờ đủ toàn bộ kết quả hợp lệ rồi ghép theo số thứ tự ban đầu.
6. Dừng tác vụ phải dừng tất cả worker và chờ kết thúc trước khi dọn file tạm. Kết quả dở không được công bố.
7. Khi thiếu bộ nhớ, giảm số worker; chỉ tái dùng đoạn đã hoàn tất nếu định dạng và thiết lập phù hợp. Tránh vòng lặp khởi động lại vô hạn.

CPU chia tổng ngân sách luồng cho các worker: chọn 2 worker không có nghĩa mỗi worker đều dùng toàn bộ luồng CPU. GPU cần tính bộ nhớ cho cả weights lẫn dữ liệu tính toán. Không lấy dung lượng GGUF 1,35 GB làm nhu cầu VRAM của một worker.

Chế độ Tự động khởi đầu bảo thủ với 1 worker khi chưa có thông tin bộ nhớ đáng tin cậy. 2 worker là mức tăng đầu tiên khi có tài nguyên; 3–4 dành cho máy đủ bộ nhớ. Đây là hướng triển khai, chưa có bằng chứng tăng tốc trên AMD hiện tại hoặc NVIDIA khác. GPU/CPU đã bận toàn bộ có thể chạy chậm hơn khi tăng worker; không hứa tăng gấp N lần.

## Những cách giảm thời gian khác

- Mẫu giọng ngắn, có lời chép đúng; tránh xử lý lại một mẫu dài cho mỗi đoạn.
- Giữ engine/model đã nạp giữa các lượt như app hiện có.
- Chọn số bước 16 khi ưu tiên tốc độ, 32 khi ưu tiên chất lượng. Hướng dẫn OmniVoice upstream khuyên 16 cho chạy nhanh hơn; chưa có đo lường mới trên app này.
- Trong native v0.9.1, `prepare` xóa cache mẫu giọng mỗi request, và server gọi `prepare` trước từng lượt HTTP. Các đoạn app gửi riêng vì thế chuẩn bị lại mẫu giọng. Giữ cache có khóa theo mẫu hoặc dùng chunking trong một request native là phương án tối ưu engine cần triển khai thêm; không coi tính năng prompt lưu của Python là API đã có trong bản native đang dùng.
- Batch nhiều đoạn với một bộ weights có thể là hướng tối ưu dài hạn, nhưng cần hỗ trợ ở model/native adapter; nhiều request HTTP thông thường không phải batch.

Nguồn: [tham số OmniVoice](https://github.com/k2-fsa/OmniVoice/blob/master/docs/generation-parameters.md), [port OmniVoice v0.9.1](https://github.com/0xShug0/audio.cpp/blob/v0.9.1/docs/models/omnivoice.md), [cache reference trong prepare](https://github.com/0xShug0/audio.cpp/blob/v0.9.1/src/models/omnivoice/session.cpp#L263-L299).

## Mẫu giọng nên chuẩn bị

OmniVoice upstream khuyên **3–10 giây**; mẫu dài hơn làm chậm suy luận và có thể giảm chất lượng clone. Chọn **6–10 giây lời nói rõ ràng** là một mốc thực dụng trong khoảng đó. Đọc tiếng Việt nếu chủ yếu tạo nội dung tiếng Việt; dùng phong cách và cảm xúc muốn giữ ở lời đọc.

| Thuộc tính | Mốc nên dùng |
|---|---|
| Người nói | Một người, giọng rõ, âm lượng ổn định, không nhạc/tiếng người khác |
| Thời lượng | 3–10 giây; gợi ý chọn 6–10 giây có lời nói thực |
| WAV | PCM 16-bit mono 24 kHz là lựa chọn gọn; nguồn 44,1/48 kHz rõ cũng dùng được |
| MP3 | Dùng nguồn rõ, ít nén; 192–320 kbps là gợi ý thực dụng, không phải điều kiện bắt buộc của model |
| Dung lượng | 6–10 giây WAV 24 kHz mono PCM16 khoảng 0,29–0,48 MB; MP3 192 kbps khoảng 0,14–0,24 MB, cộng phần metadata |
| Lời chép | Chép đúng toàn bộ lời nói trong đoạn được chọn; số ký tự phụ thuộc lời nói và tốc độ đọc |

Không cần kéo file lên nhiều MB hoặc thu 1–2 phút để clone. Giới hạn app hiện tại là tối đa 2 phút và 64 MiB cho input; đây là giới hạn chấp nhận file. Dung lượng nhỏ vẫn đủ nếu tiếng nói rõ.

Không có số ký tự bắt buộc của model. Một hoặc hai câu tự nhiên có thể đủ; khoảng 100–200 ký tự chỉ là mốc chuẩn bị ước lượng, không phải tiêu chí đảm bảo chất lượng. Ô lời chép ở UI hiện cho tối đa 4.000 ký tự; lời chép dài không thay thế một mẫu âm thanh rõ.

Ví dụ 122 ký tự để đọc bằng tốc độ tự nhiên rồi chọn đoạn 3–10 giây thích hợp:

> Hôm nay trời mát, tôi đi dạo một vòng quanh khu phố. Khi trở về, tôi pha một tách trà và bắt đầu viết câu chuyện của mình.

Các con số dung lượng ở trên tính từ sample rate/bitrate, không phải kết quả thử nghiệm. Mẫu gốc sạch quan trọng hơn định dạng: chuyển một MP3 đã méo sang WAV không khôi phục phần tiếng đã mất. Tránh khoảng im lặng dài, tiếng vọng phòng, âm bị vỡ và lọc tiếng quá mạnh.

Nguồn về thời lượng/ngôn ngữ: [OmniVoice Voice Cloning Tips](https://github.com/k2-fsa/OmniVoice#voice-cloning). Những mốc định dạng, bitrate, dung lượng và câu ví dụ là đề xuất chuẩn bị mẫu cho app hiện tại.
