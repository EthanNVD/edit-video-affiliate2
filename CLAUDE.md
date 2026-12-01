# aff-video-studio (portable — edit-video-affiliate2)

Edit clip quay thô sản phẩm thành video affiliate TikTok. Claude (app desktop) viết kịch bản và chọn cảnh,
code lo giọng đọc, cắt ghép, hiệu ứng, âm thanh.

- Quy trình và luật nội dung: `.claude/skills/aff-video/SKILL.md` (đọc trước khi làm).
- Định dạng kịch bản: `playbook/script-format.md`.
- Phong cách: `styles/*.json`. Code: `tools/` (`make.py` là lệnh duy nhất).
- Chạy lệnh từ thư mục gốc repo. Windows/Linux, Python 3.11+, ffmpeg có libass.
- Cài lần đầu: `pip install numpy scipy soundfile edge-tts`, rồi `python tools/setup_runtime.py`
  (tải model OmniVoice 1,35 GB + engine audio.cpp + 6 giọng preset, kiểm SHA256),
  rồi `python tools/make.py setup`.
- Giọng mặc định là preset Quốc Bảo, kèm sẵn trong repo — không cần app CloneVoice riêng, không cần ổ D:.
- Thư mục `dau-vao/`, `work/`, `dau-ra/`, `runtime/` là dữ liệu, không đưa vào git.
- Nguồn giọng/engine: mã nguồn CloneVoice đầy đủ trong `clonevoice/` (chỉ để tham chiếu);
  model + engine + file giọng do `setup_runtime.py` tải về theo `tools/runtime_manifest.json`.
