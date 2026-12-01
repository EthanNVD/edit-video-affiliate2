# BRIEF: CloneVoice Portable

Ngày tạo: 12/10/2026. Giai đoạn: brainstorm theo AWF.

**Cập nhật triển khai:** đã có bản `.exe` tự chứa, engine/model và giao diện thật; xem README và USER_GUIDE. `ui-preview.html` giữ làm tham chiếu giai đoạn brainstorm. Shell triển khai bằng C#/.NET 10 WinForms/WebView2; engine AI vẫn là audio.cpp C++.

**Yêu cầu mới đã chốt:** màn hình Clone giọng chỉ lưu hồ sơ giọng vào thư viện, không đọc văn bản; Tạo nội dung là màn hình riêng để chọn giọng đã lưu và đọc văn bản sau. Dừng thử nghiệm bổ sung theo yêu cầu người dùng, hoàn thiện code và gói phát hành.

**Cập nhật đầu vào:** Clone giọng nhận WAV hoặc MP3; app tự giải mã và chuẩn hóa thành WAV để lưu hồ sơ. Nội dung tạo sau vẫn xuất WAV. Các mục khảo sát bên dưới giữ bối cảnh thiết kế ban đầu.

**Cập nhật số luồng:** Tạo nội dung có ô số với mũi tên lên/xuống, chọn **1–20** luồng tạo đoạn đồng thời; mặc định 1. App giới hạn theo số đoạn và bộ nhớ, hiển thị số luồng thực tế rồi ghép WAV theo thứ tự văn bản. Ngân sách tính toán CPU là tùy chỉnh nâng cao riêng. Bối cảnh brainstorm và hướng dẫn giọng mẫu được ghi trong [PARALLEL-AND-REFERENCE-BRIEF.md](PARALLEL-AND-REFERENCE-BRIEF.md).

## 1. Nhu cầu đã xác nhận

- Phần mềm Windows có cửa sổ riêng, giao diện tiếng Việt, thao tác đơn giản.
- Tải giọng mẫu → nhập văn bản → tạo âm thanh bằng giọng mẫu → nghe và lưu.
- Dùng cá nhân, không thương mại.
- Máy hiện tại dùng AMD; cần mang sang máy NVIDIA hoặc chạy CPU.
- Chép cả thư mục sang máy khác, mở một `.exe`; app tự chuẩn bị các thành phần còn thiếu.
- Không bắt người dùng cài Python, Node, Visual Studio hoặc CUDA Toolkit trên máy sử dụng.
- Model và dữ liệu đã tải được mang theo để dùng ngoại tuyến.

Ảnh tham chiếu là bài Facebook giới thiệu audio.cpp cùng ảnh README GitHub, không phải mẫu giao diện phần mềm. Giao diện bên dưới là đề xuất mới, lấy tinh thần trắng, tím nhạt và ít thao tác. Các nhận xét về tốc độ trong bài đăng không được coi là kết quả kiểm thử.

## 2. Giá trị và phạm vi

Một công cụ cá nhân để lưu các giọng mẫu và đọc văn bản bằng giọng đã chọn trên máy tính. Clone ở đây là dùng mẫu giọng khi suy luận và lưu hồ sơ giọng để tái sử dụng, không huấn luyện một mô hình mới cho mỗi người.

Người dùng chính: người viết nội dung hoặc kịch bản muốn tạo lời đọc riêng, dùng một máy hoặc chuyển giữa nhiều máy Windows. Bản đầu tập trung vào một giọng mỗi lượt, một tác vụ đang chạy.

## 3. Hướng kỹ thuật đề xuất

**Ứng dụng C++/Win32 với cửa sổ WebView2, giao diện HTML/CSS/JavaScript đóng gói cùng app, dùng `audiocpp_server` chạy nền trên máy.** Đây là đề xuất triển khai dựa trên việc upstream đã có server native và WebUI; chưa phải kiến trúc đã được kiểm thử.

- Cửa sổ riêng mở giao diện trực tiếp, không yêu cầu người dùng mở trình duyệt.
- Tiến trình engine được app khởi động và quản lý; không bật cửa sổ dòng lệnh.
- Server chỉ lắng nghe tại `127.0.0.1`, chọn cổng trống khi khởi động. Không mở truy cập LAN mặc định.
- Dùng model/session lâu sống để tái dùng giữa các lượt tạo âm thanh; hàng đợi chạy tuần tự.
- Hạn chế nạp nhiều model cùng lúc. Chuyển backend/model qua trạng thái dừng, giải phóng, nạp lại rõ ràng.
- Giữ toàn bộ thư viện giọng trên đĩa. Không dựa riêng vào dữ liệu trong trình duyệt hoặc upload tạm của upstream.
- Runtime giao diện, DLL engine và bộ xử lý CPU được đóng gói sẵn. Node/C++ toolchain chỉ cần trên máy phát triển.

Nguồn: [WebUI upstream](https://github.com/0xShug0/audio.cpp/blob/main/webui/README.md), [server API](https://github.com/0xShug0/audio.cpp/blob/main/app/server/README.md).

### Chọn model

| Model | Vai trò đề xuất | Giới hạn hiện tại |
|---|---|---|
| OmniVoice GGUF Q8 | Ứng viên cho bản đầu: clone từ WAV, đọc văn bản và chia đoạn | Weights CC-BY-NC, phù hợp nhu cầu cá nhân đã xác nhận. Cần đo chất lượng tiếng Việt, RAM/VRAM và tốc độ trên từng backend. |
| VieNeu-TTS v3 Turbo | Cân nhắc preset/voice package về sau | Port hiện thiếu CAM++ để tạo speaker embedding từ WAV bất kỳ; chưa chọn làm đường clone tự do thuần native. |
| VoxCPM2 | Phương án mở rộng nếu cần model khác hoặc mục đích thương mại | Có tiếng Việt và native WAV clone, nhưng model lớn hơn; phải kiểm thử trước khi đưa vào app. |

OmniVoice Q8 hiện khoảng 1,35 GB **dung lượng file**; không dùng con số này để suy ra yêu cầu bộ nhớ. Giọng tham chiếu dùng WAV; nội dung lời nói trong mẫu là trường tùy chọn của engine, UI nên cho nhập để thử cải thiện độ ổn định. Chọn bộ model chỉ sau khi thử cùng một mẫu giọng và cùng văn bản trên CPU/GPU.

Nguồn: [OmniVoice native](https://github.com/0xShug0/audio.cpp/blob/main/docs/models/omnivoice.md), [giấy phép OmniVoice](https://huggingface.co/k2-fsa/OmniVoice#license), [GGUF OmniVoice](https://huggingface.co/audio-cpp/audio.cpp-gguf/tree/main/OmniVoice-GGUF), [VieNeu native](https://github.com/0xShug0/audio.cpp/blob/main/docs/community_models/vieneu_v3_turbo.md), [VoxCPM2](https://huggingface.co/openbmb/VoxCPM2).

## 4. Portable và tự chuẩn bị

Mục tiêu phát hành: Windows x64, thử trên Windows 10/11. Không hứa hỗ trợ mọi CPU, GPU hoặc phiên bản Windows khi chưa kiểm thử.

### Hai cách phân phối

1. **Gói tải lần đầu:** cửa sổ app, bộ chạy giao diện và engine CPU đã có; app tải model và gói GPU phù hợp nếu thiếu. Cần mạng cho phần tải còn thiếu.
2. **Gói dùng offline:** toàn bộ các thành phần trên cùng model và gói GPU đã tải. Chép thư mục này sang máy khác và nhận lại phần cứng khi mở.

Trong cả hai cách, người dùng mở `CloneVoice.exe`. Nếu phân phối bằng một file tự giải nén, file đó phải bung thành thư mục trước khi chạy. Không gọi gói portable là một file độc lập có thể chứa model mà không cần giải nén.

### Lần mở đầu

1. Kiểm tra Windows/kiến trúc máy, quyền ghi và dung lượng trống trong thư mục app.
2. Tìm runtime và model đã có; kiểm tra manifest, phiên bản và checksum.
3. Liệt kê thiết bị bằng engine; xác nhận CPU hoạt động trước.
4. Chọn backend được hỗ trợ; chạy bài thử model ngắn trước khi đánh dấu GPU sẵn sàng.
5. Tải thành phần còn thiếu từ danh sách nguồn/phiên bản cố định; hiển thị dung lượng và tiến độ thực. Tải tiếp khi mất mạng, ghi vào file tạm rồi đổi tên sau kiểm tra.
6. Nạp model và chuyển sang màn hình tạo giọng đọc. Nếu GPU không dùng được, chuyển CPU và nói rõ thiết bị đang chạy.

### Những thành phần mang theo

```text
CloneVoice/
  CloneVoice.exe
  app/                     # giao diện và tài nguyên
  runtime/webview2/         # runtime giao diện đi kèm
  engines/cpu/              # bản CPU portable và DLL cần thiết
  engines/vulkan/           # gói GPU tùy chọn
  engines/cuda/             # gói NVIDIA tùy chọn, runtime DLL đi kèm
  models/                   # model + manifest + license
  data/voices/              # giọng WAV + thông tin + transcript
  data/projects/            # văn bản và cài đặt
  data/outputs/             # âm thanh đã tạo
  data/settings.json
  data/logs/
  downloads/                # tải dở, có thể tiếp tục
  licenses/
```

- Lưu đường dẫn tương đối trong dữ liệu. Tạo đường dẫn tuyệt đối cho engine khi app khởi động; không lưu cứng ổ đĩa của máy cũ.
- Cài đặt CPU/GPU theo máy được nhận lại sau khi chuyển máy; giọng và dự án giữ nguyên.
- WebView2 Fixed Version đi kèm cho phép app dùng runtime riêng. Theo Microsoft, runtime này tăng dung lượng hơn 250 MB; cần cập nhật cùng app. Trên Windows 10 cần xử lý quyền truy cập thư mục theo hướng dẫn; không chạy trực tiếp từ UNC/network share.
- Chỉ thay đổi dữ liệu/quyền cần thiết trong thư mục app; báo rõ nếu thư mục không ghi được để người dùng chọn nơi khác.
- Không cần CUDA Toolkit trên máy dùng khi runtime DLL đã đóng gói. Driver GPU là thành phần của máy: không thể bảo đảm mang theo như model; nếu chưa đáp ứng thì CPU là lựa chọn dùng ngay sau khi model sẵn sàng.

Nguồn: [đóng gói audio.cpp trên Windows](https://github.com/0xShug0/audio.cpp/blob/main/docs/build/windows.md), [phân phối WebView2](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution).

## 5. CPU/GPU linh hoạt

| Chế độ người dùng | Cách app chọn | Điều kiện nghiệm thu |
|---|---|---|
| Tự động | NVIDIA CUDA nếu tương thích và bài thử đạt; GPU Vulkan nếu đã kiểm chứng; còn lại CPU | Hiển thị backend thực tế, không chỉ tên card được phát hiện. |
| CPU | Engine baseline portable; thêm bản AVX2 để tăng tốc trên máy phù hợp | Chạy trên máy không có GPU hỗ trợ, không dùng lệnh CPU riêng của máy build. |
| NVIDIA | Gói CUDA đúng GPU và phiên bản driver; có thể dùng Vulkan nếu đã thử đạt | Kiểm tra tương thích trước tải/nạp, không coi mọi NVIDIA đều tương thích với một gói CUDA. |
| AMD | Thử Vulkan trước; HIP là tùy chọn về sau cho card hỗ trợ | RX 580 máy hiện tại phải thử thực tế; không chọn HIP mặc định cho card này. |

Hỗ trợ backend của framework không bảo đảm mọi model đều chạy tốt hoặc nhanh hơn CPU. Chỉ bật GPU cho một cặp model/backend sau khi kiểm thử. Nếu thất bại, giữ thông tin lỗi chẩn đoán và cho tiếp tục bằng CPU; không giả báo thành công hoặc âm thầm mất kết quả.

Nguồn: [Windows CPU profiles và GPU runtime](https://github.com/0xShug0/audio.cpp/blob/main/docs/build/windows.md), [HIP limitations](https://github.com/0xShug0/audio.cpp/blob/main/docs/build/HIP.md).

## 6. Giao diện đề xuất

Ba mục bên trái: **Tạo giọng đọc**, **Giọng của tôi**, **Thiết lập**.

### Tạo giọng đọc

1. **Chọn giọng:** chọn giọng đã lưu hoặc thêm WAV; nghe lại mẫu; đặt tên; nhập lời nói trong mẫu nếu có.
2. **Nhập nội dung:** vùng văn bản lớn, bộ đếm ký tự, tùy chọn tốc độ đọc đơn giản. Chia nội dung dài ở ranh giới câu/đoạn, cho xem tiến độ từng đoạn thực tế.
3. **Tạo và nghe:** nút chính “Tạo giọng đọc”, nút dừng khi có tác vụ; kết quả có nghe/tạm dừng, lưu WAV và mở thư mục.

Bên phải hoặc bên dưới khi cửa sổ nhỏ: chế độ chạy, model đang chọn và trạng thái. Chỉ đưa các thông số sâu vào mục “Nâng cao”. Không hiện chi tiết toolchain/API trong luồng dùng hàng ngày.

### Giọng của tôi

Danh sách giọng đã lưu có tên, nghe mẫu và dùng giọng. Lưu WAV cùng metadata trên đĩa; giọng không phụ thuộc file nguồn ban đầu sau khi đã import. Cho xuất/nhập một thư mục giọng ở giai đoạn mở rộng.

### Thiết lập

Tự động/CPU/NVIDIA/AMD, thư mục dữ liệu, model đã tải, trạng thái thành phần portable. Tên card và bộ nhớ chỉ hiện khi đo được; giá trị chưa đo được ghi rõ chưa xác định.

### Trạng thái và khả năng tiếp cận

Phân biệt: chưa có model → đang tải → đang nạp → sẵn sàng → đang tạo → hoàn tất/dừng/lỗi. Nút nghe/lưu chỉ hoạt động khi có file thực. Nhãn input rõ, thao tác được bằng bàn phím, focus dễ thấy, không dùng màu làm dấu hiệu duy nhất. Bản preview luôn ghi rõ chưa kết nối audio.cpp.

## 7. Bản đầu và mở rộng

### Bắt buộc để có bản dùng được

- [ ] Cửa sổ Windows riêng, giao diện tiếng Việt.
- [ ] Nhập WAV, nghe mẫu và lưu hồ sơ giọng.
- [ ] Nhập văn bản, clone + TTS bằng model đã thử đạt.
- [ ] Nghe kết quả thật, xuất WAV.
- [ ] Engine lâu sống, hàng đợi một tác vụ, chia văn bản dài và ghép âm thanh có kiểm tra.
- [ ] Chọn tự động/CPU/GPU, CPU fallback rõ ràng.
- [ ] Portable CPU, runtime giao diện, tải model/gói GPU có kiểm tra và tiếp tục tải.
- [ ] Chuyển thư mục app sang máy khác vẫn tìm thấy model, giọng và kết quả.
- [ ] Dừng tác vụ, thông báo lỗi dễ hiểu, không ghi kết quả chưa hoàn chỉnh thành file hoàn tất.

### Làm sau

- [ ] Nhập MP3/video và tự chuyển sang WAV; xuất MP3 cần module encode phù hợp.
- [ ] Thu âm trực tiếp; tự nhận diện lời nói trong mẫu để điền transcript.
- [ ] Import TXT, tạo hàng loạt, nhiều giọng trong một kịch bản.
- [ ] Thêm VoxCPM2, VieNeu sau khi đường clone và frontend tiếng Việt đủ native.
- [ ] AMD HIP cho phần cứng đã kiểm chứng.
- [ ] Bộ cập nhật app/runtime, xuất/nhập thư viện giọng và dự án.

Không đưa tài khoản, cloud, xử lý phụ đề hoặc huấn luyện model vào bản đầu.

## 8. Máy phát triển và tính khả thi

Kiểm tra chỉ đọc trên máy hiện tại:

- Intel Core i5-10400F, 12 luồng logic.
- AMD Radeon RX 580 2048SP, registry báo VRAM 8 GiB.
- .NET báo khoảng 15,92 GiB bộ nhớ khả dụng; chưa xác nhận RAM lắp đặt do truy vấn WMI bị từ chối.
- Có Git, Node và npm. Chưa thấy CMake/Ninja/MSVC tại PATH/các vị trí thông dụng đã kiểm tra.

Phần giao diện và lưu hồ sơ giọng có độ phức tạp thấp. Tích hợp native server, đóng gói portable và tải thành phần tự động có độ phức tạp trung bình. Clone tốt trên nhiều GPU, phục hồi lỗi và kiểm chứng chất lượng âm thanh là phần cần thử nghiệm. Chưa ước lượng tốc độ hoặc thời gian hoàn thành từ thông tin quảng bá.

Chỉ máy phát triển cần công cụ build nếu tự biên dịch. Có thể thử các engine prebuilt trước khi quyết định bộ công cụ. Không có bộ công cụ C++ trên máy hiện tại không phải yêu cầu cài đặt trên máy người dùng cuối.

## 9. Nghiên cứu có căn cứ

Đã khảo sát repo do người dùng cung cấp và tài liệu chính thức có liên quan; không thực hiện khảo sát thị trường/đối thủ diện rộng vì mục tiêu là công cụ cá nhân.

| Nền tảng có sẵn | Điểm hữu ích | Phần app của mình cần bổ sung |
|---|---|---|
| audio.cpp WebUI | Native server, model manager, nhiều model và tác vụ | Cửa sổ Windows, luồng clone/TTS tiếng Việt gọn, portable và dữ liệu chuyển máy |
| OmniVoice trong audio.cpp | WAV cloning và long-form chunking | Kiểm chứng tiếng Việt/CPU/Vulkan, UI hồ sơ giọng và quản lý tác vụ |
| VieNeu trong audio.cpp | Model nhỏ, tiếng Việt/Anh | CAM++ để clone WAV tự do; packaging frontend SEA-G2P |

Chi tiết nguồn và giới hạn: `RESEARCH.md`.

## 10. Bước tiếp theo

Brief này là đầu vào cho `/plan`, sau đó triển khai theo thứ tự:

1. Thử một câu tiếng Việt với một WAV mẫu trên CPU; xác minh âm thanh thật, model/engine/license và mức bộ nhớ.
2. Thử cùng đầu vào trên Vulkan RX 580; giữ CPU nếu chưa đạt. Thử CUDA trên máy NVIDIA khi có máy đó.
3. Chốt release/commit, checksum model và gói engine đã thử; không tự cập nhật theo nhánh `main` ở máy dùng.
4. Làm desktop shell, nối giao diện, lưu giọng xuống thư mục portable.
5. Thêm tự chuẩn bị và đóng gói; nghiệm thu trên máy sạch không có Python/Node/Visual Studio/CUDA Toolkit.
6. Thử chuyển ổ đĩa/thư mục có dấu và khoảng trắng, chạy offline có model, mất mạng khi tải, GPU thiếu/driver không phù hợp, CPU thiếu AVX2, thiếu dung lượng và lỗi engine.

Không xem việc mở được preview hoặc phát được WAV mẫu là bằng chứng clone/TTS, hiệu năng GPU hay portable `.exe` đã hoàn thành.
