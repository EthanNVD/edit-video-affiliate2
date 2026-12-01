"""Tạo hiệu ứng âm thanh và nhạc nền bằng code (không bản quyền) vào assets/.

Chạy một lần:  python tools/sfx.py
Muốn dùng nhạc/SFX riêng (có giấy phép) thì bỏ file .wav cùng tên vào assets/sfx hoặc assets/music.
"""
from pathlib import Path

import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt

SR = 44100
ROOT = Path(__file__).resolve().parents[1]
SFX_DIR = ROOT / "assets" / "sfx"
MUSIC_DIR = ROOT / "assets" / "music"
rng = np.random.default_rng(7)


def t(sec):
    return np.arange(int(sec * SR)) / SR


def env(n, attack, release):
    a = max(1, int(attack * SR))
    r = max(1, int(release * SR))
    e = np.ones(n)
    e[:a] = np.linspace(0, 1, a)
    e[-r:] *= np.linspace(1, 0, r)
    return e


def bandpass(x, lo, hi):
    sos = butter(2, [lo, hi], btype="band", fs=SR, output="sos")
    return sosfilt(sos, x)


def lowpass(x, f):
    return sosfilt(butter(2, f, btype="low", fs=SR, output="sos"), x)


def norm(x, peak=0.9):
    m = np.max(np.abs(x)) or 1.0
    return x / m * peak


def save(path, x):
    path.parent.mkdir(parents=True, exist_ok=True)
    wavfile.write(path, SR, (np.clip(x, -1, 1) * 32767).astype(np.int16))


def whoosh(dur=0.5):
    n = int(dur * SR)
    noise = rng.standard_normal(n)
    out = np.zeros(n)
    # quét dải tần lên rồi xuống theo từng khối nhỏ
    blocks = 24
    for i in range(blocks):
        s, e = i * n // blocks, (i + 1) * n // blocks
        p = i / (blocks - 1)
        center = 400 + 3600 * np.sin(np.pi * p)
        out[s:e] = bandpass(noise, center * 0.6, min(center * 1.6, SR / 2 - 100))[s:e]
    shape = np.sin(np.pi * np.linspace(0, 1, n)) ** 2
    return norm(out * shape, 0.8)


def pop(dur=0.12):
    x = t(dur)
    f = 900 * np.exp(-x * 18) + 250
    ph = 2 * np.pi * np.cumsum(f) / SR
    return norm(np.sin(ph) * np.exp(-x * 30), 0.8)


def ding(dur=0.9):
    x = t(dur)
    y = (np.sin(2 * np.pi * 1318 * x) + 0.5 * np.sin(2 * np.pi * 2637 * x)
         + 0.25 * np.sin(2 * np.pi * 3951 * x)) * np.exp(-x * 5)
    return norm(y * env(len(x), 0.002, 0.05), 0.7)


def impact(dur=0.7):
    x = t(dur)
    f = 120 * np.exp(-x * 6) + 40
    body = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-x * 5)
    hit = lowpass(rng.standard_normal(len(x)), 2500) * np.exp(-x * 25)
    return norm(body + 0.5 * hit, 0.9)


def riser(dur=1.2):
    x = t(dur)
    f = 200 + 1600 * (x / dur) ** 2
    tone = np.sin(2 * np.pi * np.cumsum(f) / SR)
    noise = bandpass(rng.standard_normal(len(x)), 1500, 8000)
    y = (0.6 * tone + 0.4 * noise) * (x / dur) ** 1.5
    return norm(y * env(len(x), 0.01, 0.03), 0.6)


def click(dur=0.04):
    x = t(dur)
    return norm(bandpass(rng.standard_normal(len(x)), 2000, 9000) * np.exp(-x * 120), 0.6)


def music_upbeat(seconds=60, bpm=118):
    """Nhạc nền sôi động đơn giản: kick, hi-hat, bass, hợp âm. Lặp 4 hợp âm."""
    n = int(seconds * SR)
    out = np.zeros(n)
    beat = 60 / bpm
    chords = [(57, 60, 64), (53, 57, 60), (48, 52, 55), (55, 59, 62)]  # Am F C G
    hz = lambda m: 440 * 2 ** ((m - 69) / 12)

    def place(sig, start):
        s = int(start * SR)
        if s >= n:
            return
        e = min(n, s + len(sig))
        out[s:e] += sig[: e - s]

    kick = impact(0.35) * 0.9
    hat = click(0.05) * 0.35
    total_beats = int(seconds / beat)
    for b in range(total_beats):
        tb = b * beat
        place(kick, tb)
        place(hat, tb + beat / 2)
        if b % 2 == 1:
            place(click(0.08) * 0.25, tb)  # snare nhẹ
        chord = chords[(b // 4) % 4]
        x = t(beat)
        bass = np.sin(2 * np.pi * hz(chord[0] - 12) * x) * np.exp(-x * 3)
        place(bass * 0.45, tb)
        if b % 4 == 0:
            xc = t(beat * 4)
            pad = sum(np.sign(np.sin(2 * np.pi * hz(m) * xc)) for m in chord)
            pad = lowpass(pad, 1400) * env(len(xc), 0.05, 0.3) * 0.12
            place(pad, tb)
    return norm(out, 0.8)


def music_mellow(seconds=60, bpm=82):
    """Nhạc nền chậm, nhẹ: kick thưa, pad hợp âm dài, không snare/hat dồn.
    Dùng cho phong cách sang trọng."""
    n = int(seconds * SR)
    out = np.zeros(n)
    beat = 60 / bpm
    chords = [(60, 64, 67), (57, 60, 64), (53, 57, 60), (55, 59, 62)]  # C Am F G
    hz = lambda m: 440 * 2 ** ((m - 69) / 12)

    def place(sig, start):
        s = int(start * SR)
        if s >= n:
            return
        e = min(n, s + len(sig))
        out[s:e] += sig[: e - s]

    kick = impact(0.3) * 0.5
    total_beats = int(seconds / beat)
    for b in range(total_beats):
        tb = b * beat
        if b % 4 == 0:
            place(kick, tb)
        if b % 4 == 0:
            chord = chords[(b // 4) % 4]
            xc = t(beat * 4)
            pad = sum(np.sin(2 * np.pi * hz(m) * xc) for m in chord)
            pad = lowpass(pad, 1100) * env(len(xc), 0.08, 0.25) * 0.10
            place(pad, tb)
    return norm(out, 0.7)


def shutter():
    """Tiếng chụp ảnh: 2 cú bấm cơ khí cách nhau 35 ms."""
    a = click(0.03)
    b = click(0.05) * 0.8
    out = np.zeros(int(0.12 * SR))
    out[: len(a)] += a
    s = int(0.035 * SR)
    out[s: s + len(b)] += b
    return norm(lowpass(out, 7000), 0.8)


def thump(dur=0.5):
    """Tiếng chạm nặng cho chữ giá đập xuống."""
    x = t(dur)
    f = 90 * np.exp(-x * 9) + 38
    body = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-x * 7)
    crack = bandpass(rng.standard_normal(len(x)), 800, 5000) * np.exp(-x * 60)
    return norm(body + 0.35 * crack, 0.95)


def swoosh(dur=0.28):
    return whoosh(dur)


def sparkle(dur=0.9):
    """Lấp lánh: các nốt cao ngẫu nhiên tắt dần (dư âm sau khi giá đập xuống)."""
    n = int(dur * SR)
    out = np.zeros(n)
    for _ in range(14):
        st = rng.uniform(0, dur * 0.6)
        f = rng.uniform(2500, 6500)
        x = t(0.25)
        ping = np.sin(2 * np.pi * f * x) * np.exp(-x * 22)
        s = int(st * SR)
        e = min(n, s + len(ping))
        out[s:e] += ping[: e - s] * rng.uniform(0.3, 1.0)
    return norm(out * np.linspace(1, 0.2, n), 0.5)


def main():
    items = {
        "whoosh": whoosh(),
        "swoosh": swoosh(),
        "pop": pop(),
        "ding": ding(),
        "impact": impact(),
        "thump": thump(),
        "riser": riser(),
        "click": click(),
        "shutter": shutter(),
        "sparkle": sparkle(),
    }
    for name, sig in items.items():
        p = SFX_DIR / f"{name}.wav"
        if not p.exists():
            save(p, sig)
            print("SFX", p.name)
    m = MUSIC_DIR / "upbeat.wav"
    if not m.exists():
        save(m, music_upbeat())
        print("MUSIC", m.name)
    for name, sig in {
        "sang-trong": music_mellow(bpm=82),
        "review": music_upbeat(bpm=100),
        "nang-dong": music_upbeat(bpm=128),
    }.items():
        p = MUSIC_DIR / f"{name}.wav"
        if not p.exists():
            save(p, sig)
            print("MUSIC", p.name)


if __name__ == "__main__":
    main()
