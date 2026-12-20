"""Compare matched, top-down Unity RGB24 recordings. Requires Pillow and ffmpeg.

python compare_recording.py BEFORE_DIR AFTER_DIR OUT_DIR --part vocal
Both input directories must use the same capture clock and frame size. The
comparison has no added audio, frame interpolation, or timed cross-fades.
"""
import argparse
import json
import os
from pathlib import Path
import subprocess

from PIL import Image, ImageChops, ImageDraw, ImageFont, ImageStat


SIZE = (1280, 720)
FPS, FRAMES = 24, 120
FRAME_BYTES = SIZE[0] * SIZE[1] * 3
MAX_BYTES = 5_000_000
GAP, TITLE = 12, 56
BG = "#1d1517"
# Detail rectangles in 1280x720 capture pixels and the tighter landmarks used to
# select a still. The hand is just above the bottom edge of the console.
PARTS = {
    "room": ("녹음실 구성", None, None),
    "vocal": ("하람의 보컬", (480, 100, 768, 292), (599, 174, 679, 246)),
    "engineer": ("엔지니어의 조작", (604, 620, 784, 716), (646, 630, 750, 696)),
    "final": ("녹음실 종합", None, None),
}


def frames(folder, level):
    path = folder / f"LV{level}.rgb"
    if path.stat().st_size != FRAME_BYTES * FRAMES:
        raise ValueError(f"{path} must have {FRAMES} complete {SIZE} RGB24 frames")
    with path.open("rb") as source:
        for _ in range(FRAMES):
            yield Image.frombytes("RGB", SIZE, source.read(FRAME_BYTES))


def layout(part, level, font):
    title, crop, _ = PARTS[part]
    cw = 736 if crop else 928
    full = (cw, cw * 9 // 16)
    zoom = (cw, 2 * round(cw * (crop[3] - crop[1]) / (crop[2] - crop[0]) / 2)) if crop else None
    height = TITLE + full[1] + (GAP + zoom[1] if zoom else 0) + GAP
    row = Image.new("RGB", (2 * cw + 3 * GAP, height), BG)
    draw = ImageDraw.Draw(row)
    for i, (label, accent) in enumerate((("수정 전", "#ffb675"), ("수정 후", "#95e5cb"))):
        x = GAP + i * (cw + GAP)
        draw.rectangle((x + 4, 17, x + 8, 39), accent)
        draw.text((x + 22, TITLE // 2), label, font=font, fill=accent, anchor="lm")
        caption = f"LV{level}    ·    {title}"
        draw.text((x + cw - 6, TITLE // 2), caption, font=font, fill="#f5e3ce", anchor="rm")
    return row, full, zoom


def show_level(args, level, font, pipe):
    row, full, zoom = layout(args.part, level, font)
    _, crop, focus = PARTS[args.part]
    best_score, selected = -1, None
    old, new = frames(args.before, level), frames(args.after, level)
    for idx, pair in enumerate(zip(old, new, strict=True)):
        for col, img in enumerate(pair):
            x = GAP + col * (full[0] + GAP)
            row.paste(img.resize(full, Image.Resampling.BICUBIC), (x, TITLE))
            if zoom:
                detail = img.crop(crop).resize(zoom, Image.Resampling.BILINEAR)
                row.paste(detail, (x, TITLE + full[1] + GAP))
        # Both columns always share a sample. For motion use the frame where the
        # eye/mouth or hand differs most from the previous development step.
        if focus:
            difference = ImageChops.difference(*(img.crop(focus) for img in pair))
            score = sum(ImageStat.Stat(difference).sum)
        else:
            score = -abs(idx - FRAMES // 2)
        if score > best_score or selected is None:
            best_score, selected, still = score, idx, row.copy()
        pipe.write(row.tobytes())
    print(f"LV{level} still frame {selected}/{FRAMES} at {selected / FPS:.3f}s")
    return still


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("before", type=Path)
    parser.add_argument("after", type=Path)
    parser.add_argument("out", type=Path)
    parser.add_argument("--part", required=True, choices=PARTS)
    parser.add_argument("--font", default=Path(os.getenv("WINDIR", "C:/Windows")) / "Fonts/malgunbd.ttf")
    args = parser.parse_args()
    args.out.mkdir(exist_ok=True, parents=True)
    png, video = (args.out / f"{args.part}.{suffix}" for suffix in ("png", "mp4"))
    levels = (2, 3) if args.part == "engineer" else (1, 2, 3)
    font = ImageFont.truetype(str(args.font), 22)
    w, h = layout(args.part, levels[0], font)[0].size
    sheet = Image.new("RGB", (w, h * len(levels)), BG)
    command = [
        "ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pixel_format", "rgb24",
        "-video_size", f"{w}x{h}", "-framerate", str(FPS), "-i", "pipe:0", "-an",
        "-c:v", "libx264", "-preset", "veryfast", "-crf", "16", "-maxrate", "2250k",
        "-bufsize", "2400k", "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(video),
    ]
    with subprocess.Popen(command, stdin=subprocess.PIPE) as proc:
        for index, level in enumerate(levels):
            sheet.paste(show_level(args, level, font, proc.stdin), (0, index * h))
    if proc.returncode:
        raise subprocess.CalledProcessError(proc.returncode, command)
    info = json.loads(subprocess.check_output([
        "ffprobe", "-v", "error", "-select_streams", "v:0", "-show_entries",
        "stream=nb_frames,duration", "-of", "json", str(video)
    ]))["streams"][0]
    count = len(levels) * FRAMES
    if int(info["nb_frames"]) != count or abs(float(info["duration"]) - count / FPS) > .001:
        raise ValueError(f"Incomplete video: {info}")
    sheet.save(png)
    if png.stat().st_size >= MAX_BYTES:
        sheet.thumbnail((w * 3 // 4, sheet.height), Image.Resampling.LANCZOS)
        sheet.save(png)
    for output in (png, video):
        size = output.stat().st_size
        print(f"{output.name} {size:,} bytes")
        if size >= MAX_BYTES:
            raise ValueError(f"Attachment too large: {output}")


if __name__ == "__main__":
    main()
