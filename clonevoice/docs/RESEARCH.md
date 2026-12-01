# Khảo sát audio.cpp cho CloneVoice Portable

Ngày kiểm tra: 12/10/2026. Nguồn chính: repo upstream và tài liệu/model card chính thức. Nhánh `main` có thể thay đổi; lúc triển khai phải khóa phiên bản đã thử. Chưa chạy suy luận hay benchmark trên máy này.

## Native runtime và server

audio.cpp có C++ engine, CLI, server và WebUI. WebUI là SPA được embed vào server; Node cần lúc build UI, không cần để chạy binary đã build. Server có HTTP speech API và phiên dùng lại; WAV là đầu ra đơn giản cho bản đầu. MP3 cần frontend/module encode phù hợp. Upload tạm của WebUI không thay thế thư viện giọng lâu dài.

Nguồn: [README](https://github.com/0xShug0/audio.cpp), [WebUI](https://github.com/0xShug0/audio.cpp/blob/main/webui/README.md), [server README](https://github.com/0xShug0/audio.cpp/blob/main/app/server/README.md).

## OmniVoice

Port native nhận văn bản, `voice-ref` WAV và `reference-text` tùy chọn. Có long-form chunking; streaming của port phát từng đoạn đã tổng hợp, không phải native streaming theo frame. Gói Q8 khoảng 1,35 GB trên kho GGUF lúc khảo sát; số này là dung lượng file. Model weights CC-BY-NC, code Apache-2.0. Người dùng đã xác nhận chỉ dùng cá nhân, phi thương mại; đây là ứng viên ban đầu, chất lượng và yêu cầu bộ nhớ còn phải thử.

Nguồn: [OmniVoice port](https://github.com/0xShug0/audio.cpp/blob/main/docs/models/omnivoice.md), [model license](https://huggingface.co/k2-fsa/OmniVoice#license), [GGUF files](https://huggingface.co/audio-cpp/audio.cpp-gguf/tree/main/OmniVoice-GGUF).

## VieNeu-TTS v3 Turbo

Port hiện hỗ trợ CPU/CUDA và WAV tham chiếu, nhưng thiếu CAM++ speaker encoder. Cần `speaker_embedding_file` 192 số thực từ ngoài; tài liệu mô tả tạo bằng Python engine. Nếu không có, embedding bằng zero và giọng không khớp. Input cần phoneme hoặc frontend SEA-G2P native kèm DLL/dictionary. Vì vậy chưa dùng VieNeu làm giải pháp clone WAV bất kỳ thuần native với port hiện tại. Preset/voice package có thể là hướng riêng; model Q8 khoảng 188 MB. Giấy phép model Apache-2.0.

Nguồn: [VieNeu port](https://github.com/0xShug0/audio.cpp/blob/main/docs/community_models/vieneu_v3_turbo.md), [model card](https://huggingface.co/pnnbao-ump/VieNeu-TTS-v3-Turbo).

## Phương án thay thế: VoxCPM2

Model card công bố tiếng Việt, Apache-2.0 và cho phép thương mại. Port native có clone qua WAV và reference transcript tùy chọn; không cần CAM++ như VieNeu. Gói Q8 khoảng 2,96 GB, lớn hơn OmniVoice. Port không cung cấp denoise như upstream; cần mẫu sạch. Chưa chọn làm model mặc định vì nhu cầu phi thương mại đã xác nhận và cần kiểm thử chi phí bộ nhớ/tốc độ.

Nguồn: [model card](https://huggingface.co/openbmb/VoxCPM2), [TTS integration](https://github.com/0xShug0/audio.cpp/blob/main/docs/tts.md#voxcpm2), [GGUF files](https://huggingface.co/audio-cpp/audio.cpp-gguf/tree/main/VoxCPM2-GGUF).

## GPU và phát hành portable

Windows có CPU/Vulkan/CUDA packages. Vulkan cần driver phù hợp; CUDA pack cần GPU/driver đúng với bản pack, không thể coi một CUDA pack tương thích mọi NVIDIA. DLL runtime có thể đóng gói, nên người dùng không cần SDK/build tools. CPU profile `portable` dùng baseline, tránh lệnh đặc thù máy build. Framework cảnh báo mức bao phủ model/tối ưu ngoài CUDA có thể thấp hơn. HIP cần kiểm tra card và có các giới hạn riêng; không phù hợp làm lựa chọn mặc định cho RX 580 hiện tại.

Nguồn: [Windows build/package](https://github.com/0xShug0/audio.cpp/blob/main/docs/build/windows.md), [HIP](https://github.com/0xShug0/audio.cpp/blob/main/docs/build/HIP.md), [HIP distribution](https://github.com/0xShug0/audio.cpp/blob/main/docs/build/windows-hip-distribution.md).

## Cửa sổ desktop

Một shell Win32/C++ dùng WebView2 là suy luận thiết kế, chưa phải tính năng desktop window đã xác nhận của upstream. Fixed Version runtime có thể đóng gói với app và không phụ thuộc runtime cài sẵn. Microsoft ghi dung lượng hơn 250 MB, việc cập nhật do app quản lý, yêu cầu quyền thư mục ở một số cấu hình Windows 10 và không chạy từ UNC/network location. Cần nghiệm thu trên thư mục cục bộ có quyền ghi.

Nguồn: [Microsoft WebView2 distribution](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution).

## Các kết luận chưa được kiểm chứng

- OmniVoice Q8 có chạy ổn/nhanh trên Vulkan RX 580 hay không.
- RAM/VRAM tối thiểu thực tế, thời gian nạp và tốc độ đọc tiếng Việt.
- Chất lượng clone với giọng cụ thể của người dùng.
- Tính portable của gói cuối trên Windows sạch, CPU cũ và GPU/driver khác.
- Binary prebuilt đã chọn có đầy đủ native model manager và model family cần dùng không.

Không sao chép khẳng định tốc độ từ bài Facebook hoặc benchmark model khác để quảng bá app.
