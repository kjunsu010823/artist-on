"""Validate adjacent 3D studio captures rendered by Review.ps1 -Studio or -Rooms with -Motion."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import hashlib, csv, json, sys
from verify_motion import sample, moved, require


def check(prev, here):
    def pairs(root):
        with (root/'screens/states.csv').open(encoding='utf-8-sig') as f:
            rows = list(csv.DictReader(f))
        count=42 if any(r['image']=='Workshop1460.png' for r in rows) else 30
        require(len(rows)==count and len(set(r['image'] for r in rows))==count,'Missing states')
        require('console errors: 0' in (root/'summary.txt').read_text(encoding='utf-8-sig'),'Console errors')
        return {r['image']:hashlib.sha256((root/'screens'/r['image']).read_bytes()).digest() for r in rows}
    before, after=pairs(prev),pairs(here)
    require(before.keys()==after.keys(),'Non-matching image names')
    names='Loft Piano Arrival Ensemble Unison Finish Interiors Founders Rise Sessions'.split()
    if 'Booth1460.png' in before:
        require((prev/'screens/states.csv').read_bytes()==(here/'screens/states.csv').read_bytes(),'UI state changed')
        names='Booth Mix Midi Sofa Vinyl Takes Arrange Break Rotation Transfer'.split()
        if 'Workshop1460.png' in before:
            names.extend(['Office','Workshop','Recording','Lounge'])
    def compare(name):
        old,pcm=sample(prev/(name+'.mp4'),10)
        new,other=sample(here/(name+'.mp4'),10)
        require(pcm==other, 'Changed comparison audio '+name)
        return name,sum(moved(x,y) for x,y in zip(old,new)),sum(moved(x,y) for x,y in zip(new,new[1:]))
    with ThreadPoolExecutor(3) as pool:
        rows=list(pool.map(compare,names))
    with (here/'motion.csv').open('w',newline='') as f:
        writer=csv.writer(f)
        writer.writerow(['scene','frames','moving_transitions','different_from_baseline'])
        for name,diff,moving in rows:
            writer.writerow([name,60,moving,diff])
    out=dict(before=prev.name,after=here.name,changed=[name for name in after if before[name]!=after[name]],
             frames={k:v for k,v,_ in rows},audio_matched=len(rows))
    (here/'studio.json').write_text(json.dumps(out,indent=2),encoding='utf-8')
    print(len(out['changed']),out['frames'])


if __name__=='__main__':
    check(*map(Path,sys.argv[1:]))
