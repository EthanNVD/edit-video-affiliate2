"""Tải 1 lần các thành phần giọng đọc cho repo này (chạy 1 lần trên máy mới).

    python tools/setup_runtime.py

Tải gì (đều kiểm SHA256, tải lại nếu thiếu/sai):
- Model OmniVoice Q8 (~1,35 GB, HuggingFace) -> runtime/models/OmniVoice-GGUF/
- Engine audio.cpp v0.9.1 (Windows: Vulkan + CPU; Linux: CPU) -> runtime/engines/<backend>/
- 6 giọng preset tiếng Việt (Quốc Bảo, Hà My, Thu Trang, Bà Ngọc, Minh Khôi, Ông Hùng)
  từ repo clonevoice (commit đã ghim) -> runtime/voices/<id>/reference.wav + voice.json

Sau đó `python tools/make.py setup` rồi render như thường. Không cần app CloneVoice
riêng, không cần ổ D:. Chạy lại lệnh này bất cứ lúc nào để kiểm tra/bổ sung đồ thiếu.
Chỉ dùng thư viện chuẩn Python, tôn trọng proxy trong biến môi trường.
"""

import hashlib
import json
import platform
import shutil
import sys
import tarfile
import tempfile
import urllib.request
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RUNTIME = ROOT / "runtime"
MANIFEST = json.loads((Path(__file__).resolve().parent / "runtime_manifest.json").read_text(encoding="utf-8"))


def sha256_of(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def download(url: str, dest: Path, expect_sha256: str, expect_size: int | None = None) -> None:
    if dest.exists() and sha256_of(dest) == expect_sha256:
        print(f"  có sẵn, đúng SHA256: {dest.name}")
        return
    dest.parent.mkdir(parents=True, exist_ok=True)
    tmp = dest.with_suffix(dest.suffix + ".part")
    print(f"  tải {url}")
    req = urllib.request.Request(url, headers={"User-Agent": "edit-video-affiliate2-setup/1.0"})
    try:
        with urllib.request.urlopen(req, timeout=120) as r, tmp.open("wb") as f:
            total = int(r.headers.get("Content-Length") or 0)
            done = 0
            while True:
                chunk = r.read(1 << 20)
                if not chunk:
                    break
                f.write(chunk)
                done += len(chunk)
                if total:
                    print(f"\r    {done / 1048576:.0f}/{total / 1048576:.0f} MB", end="", flush=True)
            print()
    except Exception as e:
        tmp.unlink(missing_ok=True)
        raise RuntimeError(f"Tải thất bại {url}: {e}") from e
    got = sha256_of(tmp)
    if got != expect_sha256:
        tmp.unlink(missing_ok=True)
        raise RuntimeError(f"SHA256 sai cho {dest.name}: got {got}, want {expect_sha256}")
    if expect_size is not None and tmp.stat().st_size != expect_size:
        tmp.unlink(missing_ok=True)
        raise RuntimeError(f"Kích thước sai cho {dest.name}: got {tmp.stat().st_size}, want {expect_size}")
    tmp.replace(dest)
    print(f"  xong: {dest.name} ({dest.stat().st_size / 1048576:.1f} MB)")


def extract_engine(archive: Path, backend_dir: Path, system: str) -> None:
    marker = backend_dir / ".extracted-ok"
    server = backend_dir / MANIFEST["server_binary"][system]
    if marker.exists() and server.exists():
        print(f"  engine {backend_dir.name} đã giải nén")
        return
    print(f"  giải nén {archive.name} -> {backend_dir}")
    backend_dir.mkdir(parents=True, exist_ok=True)
    if archive.suffix == ".zip":
        with zipfile.ZipFile(archive) as z:
            z.extractall(backend_dir)
    else:
        with tarfile.open(archive, "r:*") as t:
            t.extractall(backend_dir, filter="data")
    if system == "linux" and server.exists():
        server.chmod(0o755)
    if not server.exists():
        raise RuntimeError(f"Không thấy {server} sau khi giải nén {archive.name}")
    marker.write_text("ok", encoding="utf-8")


def main() -> None:
    system = platform.system().lower()
    if system not in ("windows", "linux"):
        print(f"Hệ điều hành {platform.system()} chưa hỗ trợ (chỉ Windows/Linux).")
        sys.exit(1)
    print(f"setup_runtime: {platform.system()} ({platform.machine()}), runtime ở {RUNTIME}")

    # 1. Model
    print("1) Model OmniVoice Q8")
    m = MANIFEST["model"]
    model_path = RUNTIME / m["dest"]
    download(m["url"], model_path, m["sha256"], m["size"])

    # 2. Engine
    print("2) Engine audio.cpp", MANIFEST["engine_version"])
    backends = ["vulkan", "cpu"] if system == "windows" else ["cpu"]
    dl_dir = RUNTIME / "downloads"
    for backend in backends:
        e = MANIFEST["engines"][system][backend]
        archive = dl_dir / e["url"].rsplit("/", 1)[-1]
        download(e["url"], archive, e["sha256"], e["size"])
        extract_engine(archive, RUNTIME / "engines" / backend, system)

    # 3. Giọng preset
    print("3) Giọng preset (6 giọng)")
    base = f"https://raw.githubusercontent.com/EthanNVD/clonevoice/{MANIFEST['clonevoice_commit']}/src/CloneVoice.App/presets/voices/"
    for v in MANIFEST["voices"]:
        vdir = RUNTIME / "voices" / v["id"]
        vdir.mkdir(parents=True, exist_ok=True)
        download(base + v["file"], vdir / "reference.wav", v["sha256"])
        (vdir / "voice.json").write_text(
            json.dumps({"name": v["name"], "transcript": v["transcript"]}, ensure_ascii=False, indent=2),
            encoding="utf-8",
        )
        print(f"  giọng {v['name']} ({v['description']})")

    print()
    print("setup_runtime xong. Tiếp theo:")
    print("  python tools/make.py setup")
    print("  python tools/make.py render \"work/<Sản phẩm>/<clip>\"")
    print("Giọng mặc định: Quốc Bảo (nam trung niên). Đổi giọng bằng \"voice\" trong script.json.")


if __name__ == "__main__":
    main()
