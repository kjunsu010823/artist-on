"""USB-only Studio QA. No installation, device screenshots, logcat, input injection, settings changes or save access."""
import argparse
import hashlib
import json
import math
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import time
import zipfile


PACKAGE = 'com.musictycoon.game.artistonstudio'
WIDTH, HEIGHT, FPS, FRAMES = 1460, 720, 20, 160
MARKS = {50: 'phrase', 70: 'voice', 128: 'pause', 152: 'rest'}


def require(ok, why):
    if not ok:
        raise RuntimeError(why)


def summarize(raw, run):
    lines = raw.splitlines()
    require(lines and lines[0] == f'START run={run} package={PACKAGE}', 'Mismatched run')
    require(lines[-1] == 'PASS' and len(lines) == 8, 'Incomplete QA record')

    def row(index, kind):
        require(lines[index].startswith(kind + ' '), 'Missing ' + kind)
        return dict(re.findall(r'(\w+)=([\w.-]+)', lines[index]))

    display = row(1, 'DISPLAY')
    require(int(display['width']) > int(display['height']) > 0 and
            (int(display['renderWidth']), int(display['renderHeight'])) == (WIDTH, HEIGHT) and
            int(display['target']) == 60, 'Wrong display or room size')
    clock = row(2, 'TIMED')
    dt, n = float(clock['seconds']), int(clock['renders'])
    p95, worst = float(clock['p95Ms']), float(clock['maxMs'])
    require(8 <= dt < 160 and n == int(clock['frames']) and n > 1 and clock['level'] == '2' and
            clock['readbacks'] == '0' and math.isfinite(worst) and 0 < p95 <= worst, 'Invalid timing window')
    levels = [row(i, 'LEVEL') for i in range(3, 6)]
    for expected, level in enumerate(levels, start=1):
        require(int(level['level']) == expected and int(level['frames']) == FRAMES and
                abs(float(level['singing70'])-1) < .001 and abs(float(level['paused152'])) < .001,
                'Missing level or wrong vocal state')
    capture = row(6, 'CAPTURE')
    require(capture == dict(frames=str(FRAMES), fps=str(FPS), levels='3', png='483'), 'Invalid capture count')
    return dict(run=run, package=PACKAGE, display=display, levels=levels, artist=0, room=2,
                timing=dict(level=2, seconds=dt, target=60, renderedFrames=n,
                            rendersPerSecond=round(n/dt, 3), p95FrameMs=p95, worstFrameMs=worst,
                            readbacks=0, scope='Unity Update and RainPractice.Draw, not GPU presentation'),
                capture=dict(levels=[1, 2, 3], timelineFps=FPS, framesPerLevel=FRAMES, png=483, audio=False,
                             source='Room RenderTexture, fixed time after measurement',
                             marks=MARKS, pausedFrom=120))


def extract(archive, out):
    # Read only hard-coded entries. zipfile also checks each PNG's ZIP CRC.
    expected = []
    for level in (1, 2, 3):
        (out / f'LV{level}/frames').mkdir(parents=True, exist_ok=True)
        expected.extend([f'LV{level}/empty.png', f'LV{level}/poses.csv'])
        expected.extend(f'LV{level}/frames/{i:03}.png' for i in range(FRAMES))
    with zipfile.ZipFile(archive) as bundle:
        require(sorted(bundle.namelist()) == sorted(expected), 'Missing or unexpected captures')
        for key in expected:
            if key.endswith('poses.csv'):
                require(bundle.getinfo(key).file_size < 32_768, 'Unexpected CSV size')
                text = bundle.read(key).decode('utf-8-sig')
                lines = text.splitlines()
                require(len(lines) == FRAMES+1 and lines[0] == 'frame,arm,eyes,lip,step,singing,lean,lift', 'Pose header/count')
                for i, line in enumerate(lines[1:]):
                    cols = line.split(',')
                    require(len(cols) == 8 and cols[0] == str(i) and all(math.isfinite(float(v)) for v in cols),
                            'Invalid pose row')
                require(abs(float(lines[71].split(',')[5])-1) < .001 and
                        abs(float(lines[153].split(',')[5])) < .001, 'Unexpected singing CSV')
                (out / key).write_bytes(text.encode('utf-8'))
                continue
            require(200 < bundle.getinfo(key).file_size < 4_500_000, 'Unexpected PNG size')
            image = bundle.read(key)
            require(image.startswith(b'\x89PNG\r\n\x1a\n') and image.endswith(b'IEND\xaeB\x60\x82') and
                    int.from_bytes(image[16:20], 'big') == WIDTH and
                    int.from_bytes(image[20:24], 'big') == HEIGHT, 'Bad image ' + key)
            (out / key).write_bytes(image)
    hashes = {}
    for level in (1, 2, 3):
        folder = out / f'LV{level}'
        shutil.copyfile(folder / 'empty.png', out / f'lv{level}-empty.png')
        for frame, mark in MARKS.items():
            shutil.copyfile(folder / f'frames/{frame:03}.png', out / f'lv{level}-{mark}.png')
        for mark in ['empty', *MARKS.values()]:
            name = f'lv{level}-{mark}.png'
            hashes[name] = hashlib.sha256((out / name).read_bytes()).hexdigest()
        require(hashes[f'lv{level}-empty.png'] != hashes[f'lv{level}-voice.png'], 'No visible singer at F070')
    require(len({hashes[f'lv{level}-empty.png'] for level in (1, 2, 3)}) == 3, 'Empty levels look identical')
    return hashes


def encode(out, ffmpeg, ffprobe):
    film = out / 'SOLO.mp4'
    subprocess.run([ffmpeg, '-nostdin', '-v', 'error', '-xerror', '-y', '-framerate', str(FPS),
                    '-start_number', '0', '-i', str(out / 'LV2/frames/%03d.png'), '-frames:v', str(FRAMES),
                    '-an', '-c:v', 'libx264', '-crf', '14', '-preset', 'veryfast', '-pix_fmt', 'yuv420p',
                    '-movflags', '+faststart', str(film)], check=True, timeout=90)
    streams = json.loads(subprocess.check_output(
        [ffprobe, '-v', 'error', '-count_frames', '-show_entries',
         'stream=codec_type,nb_read_frames,width,height,avg_frame_rate,duration', '-of', 'json', str(film)],
        timeout=30))['streams']
    require(len(streams) == 1 and streams[0]['codec_type'] == 'video', 'Unexpected streams')
    s = streams[0]
    require((s['width'], s['height']) == (WIDTH, HEIGHT) and int(s['nb_read_frames']) == FRAMES and
            s['avg_frame_rate'] == f'{FPS}/1' and float(s['duration']) == FRAMES/FPS, 'Invalid encoded video')
    return s


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--adb', required=True)
    parser.add_argument('--serial', required=True)
    parser.add_argument('--port', type=int)
    parser.add_argument('--out', type=Path, required=True)
    parser.add_argument('--collect', action='store_true', help='Resume transfer for request.json without a launch')
    parser.add_argument('--no-video', action='store_true', help='Keep PNG sequence without encoding a preview')
    parser.add_argument('--ffmpeg', default='ffmpeg')
    parser.add_argument('--ffprobe', default='ffprobe')
    args = parser.parse_args()
    require(re.fullmatch(r'[A-Za-z0-9_-]{3,128}', args.serial) and
            not args.serial.startswith(('emulator-', 'adb-')), 'Physical USB serial required')
    require(args.no_video or (shutil.which(args.ffmpeg) and shutil.which(args.ffprobe)), 'Need FFmpeg and FFprobe or --no-video')
    base = [args.adb]
    if args.port is not None:
        require(1 <= args.port <= 65535, 'Invalid port')
        base += ['-P', str(args.port)]
    deadline = time.monotonic() + 410

    def call(*cmd, usb=False, absent=False, timeout=15):
        left = deadline - time.monotonic()
        require(left > 0, 'Session deadline reached')
        which = ['-d'] if usb else ['-s', args.serial]
        proc = subprocess.run(base + which + list(cmd), capture_output=True, timeout=min(timeout, left))
        if proc.returncode == 1 and absent and (not proc.stderr.strip() or b'No such file' in proc.stderr):
            return ''
        require(proc.returncode == 0, 'USB command failed. Check the selected physical device and Studio installation.')
        return proc.stdout.decode('utf-8-sig', 'replace').strip()

    def shell(*cmd, **options):
        return call('shell', *cmd, **options)

    require(call('get-serialno', usb=True) == args.serial and call('get-state') == 'device',
            'Expected one authorized USB device matching the specified serial')
    out = args.out.resolve()
    request = out / 'request.json'
    if args.collect:
        data = json.loads(request.read_text(encoding='utf-8'))
        require(data.get('package') == PACKAGE and re.fullmatch(r'[0-9]{13}', data['run']), 'Invalid request')
        run = data['run']
    else:
        require(not out.exists(), 'Choose a fresh output folder, or --collect after an interrupted transfer')
        launcher = shell('cmd', 'package', 'resolve-activity', '--brief', '--user', 'current', PACKAGE).splitlines()
        require(launcher and re.fullmatch(re.escape(PACKAGE)+r'/[A-Za-z0-9_.$]+', launcher[-1]), 'Studio target missing')
        require(not shell('pidof', '-s', PACKAGE, absent=True), 'Existing Studio session left untouched')
        policy = shell('dumpsys', 'window', 'policy')
        require(re.search(r'\bshowing=false\b', policy) and not re.search(r'\bshowing=true\b', policy)
                and 'mWakefulness=Awake' in shell('dumpsys', 'power'), 'Require an awake, unlocked phone')
        run = str(time.time_ns() // 1_000_000)
        out.mkdir(parents=True, exist_ok=False)
        request.write_text(json.dumps(dict(run=run, package=PACKAGE)), encoding='utf-8')
        result = shell('am', 'start', '--user', 'current', '-n', launcher[-1],
                       '--es', 'stage', 'after', '--es', 'orient', 'wide', '--es', 'studioSolo', run)
        require('Error' not in result and 'Exception' not in result, 'Studio launch failed')
    remote = f'/sdcard/Android/data/{PACKAGE}/files/studio-solo-{run}'
    last = ''
    wait = time.monotonic() + 190
    while time.monotonic() < wait:
        raw = shell('cat', remote+'.txt', absent=True)
        if raw:
            lines = raw.splitlines()
            require(lines[0] == f'START run={run} package={PACKAGE}', 'Wrong Studio request')
            (out / 'solo.txt').write_text(raw+'\n', encoding='utf-8')
            if lines[-1] != last:
                print(lines[-1], flush=True)
                last = lines[-1]
            require(not last.startswith('ABORT'), 'App stopped. No captures collected.')
            if last == 'PASS':
                summary = summarize(raw,run)
                break
        time.sleep(.8)
    else:
        raise RuntimeError('No completed run. No automatic restart. Use --collect to retry transfer.')
    with tempfile.TemporaryDirectory(dir=out) as tmp:
        archive = Path(tmp) / 'room.zip'
        call('pull', remote+'.zip', str(archive), timeout=210)
        summary['capture']['zipBytes'] = archive.stat().st_size
        summary['capture']['sha256'] = extract(archive,out)
    if not args.no_video:
        summary['preview'] = encode(out,args.ffmpeg,args.ffprobe)
    summary['result'] = 'PASS'
    (out / 'summary.json').write_text(json.dumps(summary, indent=2)+'\n', encoding='utf-8')
    print(json.dumps(dict(result='PASS', timing=summary['timing'], run=run)), flush=True)


if __name__ == '__main__':
    main()
