"""Read the fixed and animated Ensemble.mp4 clips. No source frames are written."""
from pathlib import Path
from fractions import Fraction
import json
import argparse
import subprocess
import numpy as np


WIDTH, HEIGHT, STAGE = 1460, 720, 620
FRAMES, FPS = 60, 10
DELTA, PIXELS = 28, 18
# Rectangles in top-left pixel coordinates of the 1672 x 941 original artwork.
# Control regions are textured but stationary in both rehearsals.
PLAY = {
    'vocal_lips': (640,326,34,25), 'piano_hands': (382,524,122,94),
    'drums_screen_left': (870,362,126,96), 'drums_screen_right': (1003,336,92,111),
    'guitar_pick': (1160,517,80,96), 'guitar_fret': (1293,542,68,74),
    'vocal_eyes': (597,280,83,44), 'piano_eyes': (400,432,62,62),
    'drummer_eyes': (906,294,90,42), 'guitarist_eyes': (1216,406,60,54),
}
STATIC = {'wall': (366,233,70,70), 'mic_stand': (682,575,26,37),
          'rug': (784,685,151,76), 'amp': (1453,527,95,68)}


def screen(rect):
    x,y,w,h = rect
    scale = STAGE / 804
    return [int((x-836)*scale + WIDTH/2), int((y-470.5)*scale + STAGE/2),
            int(w*scale), int(h*scale)]


def measure(frames, rect):
    x,y,w,h = screen(rect)
    crop = frames[:, y:y+h, x:x+w].astype(np.int16)
    delta = np.abs(np.diff(crop, axis=0))
    counts = (delta >= DELTA).sum(axis=(1,2))
    return dict(transitions=int((counts >= PIXELS).sum()), peak_pixels=int(counts.max()),
                peak_delta=int(delta.max()))


def report(src):
    src = src.resolve() / "Ensemble.mp4"
    meta = json.loads(subprocess.check_output(['ffprobe','-v','error','-select_streams','v:0',
                  '-show_entries','stream=width,height,avg_frame_rate','-of','json',str(src)]))
    video = meta['streams'][0]
    if (video['width'],video['height'],Fraction(video['avg_frame_rate'])) != (WIDTH,HEIGHT,FPS):
        raise RuntimeError('Unexpected video geometry or fps in '+str(src))
    data = subprocess.check_output(['ffmpeg','-nostdin','-v','error','-xerror','-i',str(src),
                     '-map','0:v:0','-pix_fmt','gray','-f','rawvideo','-'])
    if len(data) != WIDTH*HEIGHT*FRAMES:
        raise RuntimeError('Expected 60 frames in '+str(src))
    frames = np.frombuffer(data,np.uint8).reshape(FRAMES,HEIGHT,WIDTH)
    return {'source':src.parent.name,
            'members':{k:measure(frames,rect) for k,rect in PLAY.items()},
            'controls':{k:measure(frames,rect) for k,rect in STATIC.items()}}


def main():
    cli = argparse.ArgumentParser()
    cli.add_argument("static_cels",type=Path)
    cli.add_argument("animated_cels",type=Path)
    args = cli.parse_args()
    path = args.animated_cels / "motion-regions.json"
    before,after = report(args.static_cels),report(args.animated_cels)
    failures = []
    for k in PLAY:
        if before['members'][k]['transitions'] != 0 or after['members'][k]['transitions'] < 2:
            failures.append('Missing distinct onset/return or nonstationary baseline in '+k)
    for stage in [before, after]:
        for k,v in stage['controls'].items():
            if v['transitions'] > 0:
                failures.append('Unexpected motion in '+stage['source']+' '+k)
    result = {
        'pass':not failures, 'failures':failures, 'before':before, 'after':after,
        'test':{'width':WIDTH,'height':HEIGHT,'fps':FPS,'adjacent_pairs':FRAMES-1,
                'min_abs_gray_delta_8bit':DELTA,'min_pixels_per_transition':PIXELS,
                'rectangles_xywh':{k:screen(v) for k,v in {**PLAY,**STATIC}.items()}},
        'scope':'Visible change in named regions vs prior stationary cel and four control regions. Does not test hand contact, beat timing, or device performance.',
    }
    path.write_text(json.dumps(result,ensure_ascii=False,separators=(',',':'))+'\n',encoding='utf-8')
    for s in (before, after):
        print(s['source'],{k:v['transitions'] for k,v in s['members'].items()},
              'control transitions',sum(v['transitions'] for v in s['controls'].values()))
    if failures:
        raise RuntimeError('; '.join(failures))
    print('REGIONS PASS',path)


if __name__=='__main__':
    main()
