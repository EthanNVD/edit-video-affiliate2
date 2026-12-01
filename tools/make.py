"""Lệnh duy nhất của aff-video-studio.

  python tools/make.py setup                 # tạo SFX/nhạc, chép font (chạy 1 lần)
  python tools/make.py scan                  # liệt kê clip trong dau-vao/ chưa có video ở dau-ra/
  python tools/make.py new <clip.mp4>        # tạo dự án trong work/, xuất ảnh lưới để Claude xem cảnh
  python tools/make.py render <work/SP/clip> # dựng video từ script.json
  python tools/make.py render-all            # dựng mọi dự án đã có script.json mà chưa có video
"""
import json
import shutil
import subprocess
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import render  # noqa: E402
import sfx  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]
IN, WORK, OUT = ROOT / "dau-vao", ROOT / "work", ROOT / "dau-ra"
VIDEO_EXT = {".mp4", ".mov", ".m4v", ".mkv"}
FONTS = ["seguibl.ttf", "segoeuib.ttf", "seguisym.ttf", "arialbd.ttf", "arial.ttf"]


def _find_bold_font():
    """Tìm 1 font đậm dùng cho ảnh lưới (new) và phụ đề fallback. Windows: Arial Bold
    trong C:/Windows/Fonts. Linux: DejaVu Sans Bold trong thư mục font hệ thống."""
    candidates = [Path("C:/Windows/Fonts/arialbd.ttf")]
    for base in ("/usr/share/fonts", "/usr/local/share/fonts", str(Path.home() / ".fonts")):
        candidates.append(Path(base) / "truetype/dejavu/DejaVuSans-Bold.ttf")
    for c in candidates:
        if c.exists():
            return c
    return None


def setup():
    sfx.main()
    fdir = ROOT / "assets" / "fonts"
    fdir.mkdir(parents=True, exist_ok=True)
    for f in FONTS:
        src = Path("C:/Windows/Fonts") / f
        if src.exists() and not (fdir / f).exists():
            shutil.copy(src, fdir / f)
    if not (fdir / "arialbd.ttf").exists():
        bold = _find_bold_font()
        if bold is not None:
            shutil.copy(bold, fdir / "arialbd.ttf")
            print(f"font: dùng {bold} làm arialbd.ttf")
        else:
            print("font: không tìm thấy font đậm, libass sẽ dùng font mặc định của hệ thống")
    print("setup xong")


def clips():
    for d in sorted(p for p in IN.iterdir() if p.is_dir()):
        for c in sorted(d.iterdir()):
            if c.suffix.lower() in VIDEO_EXT:
                yield d.name, c


def scan():
    todo = 0
    for product, c in clips():
        proj = WORK / product / c.stem
        done = (OUT / product / f"{c.stem}.mp4").exists()
        state = "XONG" if done else ("có kịch bản" if (proj / "script.json").exists() else "CHƯA LÀM")
        todo += not done
        print(f"[{state}] {product} / {c.name}")
    print(f"Còn {todo} clip cần làm")


def new(clip):
    clip = Path(clip).resolve()
    product = clip.parent.name
    proj = WORK / product / clip.stem
    proj.mkdir(parents=True, exist_ok=True)
    dur = render.probe_duration(clip)
    font = ROOT / "assets" / "fonts" / "arialbd.ttf"
    if not font.exists():
        font = _find_bold_font()
    if font is None:
        raise RuntimeError("Không tìm thấy font đậm (arialbd.ttf) — chạy `python tools/make.py setup` trước")
    shutil.copy(font, proj / "f.ttf")
    # ảnh lưới 2 khung/giây, có ghi giây để chọn cảnh
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(clip), "-vf",
                    "fps=2,scale=180:320,drawtext=fontfile=f.ttf:text='%{pts\\:hms}':x=4:y=4:fontsize=20:"
                    "fontcolor=yellow:box=1:boxcolor=black@0.6,tile=10x8",
                    "-frames:v", "1", "sheet.jpg"], cwd=proj, check=True)
    if dur > 40:
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-ss", "40", "-i", str(clip), "-vf",
                        "fps=2,scale=180:320,drawtext=fontfile=f.ttf:text='%{pts\\:hms}':x=4:y=4:fontsize=20:"
                        "fontcolor=yellow:box=1:boxcolor=black@0.6,tile=10x8",
                        "-frames:v", "1", "sheet2.jpg"], cwd=proj, check=True)
    (proj / "f.ttf").unlink()
    info = clip.parent / "info.txt"
    meta = {"product": product, "source": str(clip), "duration": round(dur, 2),
            "info": info.read_text(encoding="utf-8") if info.exists() else ""}
    (proj / "clip.json").write_text(json.dumps(meta, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"Dự án: {proj}\nThời lượng clip: {dur:.1f}s\nXem sheet.jpg rồi viết script.json (xem playbook/script-format.md)")


def render_all():
    for product, c in clips():
        proj = WORK / product / c.stem
        if (proj / "script.json").exists() and not (OUT / product / f"{c.stem}.mp4").exists():
            render.render(proj)


if __name__ == "__main__":
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(1)
    cmd = sys.argv[1]
    if cmd == "setup":
        setup()
    elif cmd == "scan":
        scan()
    elif cmd == "new":
        new(sys.argv[2])
    elif cmd == "render":
        render.render(Path(sys.argv[2]))
    elif cmd == "render-all":
        render_all()
    else:
        print(__doc__)
