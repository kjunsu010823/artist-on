"""ARTIST ON Studio only. Uses only in-app images. Never installs, injects device input, changes settings or clears data."""
import argparse
import json
from pathlib import Path
import re
import subprocess
import time

PACKAGE = 'com.musictycoon.game.artistonstudio'
SHOTS = ('scene0', 'scene1', 'scene9', 'scene14', 'band')


def require(value, message):
    if not value:
        raise RuntimeError(message)


def summarize(raw, run):
    lines = raw.strip().splitlines()
    require(lines and lines[0] == f'START run={run} package={PACKAGE}', 'Wrong run or package')
    require(lines[-1] == 'PASS' and 'TITLE' in lines and 'BAND members=4 room=2 pinned=1 playing=1 muted=1' in lines, 'Incomplete run')
    rows = lambda key: [dict(re.findall(r'(\w+)=([\w.-]+)', line)) for line in lines if line.startswith(key)]
    scenes = rows('SCENE ')
    require([int(r['step']) for r in scenes] == list(range(15)), 'Missing or duplicate scenes')
    for i, r in enumerate(scenes):
        expected = (sum(i >= at for at in steps) for steps in ((2, 5, 8, 10), (1, 4, 7, 12), (0, 3, 6, 9, 11)))
        require(tuple(int(r[k]) for k in ('members', 'staff', 'rooms')) == tuple(expected), 'Wrong roster or building at scene ' + str(i))
        require(int(r['published']) == int(i == 14) and int(r['cash']) == (192500 if i == 14 else 150000), 'Unexpected payout')
    windows = rows('ON_STAGE RUN ')
    require(len(windows) >= 5 and all(r['playing'] == '1' and r['variant'] == 'after' and int(r['renders']) > 0 for r in windows), 'Insufficient rendering windows')
    require(all(int(a['sample']) < int(b['sample']) for a, b in zip(windows, windows[1:])), 'Playback stalled')
    seconds = sum(float(r['dt']) for r in windows)
    require(seconds >= 4.99, 'Short sample')
    return dict(package=PACKAGE, run=run, result='PASS', display=rows('DISPLAY ')[0],
                scenes=len(scenes), debut=scenes[-1], members=4, audio='game muted; sample clock only',
                seconds=round(seconds, 3), windows=len(windows),
                frameFps=round(sum(int(r['frames']) for r in windows) / seconds, 3),
                worldFps=round(sum(int(r['renders']) for r in windows) / seconds, 3),
                maxPoseMs=max(float(r['poseSampleMs']) for r in windows))


def summarize_rooms(raw, run):
    lines = raw.strip().splitlines()
    require(lines and lines[0] == f'START run={run} package={PACKAGE}', 'Wrong run or package')
    require(lines[-1] == 'PASS', 'Incomplete room run')
    display = [dict(re.findall(r'(\w+)=(\d+)', line)) for line in lines if line.startswith('DISPLAY ')]
    require(len(display) == 1 and int(display[0]['width']) > int(display[0]['height']), 'Expected landscape capture')
    settled = [line for line in lines if line.startswith('SETTLED ')]
    require(settled == ['SETTLED navy','SETTLED duo'], 'Missing focus settlement before home view')
    expected = {}
    for name, room in [('recording', 3), ('workshop', 1), ('lounge', 4), ('office', 0)]:
        for level in range(1, 4):
            expected[name+str(level)] = (room, level, 15, 'quiet', '1234' if room == 4 else 'none')
    for actor in range(4):
        expected['take'+str(actor)] = (3, 1, 1 << actor, 'quiet', 'none')
    expected['manager'] = (0, 1, 0, 'quiet', 'none')
    for name, mask, seats in [('navy', 8, '4000'), ('duo', 9, '1400')]:
        for suffix, mode in [('Home', 'home'), ('Focus', 'pinned'), ('Wide', 'quiet')]:
            expected[name+suffix] = (4, 1, mask, mode, seats)
    expected['navyVinyl'] = (4, 1, 8, 'quiet', '0004')
    expected['navyReturn'] = (4, 1, 8, 'quiet', '4000')
    rows = [dict(re.findall(r'(\w+)=(\w+)', line)) for line in lines if line.startswith('ROOM ')]
    names = [r['name'] for r in rows]
    require(len(names) == len(expected) and set(names) == set(expected), 'Missing, duplicate or unexpected room frame')
    require(names.index('navyWide') < names.index('navyVinyl') < names.index('navyReturn'), 'Incorrect LP sequence')
    for r in rows:
        values = tuple(int(r[k]) for k in ('room', 'level', 'mask')) + (r['mode'], r['seats'])
        require(values == expected[r['name']], 'Room/seat mismatch at ' + r['name'])
    return dict(package=PACKAGE, run=run, result='PASS', display=display[0], frames=rows,
                seatKey='Left sofa, right sofa, stool, deck. 0 empty, 1 Haram, 2 Sage, 3 Plum, 4 Navy.',
                units='Actual game framebuffers, transient stage state, no device FPS or thermal measurement.')


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--adb', required=True)
    parser.add_argument('--serial', required=True)
    parser.add_argument('--port', type=int)
    parser.add_argument('--out', required=True, type=Path)
    parser.add_argument('--images', action='store_true', help='Request five Unity framebuffer PNGs and 48 post-measurement JPEG frames')
    parser.add_argument('--rooms', action='store_true', help='Capture four rooms LV1-3, solo takes, manager, and 3D/focus/LP seats in a separate transient run')
    parser.add_argument('--collect', action='store_true', help='Collect an existing run without launching anything')
    args = parser.parse_args()
    require(not (args.rooms and args.images), 'Use --rooms alone; it includes room screenshots')
    require(re.fullmatch(r'[A-Za-z0-9_-]{3,128}', args.serial) and not args.serial.startswith(('emulator-', 'adb-')), 'USB serial required')
    base = [args.adb]
    if args.port is not None:
        require(1 <= args.port <= 65535, 'Bad port')
        base.extend(['-P', str(args.port)])
    stop = time.monotonic() + 180

    def call(*cmd, allow_absent=False, usb=False):
        remaining = stop - time.monotonic()
        require(remaining > 0, 'Session deadline exceeded')
        selection = ['-d'] if usb else ['-s', args.serial]
        proc = subprocess.run(base + selection + list(cmd), capture_output=True, timeout=min(15, remaining))
        if proc.returncode and allow_absent and proc.returncode == 1:
            return ''
        require(proc.returncode == 0, 'USB command failed, check port, authorization, and serial')
        return proc.stdout.decode('utf-8-sig', 'replace').strip()

    def shell(*cmd, **kw):
        return call('shell', *cmd, **kw)

    require(call('get-serialno', usb=True) == args.serial and call('get-state') == 'device', 'Specified USB device not ready')
    request = args.out / 'request.json'
    if args.collect:
        data = json.loads(request.read_text(encoding='utf-8'))
        require(data['package'] == PACKAGE and re.fullmatch(r'\d{13}', data['run']), 'Bad request file')
    else:
        require(not args.out.exists(), 'Use a new output directory or --collect')
        launcher = shell('cmd', 'package', 'resolve-activity', '--brief', '--user', 'current', PACKAGE).splitlines()
        require(launcher and re.fullmatch(re.escape(PACKAGE) + r'/[A-Za-z0-9_.$]+', launcher[-1]), 'Studio launcher missing')
        require(not shell('pidof', '-s', PACKAGE, allow_absent=True), 'Existing Studio session left untouched')
        policy = shell('dumpsys', 'window', 'policy')
        require(re.search(r'\bshowing=false\b', policy) and not re.search(r'\bshowing=true\b', policy) and
                'mWakefulness=Awake' in shell('dumpsys', 'power'), 'Require an awake unlocked phone')
        if args.rooms:
            home = shell('cmd', 'package', 'resolve-activity', '--brief', '--user', 'current',
                         '-a', 'android.intent.action.MAIN', '-c', 'android.intent.category.HOME').splitlines()
            require(home and '/' in home[-1], 'Cannot identify home launcher')
            focus = [line for line in shell('dumpsys', 'window').splitlines() if 'mCurrentFocus=' in line]
            require(any(home[-1].split('/')[0]+'/' in line for line in focus), 'Leave phone on the home screen')
        data = dict(package=PACKAGE, run=str(time.time_ns() // 1_000_000), images=args.images or args.rooms, rooms=args.rooms)
        args.out.mkdir(parents=True, exist_ok=False)
        request.write_text(json.dumps(data), encoding='utf-8')
        reply = shell('am', 'start', '--user', 'current', '-n', launcher[-1],
                      '--es', 'stage', 'after', '--es', 'orient', 'wide', '--es', 'studioSmoke', data['run'],
                      '--ez', 'studioImages', str(data['images']).lower(), '--ez', 'studioRooms', str(args.rooms).lower())
        require('Error' not in reply and 'Exception' not in reply, 'Studio launch rejected')
    remote = f"/sdcard/Android/data/{PACKAGE}/files/studio-{data['run']}"
    previous = None
    while time.monotonic() < stop:
        raw = shell('cat', remote + '.txt', allow_absent=True)
        # Older platform-tools may emit the shell error as stdout before the app creates the file.
        if raw and 'No such file or directory' not in raw:
            require(raw.splitlines()[0] == f"START run={data['run']} package={PACKAGE}", 'Wrong QA session')
            (args.out / 'smoke.txt').write_text(raw + '\n', encoding='utf-8')
            state = raw.splitlines()[-1]
            if state != previous:
                print(state, flush=True)
                previous = state
            require(not state.startswith('ABORT'), 'QA stopped by game, no screenshots collected')
            if state == 'PASS':
                rooms = data.get('rooms', False)
                summary = (summarize_rooms if rooms else summarize)(raw, data['run'])
                if data['images']:
                    shots = tuple(r['name'] for r in summary['frames']) if rooms else SHOTS
                    for name in shots:
                        image = args.out / (name + '.png')
                        call('pull', remote + '-' + name + '.png', str(image))
                        with image.open('rb') as stream:
                            header = stream.read(24)
                        require(header.startswith(b'\x89PNG\r\n\x1a\n') and
                                int.from_bytes(header[16:20], 'big') == int(summary['display']['width']) and
                                int.from_bytes(header[20:24], 'big') == int(summary['display']['height']), 'Invalid PNG')
                    summary['images'] = list(shots)
                    if not rooms:
                        reel = args.out / 'levels.mjpg'
                        call('pull', remote + '.mjpg', str(reel))
                        require(reel.read_bytes().count(b'\xff\xd8\xff') == 48, 'Incomplete in-app video')
                        summary['frames_after_measurement'] = 48
                result = json.dumps(summary, indent=2)
                (args.out / 'summary.json').write_text(result + '\n', encoding='utf-8')
                print(result)
                return
        time.sleep(.8)
    raise RuntimeError('Deadline reached; no automatic restart. Use --collect after reconnecting the same USB device.')


if __name__ == '__main__':
    main()
