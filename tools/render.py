"""Dựng video từ script.json.

giọng đọc -> dòng thời gian (khớp khung hình, bám nhịp nhạc) -> từng cảnh (zoom, crash, jump-cut, freeze,
chụp liên thanh) -> chuyển cảnh (xfade) -> lớp chữ ASS (hook, phụ đề karaoke, nhãn, giá đập) -> âm thanh -> mp4.
Công thức cảnh xem recipes/ (chuyển thể từ video-shotcraft, Apache-2.0).
"""
import json
import os
import re
import subprocess
from pathlib import Path

import numpy as np
import soundfile as sf

import tts

ROOT = Path(__file__).resolve().parents[1]
SR = 44100

# chuyển cảnh: tên -> (xfade transition, thời lượng giây, sfx)
XFADE = {
    "whip": ("slideleft", 0.20, "swoosh"),
    "zoom": ("zoomin", 0.25, "whoosh"),
    "flash": ("fadewhite", 0.18, "whoosh"),
    "blur": ("hblur", 0.25, "swoosh"),
    "slice": ("hlslice", 0.25, "swoosh"),
    "dissolve": ("fade", 0.35, None),
}
PAPARAZZI_CUTS = [0, 22, 40]  # khung hình: khoảng cách 22f -> 18f, dồn dập dần (beat-cut-moves)


# ---------------------------------------------------------------- tiện ích
def probe_duration(path):
    out = subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration",
                          "-of", "default=nw=1:nk=1", str(path)], capture_output=True, text=True, check=True)
    return float(out.stdout.strip())


def ts(sec):
    sec = max(0.0, sec)
    return f"{int(sec // 3600)}:{int(sec % 3600 // 60):02d}:{sec % 60:05.2f}"


def load_mono(path):
    data, sr = sf.read(str(path), dtype="float32", always_2d=True)
    if sr != SR:
        raise ValueError(f"{path} phải là {SR} Hz")
    return data.mean(axis=1)


def place(track, sig, start, gain=1.0):
    s = int(round(start * SR))
    if s < 0:
        sig, s = sig[-s:], 0
    e = min(len(track), s + len(sig))
    if e > s:
        track[s:e] += sig[: e - s] * gain


# ---------------------------------------------------------------- dòng thời gian
def build_timeline(script, style, project):
    gap = style["gap_between_lines"]
    cache = project / "cache" / "voice"
    t = 0.0
    for line in script["lines"]:
        wav = tts.say(line["speak"], script["voice"], cache)
        d = tts.duration(wav)
        line["_wav"], line["_start"], line["_dur"] = wav, t, d
        t += d + gap
    total = t - gap + style["tail"]
    lines = script["lines"]
    for i, line in enumerate(lines):
        line["_slot_end"] = lines[i + 1]["_start"] if i + 1 < len(lines) else total
    return total


def build_shots(script, style, src_dur):
    fps = style["fps"]
    bpm = style.get("music", {}).get("bpm")
    beat = 60.0 / bpm if (bpm and style.get("beat_snap")) else None
    shots, warnings = [], []
    for line in script["lines"]:
        f0, f1 = round(line["_start"] * fps), round(line["_slot_end"] * fps)
        if shots:  # nối liền khung hình với câu trước
            f0 = shots[-1]["f"] + shots[-1]["n"]
        items = line["shots"]
        wsum = sum(s.get("w", 1) for s in items)
        bounds, acc = [f0], 0.0
        for s in items[:-1]:
            acc += s.get("w", 1) / wsum
            b = f0 + (f1 - f0) * acc
            if beat:  # cắt trên phách nhạc nếu lệch < 0,3 s và cảnh còn >= 0,5 s (music-beat-sync)
                snapped = round(b / fps / beat) * beat * fps
                if (abs(snapped - b) < 0.3 * fps and snapped - bounds[-1] >= 0.5 * fps
                        and f1 - snapped >= 0.5 * fps):
                    b = snapped
            bounds.append(int(round(b)))
        bounds.append(f1)
        for k, s in enumerate(items):
            n = bounds[k + 1] - bounds[k]
            trans = s.get("trans") or (line.get("trans") if k == 0 else None) or "cut"
            shots.append({**s, "f": bounds[k], "n": n, "t": bounds[k] / fps, "dur": n / fps,
                          "speed": s.get("speed", 1.0), "effect": s.get("effect", "zoom_in"),
                          "zoom": s.get("zoom", 1.0), "focus": s.get("focus", [0.5, 0.5]),
                          "trans": trans, "line": line, "first_in_line": k == 0})
    # khung dư cho chuyển cảnh xfade: cảnh trước kéo dài thêm đúng thời lượng chuyển cảnh
    for i, s in enumerate(shots):
        nxt = shots[i + 1] if i + 1 < len(shots) else None
        s["extra"] = round(XFADE[nxt["trans"]][1] * fps) if nxt and nxt["trans"] in XFADE else 0
        need = (s["n"] + s["extra"]) / fps * s["speed"]
        if s["effect"] == "paparazzi":
            need = 0.1
        if s["src"] + need > src_dur - 0.05:
            new = max(0.0, src_dur - 0.05 - need)
            warnings.append(f"cảnh {s['src']:.1f}s thiếu {s['src'] + need - src_dur:.2f}s, lùi về {new:.1f}s")
            s["src"] = new
    return shots, warnings


# ---------------------------------------------------------------- hình: từng cảnh
def zoom_expr(s, fps):
    N = s["n"] + s["extra"]
    b = s["zoom"]
    eff = s["effect"]
    if eff == "zoom_in":
        return f"{b}*(1+0.10*min(on/{N},1))"
    if eff == "zoom_out":
        return f"{b}*(1.12-0.12*min(on/{N},1))"
    if eff == "punch":
        return f"{b}*(1.10+0.14*exp(-on/5))"
    if eff == "crash":  # crash-zoom-punch: lùi nhẹ 6f rồi đẩy gấp 6f, chạm đích nảy lại hoặc rung
        a = max(8, round(s.get("at", 0.35) * fps))
        Z = s.get("zoom_to", 1.7)
        ov = 0.05 if s.get("land", "shake") == "bounce" else 0.0
        return (f"{b}*if(lt(on,{a - 6}),1+0.015*on/{a - 6},if(lt(on,{a}),1.015-0.045*(on-{a - 6})/6,"
                f"if(lt(on,{a + 6}),0.97+({Z}-0.97)*pow((on-{a})/6,2),{Z}*(1+{ov}*exp(-(on-{a + 6})/2.5)))))")
    if eff == "jumpcut":  # rhythm-interrupt: 3 nấc phóng to, nhảy cứng không chuyển tiếp
        L = s.get("levels", [1.0, 1.22, 1.5])
        return f"{b}*if(lt(on,{N}/3),{L[0]},if(lt(on,2*{N}/3),{L[1]},{L[2]}))"
    if eff == "paparazzi":  # beat-cut-moves: 3 lần chụp, mỗi lần một cỡ khung, có dư chấn 1.03->1
        L = s.get("levels", [1.0, 1.4, 1.85])
        c = PAPARAZZI_CUTS
        return (f"{b}*if(lt(on,{c[1]}),{L[0]}*(1+0.03*exp(-on/2)),if(lt(on,{c[2]}),"
                f"{L[1]}*(1+0.03*exp(-(on-{c[1]})/2)),{L[2]}*(1+0.03*exp(-(on-{c[2]})/2))))")
    if eff == "freeze":  # speed-ramp-freeze: chạy rồi đứng hình, phóng nhẹ trong lúc đứng
        a = max(1, round(s.get("at", 1.0) * fps))
        return f"{b}*(1+0.05*min(on,{a})/{a}+0.02*max(on-{a},0)/{N})"
    return f"{b}"


def shake_terms(s, shakes, fps):
    """Rung khung khi có cú đập (impact). Biên độ tính theo điểm ảnh của khung đã phóng 1,5 lần."""
    tx, ty = "", ""
    for t0, amp in shakes:
        k = round((t0 - s["t"]) * fps)
        if 0 <= k < s["n"] + s["extra"]:
            a = amp * 1.5
            tx += f"+{a}*exp(-(on-{k})/2.2)*sin((on-{k})*2.6)*gte(on,{k})"
            ty += f"+{a * 0.7}*exp(-(on-{k})/2.2)*cos((on-{k})*3.1)*gte(on,{k})"
    return tx, ty


def shot_chain(i, s, style, shakes):
    W, H, fps = style["width"], style["height"], style["fps"]
    N = s["n"] + s["extra"]
    head = f"[{i}:v]setpts=(PTS-STARTPTS)/{s['speed']},fps={fps}"
    if s["effect"] == "paparazzi":
        head += f",trim=end_frame=1,loop=loop={N + 5}:size=1:start=0,setpts=N/{fps}/TB"
    elif s["effect"] == "freeze":
        a = max(1, round(s.get("at", 1.0) * fps))
        head += f",trim=end_frame={a},tpad=stop_mode=clone:stop_duration={N / fps + 1:.2f}"
    z = zoom_expr(s, fps)
    fx, fy = s["focus"]
    tx, ty = shake_terms(s, shakes, fps)
    return (f"{head},scale={int(W * 1.5)}:{int(H * 1.5)}:flags=lanczos,"
            f"zoompan=z='{z}':x='(iw-iw/zoom)*{fx}{tx}':y='(ih-ih/zoom)*{fy}{ty}':d=1:s={W}x{H}:fps={fps},"
            f"tpad=stop_mode=clone:stop_duration=1,trim=end_frame={N},setpts=PTS-STARTPTS,"
            f"format=yuv420p,setsar=1,settb=AVTB[v{i}]")


def video_graph(shots, source, style, shakes):
    args, chains = [], []
    for i, s in enumerate(shots):
        src_len = (s["n"] + s["extra"]) / style["fps"] * s["speed"] + 0.4
        args += ["-ss", f"{s['src']:.3f}", "-t", f"{src_len:.3f}", "-i", str(source)]
        chains.append(shot_chain(i, s, style, shakes))
    acc = "v0"
    for i in range(1, len(shots)):
        s, out = shots[i], f"x{i}"
        if s["trans"] in XFADE:
            name, d, _ = XFADE[s["trans"]]
            chains.append(f"[{acc}][v{i}]xfade=transition={name}:duration={d}:offset={s['t']:.4f}[{out}]")
        else:
            chains.append(f"[{acc}][v{i}]concat=n=2:v=1:a=0,settb=AVTB[{out}]")
        acc = out
    return args, chains, acc


# ---------------------------------------------------------------- chữ (ASS)
ASS_HEAD = """[Script Info]
ScriptType: v4.00+
PlayResX: {W}
PlayResY: {H}
WrapStyle: 0
ScaledBorderAndShadow: yes

[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: Cap,{cap_font},{cap_size},{cap_color},&H000000FF,&H00000000,&H90000000,0,0,0,0,100,100,1,0,1,{cap_outline},4,5,40,40,0,1
Style: Kar,{cap_font},{cap_size},{cap_hi},{cap_color},&H00000000,&H90000000,0,0,0,0,100,100,1,0,1,{cap_outline},4,5,40,40,0,1
Style: Hook,{hook_font},{hook_size},&H00FFFFFF,&H000000FF,&H00000000,&H90000000,0,0,0,0,100,100,1,0,1,10,5,5,30,30,0,1
Style: Badge,{badge_font},{badge_size},&H00FFFFFF,&H000000FF,&H00141414,&H00000000,-1,0,0,0,100,100,1,0,3,20,0,5,30,30,0,1
Style: Marker,{hook_font},{marker_size},&H00FFFFFF,&H000000FF,&H00000000,&H90000000,0,0,0,0,100,100,1,0,1,8,4,5,30,30,0,1
Style: Red,{badge_font},60,&H00FFFFFF,&H000000FF,&H002020E0,&H00000000,-1,0,0,0,100,100,0,0,3,18,0,5,30,30,0,1
Style: Price,{hook_font},170,&H0000E5FF,&H000000FF,&H00000000,&H90000000,0,0,0,0,100,100,0,0,1,12,6,5,30,30,0,1
Style: Old,{badge_font},80,&H00E6E6E6,&H000000FF,&H00000000,&H00000000,-1,0,0,0,100,100,0,0,1,6,0,5,30,30,0,1
Style: Box,Arial,20,&H00FFFFFF,&H000000FF,&H00000000,&H00000000,0,0,0,0,100,100,0,0,1,0,0,7,0,0,0,1

[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
"""

POP = r"\fscx60\fscy60\t(0,110,\fscx108\fscy108)\t(110,180,\fscx100\fscy100)"
WORD_RE = re.compile(r"\w+", re.UNICODE)


def ev(start, end, style, text, layer=1):
    return f"Dialogue: {layer},{ts(start)},{ts(end)},{style},,0,0,0,,{text}"


def inline_color(c):
    return f"&H{c.replace('&H', '').replace('&', '')[-6:]}&"


def syllables(text):
    return max(1, len(WORD_RE.findall(text)))


def caption_events(line, cs):
    """Phụ đề 2–4 chữ/lần. mode 'karaoke': chữ đổi màu theo giọng đọc (type-rhythm-sync)."""
    words = line["caption"].split()
    keys = {w.lower() for k in line.get("keywords", []) for w in WORD_RE.findall(k)}
    keys |= {"".join(WORD_RE.findall(k)).lower() for k in line.get("keywords", [])}
    # không tách cụm từ khoá ra hai lần hiện
    glue = {i for k in line.get("keywords", []) if len(k.split()) > 1
            for i in range(len(words) - 1)
            if " ".join(words[i:i + len(k.split())]).lower().strip(",.!?") == k.lower()}
    chunks, cur = [], []
    for i, w in enumerate(words):
        cur.append(w)
        full = len(cur) >= cs["max_words"] and i not in glue
        if full or re.search(r"[,.!?–-]$", w):
            chunks.append(cur)
            cur = []
    if cur:
        chunks.append(cur)
    total = sum(syllables(" ".join(c)) for c in chunks)
    hi, base = inline_color(cs["highlight"]), inline_color(cs["color"])
    karaoke = cs.get("mode") == "karaoke"
    t, out = line["_start"], []
    for i, c in enumerate(chunks):
        d = line["_dur"] * syllables(" ".join(c)) / total
        end = t + d if i + 1 < len(chunks) else line["_slot_end"] - 0.02
        parts = []
        for w in c:
            core = "".join(WORD_RE.findall(w)).lower()
            up = w.upper()
            if karaoke:
                k = max(1, int(d * 100 * syllables(w) / syllables(" ".join(c))))
                big = r"\fscx115\fscy115" if core in keys else ""
                back = r"\fscx100\fscy100" if core in keys else ""
                parts.append(f"{{\\kf{k}{big}}}{up}{{{back}}}" if big else f"{{\\kf{k}}}{up}")
            else:
                parts.append(f"{{\\c{hi}}}{up}{{\\c{base}}}" if core in keys else up)
        anim = POP if cs.get("pop") else ""
        out.append(ev(t, end, "Kar" if karaoke else "Cap", f"{{\\pos(540,{cs['y']}){anim}}}" + " ".join(parts)))
        t += d
    return out


def flash(t0, W, H, frames=4, alpha="40"):
    ms = int(frames / 30 * 1000)
    return ev(t0, t0 + frames / 30 + 0.02, "Box",
              f"{{\\an7\\pos(0,0)\\1c&HFFFFFF&\\alpha&H{alpha}&\\t(0,{ms},\\alpha&HFF&)\\p1}}m 0 0 l {W} 0 {W} {H} 0 {H}{{\\p0}}",
              layer=9)


def light_leak(t0, W, H):
    """transition-hidden-cut kiểu 'vệt sáng ấm' giấu điểm cắt."""
    return ev(t0 - 0.12, t0 + 0.35, "Box",
              f"{{\\an7\\pos(0,0)\\1c&H3D8CFF&\\alpha&HFF&\\blur60\\t(0,120,\\alpha&H70&)\\t(150,470,\\alpha&HFF&)\\p1}}"
              f"m 0 0 l {W} 0 {W} {H} 0 {H}{{\\p0}}", layer=8)


def speed_lines(t0, W, H, n=18):
    """Tia tập trung (impact-feedback) quanh mép khung, nhấp 0,2 s khi giá đập xuống."""
    import math
    cx, cy, parts = W / 2, H / 2, []
    for k in range(n):
        a = 2 * math.pi * k / n + 0.11 * (k % 3)
        r0, r1 = 1150, 640 + 90 * (k % 4)
        w = 0.018
        p = [(cx + r0 * math.cos(a - w), cy + r0 * math.sin(a - w)), (cx + r1 * math.cos(a), cy + r1 * math.sin(a)),
             (cx + r0 * math.cos(a + w), cy + r0 * math.sin(a + w))]
        parts.append(f"m {p[0][0]:.0f} {p[0][1]:.0f} l {p[1][0]:.0f} {p[1][1]:.0f} {p[2][0]:.0f} {p[2][1]:.0f}")
    return ev(t0, t0 + 0.22, "Box", f"{{\\an7\\pos(0,0)\\1c&HFFFFFF&\\alpha&H30&\\t(60,220,\\alpha&HFF&)\\p1}}"
                                     + " ".join(parts) + "{\\p0}", layer=8)


def text_width(text, size):
    return int(len(text) * size * 0.58)


class Fx:
    """Gom các sự kiện ngoài chữ: âm thanh, rung khung, khung va đập."""

    def __init__(self):
        self.sfx, self.shakes, self.impacts = [], [], []
        self._cut_i = 0

    def cut_sfx(self, t, gain=0.7):
        # S2: hai mẫu luân phiên, âm lượng giảm dần để không thành "súng máy"
        name = ["whoosh", "swoosh"][self._cut_i % 2]
        g = gain * max(0.55, 1 - 0.12 * self._cut_i)
        self._cut_i += 1
        self.sfx.append((name, t - 0.2, g))


def overlay_events(line, total, fx, W, H, style):
    ov = line.get("overlay")
    if not ov:
        return []
    t0 = line["_start"] + ov.get("delay", 0.1)
    t1 = total if ov.get("hold") else line["_slot_end"]
    y = ov.get("y", 560)
    kind, out = ov["type"], []
    if kind in ("badge", "stats"):
        text = ov["text"].replace("★", r"{\fnSegoe UI Symbol}★{\fnSegoe UI Bold}")
        out.append(ev(t0, t1, "Badge", f"{{\\pos(540,{y}){POP}}}{text}", layer=2))
        fx.sfx.append(("pop", t0, 1.0))
    elif kind == "marker":  # marker-underline-title: chữ to + vệt bút dạ quét từ trái sang phải
        size = style.get("marker_size", 96)
        w = min(1000, text_width(ov["text"], size))
        x0, x1 = 540 - w // 2 - 20, 540 + w // 2 + 20
        yb = y + int(size * 0.18)
        stroke = f"m {x0} {yb} l {x1} {yb - 10} l {x1} {yb + 34} l {x0} {yb + 40}"
        out.append(ev(t0, t1, "Marker", f"{{\\pos(540,{y})\\blur6\\alpha&HFF&\\t(0,160,\\blur0\\alpha&H00&)}}{ov['text']}",
                      layer=3))
        out.append(ev(t0 + 0.18, t1, "Box", f"{{\\an7\\pos(0,0)\\1c&H00E5FF&\\alpha&H20&\\clip({x0},0,{x0},{H})"
                                            f"\\t(0,260,\\clip({x0},0,{x1},{H}))\\p1}}{stroke}{{\\p0}}", layer=2))
        fx.sfx.append(("swoosh", t0 + 0.12, 0.6))
    elif kind == "price":  # product-card-progressive-assemble + score-slam
        land = line["_start"] + ov.get("land", 0.9)
        if ov.get("old"):
            out.append(ev(t0, t1, "Old", f"{{\\pos(540,{y + 150})\\fad(150,0)}}{ov['old']}", layer=2))
            w = text_width(ov["old"], 80)
            xs, ys = 540 - w // 2 - 10, y + 150
            out.append(ev(t0 + 0.35, t1, "Box", f"{{\\an7\\pos(0,0)\\1c&H2020E0&\\clip({xs},0,{xs},{H})"
                                                f"\\t(0,200,\\clip({xs},0,{xs + w + 20},{H}))\\p1}}"
                                                f"m {xs} {ys - 4} l {xs + w + 20} {ys - 12} l {xs + w + 20} {ys} l {xs} {ys + 8}{{\\p0}}",
                          layer=3))
            fx.sfx.append(("swoosh", t0 + 0.3, 0.5))
        slam = r"\alpha&HFF&\fscx280\fscy280\t(0,1,\alpha&H00&)\t(0,130,0.5,\fscx92\fscy92)\t(130,220,\fscx100\fscy100)"
        out.append(ev(land - 0.13, t1, "Price", f"{{\\pos(540,{y}){slam}}}{ov['price']}", layer=4))
        if ov.get("tag"):
            out.append(ev(land + 0.25, t1, "Red", f"{{\\pos(540,{y - 165}){POP}}}{ov['tag']}", layer=3))
        out.append(speed_lines(land, W, H))
        fx.sfx += [("riser", land - 1.15, 0.6), ("thump", land, 1.0), ("ding", land + 0.05, 0.7),
                   ("sparkle", land + 0.2, 0.6)]
        fx.shakes.append((land, 16))
        fx.impacts.append(land)
    elif kind == "cta":
        x, yy = ov.get("x", 430), ov.get("y", 1420)
        blink = r"\t(0,300,\alpha&H40&)\t(300,600,\alpha&H00&)\t(600,900,\alpha&H40&)\t(900,1200,\alpha&H00&)"
        out.append(ev(t0, t1, "Badge", f"{{\\pos({x},{yy}){POP}}}{ov['text']}", layer=3))
        ax, ay = ov.get("arrow", [100, 1470])
        arrow = "m 30 0 l 70 0 l 70 80 l 100 80 l 50 140 l 0 80 l 30 80"
        out.append(ev(t0, t1, "Box", f"{{\\an7\\pos({ax},{ay})\\org({ax + 50},{ay + 70})\\frz-45\\1c&H00E5FF&"
                                     f"\\3c&H000000&\\bord5{blink}\\p1}}{arrow}{{\\p0}}", layer=3))
        fx.sfx.append(("pop", t0, 1.0))
    return out


def shot_events(s, fx, W, H, style):
    """Chữ/hiệu ứng gắn với cảnh: chớp khi chụp liên thanh, đứng hình + khoanh tròn, rung khi crash."""
    out, fps = [], style["fps"]
    if s["effect"] == "paparazzi":
        for c in PAPARAZZI_CUTS:
            tc = s["t"] + c / fps
            out.append(flash(tc, W, H, frames=4, alpha="08"))
            fx.sfx.append(("shutter", tc, 0.9))
    elif s["effect"] == "crash":
        a = max(8, round(s.get("at", 0.35) * fps))
        tl = s["t"] + (a + 6) / fps
        fx.sfx.append(("whoosh", s["t"] + (a - 6) / fps, 0.8))
        fx.sfx.append(("impact", tl, 0.8))
        if s.get("land", "shake") == "shake":
            fx.shakes.append((tl, 14))
    elif s["effect"] == "jumpcut":
        for k in (1, 2):
            fx.sfx.append(("click", s["t"] + k * s["dur"] / 3, 0.8))
    elif s["effect"] == "freeze":
        tf = s["t"] + s.get("at", 1.0)
        out.append(flash(tf, W, H, frames=3, alpha="20"))
        fx.sfx.append(("shutter", tf, 0.8))
        note = s.get("note")
        if note:
            cx, cy, r = note.get("x", 540), note.get("y", 900), note.get("r", 170)
            ring = (f"m {cx - r} {cy} b {cx - r} {cy - r * 1.1} {cx + r} {cy - r * 1.1} {cx + r} {cy} "
                    f"b {cx + r} {cy + r * 1.1} {cx - r * 0.9} {cy + r * 1.05} {cx - r * 0.95} {cy - r * 0.15}")
            out.append(ev(tf + 0.05, s["t"] + s["dur"], "Box",
                          f"{{\\an7\\pos(0,0)\\1a&HFF&\\3c&H00E5FF&\\bord9\\blur1\\3a&HFF&\\t(0,120,\\3a&H00&)"
                          f"\\org({cx},{cy})\\frz8\\t(0,200,\\frz0)\\p1}}{ring}{{\\p0}}", layer=4))
            ly = note.get("label_y", cy - r - 90)
            out.append(ev(tf + 0.2, s["t"] + s["dur"], "Badge", f"{{\\pos(540,{ly}){POP}}}{note['text']}", layer=5))
            fx.sfx.append(("pop", tf + 0.2, 0.9))
    return out


def build_ass(script, style, shots, total, path, fx):
    W, H = style["width"], style["height"]
    cs, hs, fonts = style["caption"], style["hook"], style["fonts"]
    lines_out = [ASS_HEAD.format(
        W=W, H=H, cap_font=fonts["caption"], cap_size=cs["size"], cap_color=cs["color"], cap_hi=cs["highlight"],
        cap_outline=cs["outline"], hook_font=fonts["hook"], hook_size=hs["size"], badge_font=fonts["badge"],
        badge_size=style.get("badge_size", 62), marker_size=style.get("marker_size", 96)).rstrip("\n")]
    sfx_cfg = style["sfx"]
    if sfx_cfg.get("start"):
        fx.sfx.append((sfx_cfg["start"], 0.0, 1.0))
    lines = script["lines"]
    hook = lines[0]
    # hook: dòng đầu phóng to rồi thu về (lead-word-zoom), các dòng sau trượt + hết nhoè (blur-slide)
    for i, txt in enumerate(script.get("hook_text", [])):
        color = f"\\c{inline_color(hs['accent_color'])}" if i in hs.get("accent_lines", [1]) else ""
        y = hs["y"] + i * int(hs["size"] * 1.15)
        d0 = int(hs.get("stagger_ms", 140) * i)
        if i == 0 and hs.get("lead_zoom", True):
            anim = r"\fscx230\fscy230\t(0,320,0.5,\fscx100\fscy100)"
        else:
            anim = f"\\move(540,{y + 46},540,{y},{d0},{d0 + 260})\\blur12\\alpha&HFF&\\t({d0},{d0 + 260},\\blur0\\alpha&H00&)"
        pos = "" if "move" in anim else f"\\pos(540,{y})"
        lines_out.append(ev(0.05, hook["_slot_end"], "Hook", f"{{{pos}{color}{anim}}}{txt}", layer=6))
    for line in lines:
        lines_out += caption_events(line, cs)
        lines_out += overlay_events(line, total, fx, W, H, style)
    for k, s in enumerate(shots):
        lines_out += shot_events(s, fx, W, H, style)
        if k == 0:
            continue
        in_hook = s["line"] is hook
        if s["trans"] in XFADE:
            name = XFADE[s["trans"]][2]
            if name:
                fx.sfx.append((name, s["t"] - 0.12, 0.7))
        elif s["trans"] == "leak":
            lines_out.append(light_leak(s["t"], W, H))
            fx.sfx.append(("swoosh", s["t"] - 0.15, 0.6))
        elif s["effect"] not in ("paparazzi",):
            if (in_hook and hs.get("flash")) or (s["first_in_line"] and style.get("flash_on_line_change")):
                lines_out.append(flash(s["t"], W, H))
            if in_hook or s["first_in_line"]:
                fx.cut_sfx(s["t"], 0.8 if in_hook else 0.6)
    for line in lines:
        if line.get("overlay", {}).get("type") == "cta" and sfx_cfg.get("before_cta"):
            fx.sfx.append((sfx_cfg["before_cta"], line["_start"] - 1.1, 0.5))
    Path(path).write_text("\n".join(lines_out) + "\n", encoding="utf-8-sig")


# ---------------------------------------------------------------- âm thanh
def build_audio(script, style, total, fx, project):
    n = int(total * SR) + SR
    voice = np.zeros(n, dtype=np.float32)
    for line in script["lines"]:
        place(voice, load_mono(line["_wav"]), line["_start"])
    sfx = np.zeros(n, dtype=np.float32)
    vol = style["sfx"].get("volume", 0.5)
    for name, t0, g in fx.sfx:
        f = ROOT / "assets" / "sfx" / f"{name}.wav"
        if name and f.exists():
            place(sfx, load_mono(f), t0, vol * g)
    vp, sp = project / "cache" / "voice_track.wav", project / "cache" / "sfx_track.wav"
    sf.write(str(vp), voice[: int(total * SR)], SR)
    sf.write(str(sp), sfx[: int(total * SR)], SR)
    return vp, sp


# ---------------------------------------------------------------- chính
def render(project: Path):
    project = project.resolve()
    script = json.loads((project / "script.json").read_text(encoding="utf-8"))
    style = json.loads((ROOT / "styles" / f"{script.get('style', 'chot-don')}.json").read_text(encoding="utf-8"))
    source = Path(script["source"])
    if not source.is_absolute():
        source = (ROOT / source).resolve()
    src_dur = probe_duration(source)
    W, H, fps = style["width"], style["height"], style["fps"]

    total = build_timeline(script, style, project)
    shots, warnings = build_shots(script, style, src_dur)
    total = (shots[-1]["f"] + shots[-1]["n"]) / fps
    for w in warnings:
        print("  ! " + w)
    (project / "cache").mkdir(parents=True, exist_ok=True)
    fx = Fx()
    build_ass(script, style, shots, total, project / "cache" / "subs.ass", fx)
    voice_wav, sfx_wav = build_audio(script, style, total, fx, project)

    vargs, chains, last = video_graph(shots, source, style, fx.shakes)
    n = len(shots)
    music = ROOT / "assets" / "music" / style["music"]["file"]
    fontsdir = os.path.relpath(ROOT / "assets" / "fonts", project).replace("\\", "/")
    post = style["grade"]
    if fx.impacts:  # khung va đập: tách màu RGB 3 khung (impact-feedback)
        en = "+".join(f"between(t,{t:.3f},{t + 0.1:.3f})" for t in fx.impacts)
        post += f",rgbashift=rh=-14:bh=14:enable='{en}'"
    graph = chains + [f"[{last}]{post},ass=cache/subs.ass:fontsdir={fontsdir}[vout]"]
    mv = style["music"]["volume"]
    graph += [
        f"[{n}:a]aformat=sample_rates=44100:channel_layouts=mono,asplit=2[vo1][vo2]",
        f"[{n + 1}:a]aformat=sample_rates=44100:channel_layouts=mono,atrim=0:{total:.3f},volume={mv},"
        f"afade=t=in:d=0.3,afade=t=out:st={max(0.0, total - 1.2):.2f}:d=1.2[mu]",
        "[mu][vo2]sidechaincompress=threshold=0.03:ratio=8:attack=20:release=350[duck]",
        f"[{n + 2}:a]aformat=sample_rates=44100:channel_layouts=mono[fx]",
        "[vo1][duck][fx]amix=inputs=3:normalize=0,"
        f"loudnorm=I={style['loudness']}:TP=-1.5:LRA=11,aresample=44100[aout]",
    ]
    out_dir = ROOT / "dau-ra" / script["product"]
    out_dir.mkdir(parents=True, exist_ok=True)
    out = out_dir / f"{project.name}.mp4"
    cmd = (["ffmpeg", "-v", "error", "-stats", "-y"] + vargs +
           ["-i", str(voice_wav), "-stream_loop", "-1", "-i", str(music), "-i", str(sfx_wav),
            "-filter_complex", ";".join(graph), "-map", "[vout]", "-map", "[aout]",
            "-t", f"{total:.3f}", "-c:v", "libx264", "-preset", "medium", "-crf", "20", "-pix_fmt", "yuv420p",
            "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", str(out)])
    (project / "cache" / "ffmpeg_cmd.txt").write_text(" ".join(cmd), encoding="utf-8")
    subprocess.run(cmd, cwd=project, check=True)

    cap = script.get("tiktok_caption", "")
    (out_dir / f"{project.name}.txt").write_text(f"{cap}\n\n{' '.join(script.get('hashtags', []))}\n", encoding="utf-8")
    print(f"XONG {out}  ({total:.1f}s, {n} cảnh, {len(fx.sfx)} SFX)")
    return out
