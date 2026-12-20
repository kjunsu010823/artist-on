"""Read only the QA app's log, screenrecord and game mixer WAV. Never queries a device."""
import argparse, csv, io, json, re, subprocess, wave
from pathlib import Path

import numpy as np

def command(*args):
    return subprocess.check_output(["ffmpeg", "-nostdin", "-hide_banner", "-v", "error", "-xerror", *map(str, args)])

def read_log(path):
    raw = path.read_bytes()
    text = raw.decode("utf-16" if raw.startswith(b"\xff\xfe") else "utf-8-sig", errors="replace")
    data = {}
    for phase,line in re.findall(r"ON_STAGE (READY|START|RUN|MIX) ([^\r\n]+)", text):
        row = dict(re.findall(r"(\w+)=([\w+.-]+)", line))
        if phase == "READY":
            data = {"RUN":[]}
        if phase == "RUN":
            data.setdefault("RUN",[]).append(row)
        else:
            data[phase] = row
    if not {"READY", "START", "MIX", "RUN"} <= data.keys():
        raise ValueError("Need READY, START, RUN and MIX for one full launch. Found "+str(data.keys()))
    return data

def first_scene(path):
    # Both this filter and the export use FFmpeg's default zero-based input timeline.
    output=command("-i", path, "-an","-vf",
        "scale=128:72:flags=area,format=yuv420p,signalstats,metadata=mode=print:key=lavfi.signalstats.YAVG:file=-",
        "-f","null","-").decode()
    levels = [(float(t),float(y)) for t,y in re.findall(
        r"pts_time:([-\d.e+]+)\s+lavfi\.signalstats\.YAVG=([-\d.e+]+)",output)]
    # A black preroll is drawn by the review package. Keep the first visible game frame.
    for i in range(1,len(levels)-1):
        if levels[i-1][1]<26 and min(levels[i][1],levels[i+1][1])>31:
            return levels[i][0],levels[-1][0]
    raise ValueError("No clear black-to-scene edge. Check capture and pass --first SECONDS explicitly.")

def pcm(path,rate):
    stream = command("-i",path,"-vn","-ac","1","-ar",rate,"-f","f32le","-")
    return np.frombuffer(stream,dtype="<f4").astype("float64")

def align(ref, take, hz, at, a, b):
    # Normalized cross-correlation matches shape independently of app volume.
    i,j = round(a*hz),round(b*hz)
    x = take[i:j].copy()
    x -= x.mean()
    width=len(x)
    if width<hz//2 or np.std(x)<1e-5:
        raise ValueError("Not enough non-silent listener output")
    expected=round((at+a)*hz)
    def candidate(left,right):
        r=ref[left:right]
        n=1<<(len(r)+width-2).bit_length()
        corr=np.fft.irfft(np.fft.rfft(r,n)*np.fft.rfft(x[::-1],n),n)[width-1:len(r)]
        def sums(q):
            c=np.cumsum(np.r_[0.,q])
            return c[width:]-c[:-width]
        power=sums(r*r)-sums(r)**2/width
        norm=corr/np.sqrt(np.maximum(power,1e-18)*np.dot(x,x))
        peak=int(np.argmax(norm))
        return {"wavZeroInSong":(peak+left-i)/hz,"correlation":round(float(norm[peak]),6)}
    result=candidate(max(0,expected-hz),min(len(ref),expected+width+hz))
    if result["correlation"]<.70:
        result=candidate(0,len(ref))
    return result

def analyse(opts):
    stages=read_log(opts.log)
    ready=stages["READY"]
    start=stages["START"]
    rec=stages["MIX"]
    variant=ready["variant"]
    if any(x["variant"]!=variant for x in [start,rec,*stages["RUN"]]):
        raise ValueError("Multiple variants in a single capture")
    data=[s for s in stages["RUN"] if float(s["t"])<=6.25]
    if len(data)<4: raise ValueError("Need at least four complete RUN windows over six seconds")
    dt=sum(float(r["dt"]) for r in data)
    start_at=int(start["sample"])/int(start["hz"])
    using=int(ready["at"])
    fps=sum(int(r["frames"]) for r in data)/dt
    scene_rate=sum(int(r["renders"]) for r in data)/dt
    sample_advance=(int(data[-1]["sample"])-int(start["sample"]))/int(start["hz"])
    output_rate=int(rec["rate"])
    offset=float(rec["firstDsp"])-float(start["dsp"])
    if abs(offset-float(rec["offsetMs"])*.001)>.0001 or abs(offset)>.5:
        raise ValueError("Mixer timestamp does not match launch or the audio clock reset")
    with wave.open(str(opts.wav),"rb") as snd:
        if (snd.getframerate(),snd.getnframes(),snd.getsampwidth(),snd.getnchannels()) != (output_rate,int(rec["frames"]),2,1):
            raise ValueError("MIX format or length does not match WAV")
    hz=12000
    ref=pcm(opts.track,hz)
    take=pcm(opts.wav,hz)
    loud=np.flatnonzero(abs(take)>.001)
    if not loud.size: raise ValueError("No game audio at the listener")
    end=min(5.55,len(ref)/hz-using-.18)
    early=align(ref,take,hz,using,.55,2.5)
    late=align(ref,take,hz,using,3.6,end)
    corr=align(ref,take,hz,using,.55,end)
    first,last=first_scene(opts.video) if opts.first is None else (opts.first,None)
    if last is not None and last-first<5.92: raise ValueError("Capture ended too soon")
    warnings=[]
    if abs(start_at-using)>.12: warnings.append("Source did not begin at the requested second")
    if not all(int(s["playing"])==1 for s in data):warnings.append("Playback stopped during measurement")
    if abs(sample_advance-dt)>.18:warnings.append("Unexpected playback advance or loop in measurement")
    if corr["correlation"]<.7 or abs(corr["wavZeroInSong"]-using)>.25:
        warnings.append("Review song identity or timing before using the clip")
    if abs(early["wavZeroInSong"]-late["wavZeroInSong"])>.030:
        warnings.append("Waveform drift exceeds 30 ms across the take")
    delay=offset+start_at-corr["wavZeroInSong"]
    stats={
        "variant":variant,"requestedSeconds":using,"capturedSeconds":round(dt,3),
        "targetFps":int(start["target"]),"appFps":round(fps,3),"worldFps":round(scene_rate,3),
        "lensHeightMin":min(float(r["low"]) for r in data),"lensHeightMax":max(float(r["high"]) for r in data),
        "poseVsRenderSampleMaxMs":max(float(r["poseSampleMs"]) for r in data),
        "sourceAdvanceSeconds":round(sample_advance,5),
        "sourceAtStartSeconds":round(start_at,6),
        "firstGameScreenPts":first,"wavFirstDspRelativeToStartMs":round(offset*1000,3),
        "firstAboveMinus60dBRelativeToStartMs":round((float(loud[0])/hz+offset)*1000,3),
        "listenerRms":round(float(np.sqrt(np.mean(take*take))),6),
        "waveform":corr,"waveformEarly":early,"waveformLate":late,
        "listenerLagAgainstStartSampleMs":round(delay*1000,3),
        "earlyToLatePhaseDifferenceMs":round((late["wavZeroInSong"]-early["wavZeroInSong"])*1000,3),
        "warnings":warnings,
        "notes":"Unity mixer and assigned source position, not Android display or speaker latency. Alignment uses first visible scene frame and mixer DSP, preserving observed waveform offset."
    }
    if all("strengthMin" in r and "strengthMax" in r for r in data):
        stats["strengthMin"]=min(float(r["strengthMin"]) for r in data)
        stats["strengthMax"]=max(float(r["strengthMax"]) for r in data)
    print(json.dumps(stats,indent=2))
    opts.out.mkdir(exist_ok=True,parents=True)
    (opts.out/"summary.json").write_text(json.dumps(stats,indent=2)+"\n",encoding="utf-8")
    with (opts.out/"run.csv").open("w",newline="",encoding="utf-8") as f:
        writer=csv.DictWriter(f,fieldnames=list(stages["RUN"][0]))
        writer.writeheader()
        writer.writerows(stages["RUN"])
    if warnings:
        raise ValueError("; ".join(warnings))
    if opts.only_summary:return
    # Preserve actual game output. Only remove preroll and align to clock zero.
    frames=round(offset*output_rate)
    shift=f"adelay={frames}S:all=1" if frames>=0 else f"atrim=start_sample={-frames}"
    paired=opts.out/"aligned.mp4"
    flt=(f"[0:v]trim=start={max(0.,first-.00002):.6f},setpts=PTS-STARTPTS,fps=30,format=yuv420p[v];"
         f"[1:a]{shift},asetpts=PTS-STARTPTS[a]")
    command("-y","-i",opts.video,"-i",opts.wav,"-filter_complex",flt,
            "-map","[v]","-map","[a]","-t","6","-c:v","libx264","-preset","fast",
            "-crf","16","-c:a","aac","-b:a","128k","-movflags","+faststart",paired)
    command("-y","-i",paired,"-frames:v","1",opts.out/"first.png")

if __name__=="__main__":
    p=argparse.ArgumentParser()
    for key in ("log","video","wav","track","out"):p.add_argument(key,type=Path)
    p.add_argument("--first",type=float,help="PTS of first game frame, only after direct inspection")
    p.add_argument("--only-summary",action="store_true")
    analyse(p.parse_args())
