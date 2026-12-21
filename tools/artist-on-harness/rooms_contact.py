"""Local contact sheet for studio_phone.py --rooms. No connection to a device."""
import argparse
import hashlib
import json
from pathlib import Path
import struct
import subprocess
import tempfile

from studio_phone import PACKAGE, require, summarize_rooms


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('folder', type=Path, help='Directory containing summary.json, smoke.txt and the 25 PNGs')
    parser.add_argument('--out', type=Path, help='Output JPEG (default: rooms-25.jpg inside the directory)')
    args = parser.parse_args()
    base = args.folder
    output = args.out or base / 'rooms-25.jpg'
    require(output.suffix.lower() in ('.jpg', '.jpeg'), 'Choose a JPEG output')
    info = json.loads((base / 'summary.json').read_text(encoding='utf-8-sig'))
    raw = (base / 'smoke.txt').read_text(encoding='utf-8-sig')
    require(info['package'] == PACKAGE and info['run'].isdigit(), 'Wrong app or run')
    verified = summarize_rooms(raw, info['run'])
    require(all(verified[key] == info[key] for key in ('result', 'frames', 'display')), 'Summary and smoke log disagree')
    width, height = (int(info['display'][k]) for k in ('width', 'height'))

    rows = []
    for prefix, members in [('navy', '1인'), ('duo', '2인')]:
        rows.append([(prefix + mode, members + '   ·   ' + label) for mode, label in
                     [('Home', '사옥 전경'), ('Focus', '휴게실 고정'), ('Wide', '전체 화면')]])
    rows.append([('navyVinyl', '1인   ·   턴테이블 사용'), ('navyReturn', '1인   ·   소파 복귀')])
    for room, label in [('recording', '녹음실'), ('workshop', '작업실'), ('lounge', '휴게실'), ('office', '기획실')]:
        rows.append([(room + str(i), f'{label}   ·   LV{i}') for i in (1, 2, 3)])
    rows.extend([[('take0', '윤하람   ·   보컬'), ('take1', '세이지   ·   피아노'), ('take2', '플럼   ·   드럼')],
                 [('take3', '네이비   ·   스트링'), ('manager', '기획실   ·   매니저')]])
    names = [name for row in rows for name, _ in row]
    require(len(names) == 25 and sorted(names) == sorted(info['images']), 'Wrong capture list')
    require(sorted(names) == sorted(frame['name'] for frame in info['frames']), 'Unexpected names in log')

    # 전체 화면을 유지하고 아래의 설명 카드 두 장에 좌석 기준과 비교 범위를 표시한다.
    tw, th = 672, 314
    canvas_w, canvas_h = 2136, 3728
    bg, fg, accent, muted = '0x181923', '0xFFF3DF', '0xF8BC82', '0xB6BDCE'
    effects, tiles, filters, inputs, checks, seen = [], [], [], [], [], {}

    def label(x, y, text, size=25, color=fg, bold=True, right=False):
        font = 'malgunbd' if bold else 'malgun'
        effects.append(f"drawtext=fontfile='C\\:/Windows/Fonts/{font}.ttf':text='{text}'"
                       f":fontsize={size}:fontcolor={color}:x={x}{'-text_w' if right else ''}:y={y}")

    label(40, 31, 'ARTIST ON    /    사옥 실기기 점검', 42)
    label(canvas_w - 40, 47, f"{width} × {height}     /     25 PNG     /     RUN {info['run']}", 23, muted, False, True)
    for y, section in [(111, '01     휴게실   /   같은 인원으로 화면 모드 전환 및 복귀'),
                       (1315, '02     시설별 업그레이드   /   멤버 4인'),
                       (2899, '03     녹음실 개인 세션과 기획실 매니저   /   LV1')]:
        label(40, y, section, 30, accent)
    for row, entries in enumerate(rows):
        y = 208 + row * 380 + 64 * (row >= 3) + 64 * (row >= 7)
        for col, (name, caption) in enumerate(entries):
            x = 40 + col * 692
            label(x, y - 37, caption)
            label(x + tw, y - 34, name + '.png', 22, muted, False, True)
            path = base / (name + '.png')
            data = path.read_bytes()
            require(data.startswith(b'\x89PNG\r\n\x1a\n') and struct.unpack('>II', data[16:24]) == (width, height),
                    'Bad PNG size: ' + name)
            digest = hashlib.sha256(data).digest()
            if digest in seen:
                print('CHECK identical files:', seen[digest], name)
            seen[digest] = name
            i = len(tiles)
            inputs += ['-threads', '1', '-i', str(path)]
            filters.append(f'[{i}:v]scale={tw}:{th}:force_original_aspect_ratio=decrease:flags=lanczos,'
                           f'pad={tw}:{th}:(ow-iw)/2:(oh-ih)/2:color={bg},format=rgb24[t{i}]')
            tiles.append(f'{x}_{y}')
            checks.append((x, y, name))
        if len(entries) == 2:
            lines = (['휴게실 좌석 기준', '1인     네이비 왼쪽', '2인     윤하람 왼쪽 · 네이비 오른쪽', '턴테이블 사용 후 원래 자리로 복귀']
                     if row == 2 else
                     ['검토 범위', '하나의 빌드에서 촬영한 장면입니다.', '화면 간 좌석과 시설별 배치를 비교하세요.', '움직임은 별도 영상으로 확인하세요.'])
            effects.append(f'drawbox=x=1424:y={y}:w={tw}:h={th}:color=0x262937:t=fill')
            for j, text in enumerate(lines):
                label(1460, y + 41 + 62 * j, text, 30 if j == 0 else 26, accent if j == 0 else fg, j == 0)

    tags = ''.join(f'[t{i}]' for i in range(len(tiles)))
    filters.append(tags + 'xstack=inputs=25:layout=' + '|'.join(tiles) +
                   f':fill={bg},pad={canvas_w}:{canvas_h}:0:0:color={bg},' + ','.join(effects) + '[sheet]')
    ffmpeg = ['ffmpeg', '-hide_banner', '-loglevel', 'error', '-xerror']
    with tempfile.TemporaryDirectory(dir=output.parent) as stage:
        spec = Path(stage) / 'sheet.ffscript'
        spec.write_text(';\n'.join(filters), encoding='utf-8')
        jpg = Path(stage) / 'sheet.jpg'
        subprocess.run(ffmpeg + ['-filter_complex_threads', '2'] + inputs +
                       ['-filter_complex_script', str(spec), '-map', '[sheet]', '-frames:v', '1',
                        '-q:v', '3', '-pix_fmt', 'yuvj444p', '-threads', '2', str(jpg)], check=True)
        require(jpg.is_file(), 'Missing output')
        # 축소 이미지는 넓은 검은 영역이나 셰이더 이상을 찾는 데만 사용하며 프레임별 픽셀 검증에는 사용하지 않는다.
        pixels = subprocess.check_output(ffmpeg + ['-i', str(jpg), '-vf', 'scale=iw/8:ih/8',
                                         '-pix_fmt', 'rgb24', '-f', 'rawvideo', '-'])
        for x, y, name in checks:
            offsets = [3 * (v * (canvas_w // 8) + u)
                       for v in range(y // 8 + 4, (y + th) // 8 - 4)
                       for u in range(x // 8 + 9, (x + tw) // 8 - 9)]
            rgb = [pixels[p:p+3] for p in offsets]
            require(sum(r > 190 and b > 190 and g < 65 for r, g, b in rgb) < len(rgb) * .1,
                    'Possible missing shader: ' + name)
            require(max(map(sum, rgb)) - min(map(sum, rgb)) > 35, 'Nearly blank: ' + name)
        jpg.replace(output)
    print(output, f'({output.stat().st_size:,} bytes)')


if __name__ == '__main__':
    main()
