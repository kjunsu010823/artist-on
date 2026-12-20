"""Read a 20- or 30-minute ABBA run from ARTIST ON Moments. Only 'start' launches the app."""
from pathlib import Path
import argparse, csv, io, json, math, re, statistics, subprocess, sys, time

PACKAGE="com.musictycoon.game.artistonmoments"
HEADER="unixMs,elapsed,phase,policy,inPhase,dt,target,frames,renders,appFps,worldFps,maxFrameMs,slow100ms,trackMs,playing,batteryDeciC,level,scale,plugged,status,thermal,width,height"
ORDER=["full","adaptive","adaptive","full"]

def check(condition,message):
    if not condition: raise ValueError(message)

def encode(value):
    return json.dumps(value,ensure_ascii=False,indent=2,allow_nan=False)+"\n"

def read_status(value):
    data=dict(re.findall(r"(\w+)=([a-zA-Z0-9._-]+)",value))
    check(value.startswith("ON_SOAK ") and data.get("state") in {"warmup","running","aborted","completed"},"Invalid status")
    return data

class Client:
    def __init__(self,opts):
        self.opts=opts
        serial=opts.serial or ""
        check(re.fullmatch(r"[A-Za-z0-9_-]{3,128}",serial) and not serial.startswith(("emulator-","adb-")),
              "Pass --serial with the USB device serial, not a TCP address or a wireless pairing ID")
        self.argv=[str(opts.adb)]
        if opts.port is not None:
            check(1 <= opts.port <= 65535, "Bad adb server port")
            self.argv+=["-P",str(opts.port)]
        self.argv+=["-s",serial]
        self.out=opts.out
        self.request=self.out/"request.json"

    def call(self,*args,timeout=12):
        p=subprocess.run(self.argv+list(args),capture_output=True,timeout=timeout)
        if p.returncode:
            raise RuntimeError("Selected device or requested game log is unavailable. Verify the USB connection and adb port.")
        return p.stdout.decode("utf-8-sig").replace("\r","").strip()

    def start(self):
        check(not self.request.exists(),"Use a new output folder. To resume, run status, watch or collect.")
        check(self.call("get-state")=="device","USB device is not ready")
        names=self.call("shell","cmd","package","resolve-activity","--brief",PACKAGE).splitlines()
        check(names and re.fullmatch(re.escape(PACKAGE)+r"/[A-Za-z0-9_.$]+",names[-1]),"Moments APK launcher not found")
        run=str(time.time_ns()//1_000_000)
        self.out.mkdir(parents=True,exist_ok=True)
        with self.request.open("x",encoding="utf-8") as f:
            f.write(encode({"run":run,"package":PACKAGE,"policy":ORDER,"intervalSeconds":15,"durationSeconds":4*self.opts.window}))
        reply=self.call("shell","am","start","-S","-W","-n",names[-1],"--es","stage","after",
                        "--ez","soak","true","--es","soakId",run,"--ei","soakWindow",str(self.opts.window),"--ei","wait","6","--ei","at","60",
                        "--es","orient","wide",timeout=50)
        check("Error" not in reply and "Exception" not in reply, "The Moments launcher returned an error")
        self.restore()
        print("Launched",run,"on the selected USB device.",flush=True)
        until=time.monotonic()+50
        last=None
        while time.monotonic()<until:
            try:
                line=self.status()
                data=read_status(line)
                if data["state"]!=last: print(line,flush=True)
                last=data["state"]
                if last=="running": return
                if last in {"aborted","completed"}: return self.collect()
            except (RuntimeError,subprocess.TimeoutExpired,ValueError): pass
            time.sleep(1.5)
        raise RuntimeError("No running status yet. Check with status using the same output folder without starting a new run.")

    def restore(self):
        item=json.loads(self.request.read_text(encoding="utf-8"))
        self.run=item["run"]
        check(item.get("package")==PACKAGE and re.fullmatch(r"\d{13}",self.run),"Invalid run file")
        self.stem=f"/sdcard/Android/data/{PACKAGE}/files/soak-{self.run}"

    def status(self):
        line=self.call("shell","cat",self.stem+".status")
        check(read_status(line).get("run")==self.run,"Wrong QA session")
        (self.out/"run.status").write_text(line+"\n",encoding="utf-8")
        return line

    def collect(self):
        line=self.status()
        print(line,flush=True)
        if read_status(line)["state"]=="warmup":
            print("Warmup has no sampling windows yet.")
            return
        raw=self.call("shell","cat",self.stem+".csv")
        check(raw.splitlines()[0]==HEADER,"Unexpected device CSV header")
        (self.out/"raw.csv").write_text(raw+"\n",encoding="utf-8")
        analyse(self.out)

    def watch(self):
        until=time.monotonic()+1920
        while True:
            try:
                line=self.status()
                print(line,flush=True)
                if read_status(line)["state"] in {"completed","aborted"}:
                    return self.collect()
            except (RuntimeError,subprocess.TimeoutExpired) as err:
                print("ADB unavailable. The app keeps sampling independently.",flush=True)
            if time.monotonic()>=until:
                raise RuntimeError("No final status. Retry collect after reconnecting the same USB device.")
            time.sleep(45)

def temperature(r):
    return r["batteryDeciC"]/10 if r["batteryDeciC"]!=-1 else None

def charge(r):
    return round(100*r["level"]/r["scale"],2) if r["level"]>=0 and r["scale"]>0 else None

def digest(rows,initial):
    duration=sum(r["dt"] for r in rows)
    frames=sum(r["frames"] for r in rows)
    draws=sum(r["renders"] for r in rows)
    values=[temperature(r) for r in rows if temperature(r) is not None]
    a,b=temperature(initial),temperature(rows[-1])
    return dict(seconds=round(duration,3),frames=frames,renders=draws,
        appFps=round(frames/duration,3),worldFps=round(draws/duration,3),
        targets=sorted(set(r["target"] for r in rows)),maxFrameMs=max(r["maxFrameMs"] for r in rows),
        slow100ms=sum(r["slow100ms"] for r in rows),startBatteryC=a,endBatteryC=b,
        deltaBatteryC=round(b-a,2) if a is not None and b is not None else None,
        peakBatteryC=max(values) if values else None,startLevelPct=charge(initial),endLevelPct=charge(rows[-1]),
        powerInputs=sorted(set(r["plugged"] for r in rows)),chargeStates=sorted(set(r["status"] for r in rows)),
        thermalStates=sorted(set(r["thermal"] for r in rows)))

def analyse(out):
    state=read_status((out/"run.status").read_text(encoding="utf-8-sig").strip())
    raw=(out/"raw.csv").read_text(encoding="utf-8-sig")
    check(raw.splitlines()[0]==HEADER,"Unexpected QA CSV header")
    rows=[]
    for src in csv.DictReader(io.StringIO(raw)):
        row={}
        for key,v in src.items():
            if key=="policy":row[key]=v
            else:
                row[key]=float(v) if "." in v else int(v)
                check(math.isfinite(row[key]),"Invalid numeric value")
        rows.append(row)
    if len(rows)<2:
        print("No complete interval in this run. Check run.status.",flush=True)
        if state["state"]=="aborted":sys.exit(2)
        return
    window=int(state.get("window","450"))
    check(window in {300,450},"Unknown ABBA phase duration")
    count=window//15
    total=count*4
    if (out/"request.json").is_file():
        request=json.loads((out/"request.json").read_text(encoding="utf-8"))
        check(request["durationSeconds"]==4*window and request["run"]==state["run"],"Requested run or duration does not match device")
    limits=rows[1:]
    faults=[]
    def verify(ok,why):
        if not ok: faults.append(why)
    verify(state["state"]=="completed" and state["reason"]=="complete","Run did not complete")
    verify(int(state["samples"])==len(limits)==total,f"Need {total} measured windows plus the initial row")
    verify(all(abs(r["elapsed"]-15*i)<2 for i,r in enumerate(rows)),"Skipped sampling boundary")
    verify(all(abs(r["dt"]-(r["elapsed"]-prev["elapsed"]))<.002 for prev,r in zip(rows,limits)),"Time accounting mismatch")
    verify(abs(rows[-1]["elapsed"]-4*window)<2,f"Not {window*4//60} elapsed minutes")
    verify(len(set((r["width"],r["height"]) for r in rows))==1,"Resolution changed")
    verify(all(r["playing"]==1 and r["renders"]>0 and r["frames"]>0 for r in limits),"Stopped playback or rendering")
    verify(all(r["batteryDeciC"]!=-1 and r["plugged"]!=-1 and r["thermal"]!=-1 for r in rows),"Missing device readings")
    verify(all(0<r["dt"]<18 for r in limits),"Invalid sampling period")
    check(all(r["dt"]>0 for r in limits),"Nonpositive interval length")
    verify(all(r["phase"]==1+i//count and i<total and r["policy"]==ORDER[i//count] for i,r in enumerate(limits)),
           "Unexpected policy order")
    verify(all(r["trackMs"]!=p["trackMs"] for r,p in zip(limits,rows)),"Audio position did not advance")
    verify(all(abs(r["appFps"]-r["frames"]/r["dt"])<.02 and abs(r["worldFps"]-r["renders"]/r["dt"])<.02 for r in limits),"FPS arithmetic mismatch")
    phases=[]
    for k,policy in enumerate(ORDER):
        part=limits[k*count:(k+1)*count]
        if not part:break
        current=digest(part,rows[k*count])
        current.update(phase=k+1,policy=policy)
        if len(part)==count:
            if policy=="full":
                verify(current["targets"]==[30],f"Phase {k+1} did not hold a 30-fps target")
            else:
                verify(current["targets"]==[15,20,30],f"Phase {k+1} did not visit all adaptive targets")
        phases.append(current)
    metrics={}
    for policy in ("full","adaptive"):
        group=[(i,s) for i,s in enumerate(limits) if s["policy"]==policy]
        if not group:continue
        for segment,lo,hi in [("all",0,count),("0to60",0,4),("60to180",4,12),(f"180to{window}",12,count)]:
            chosen=[item for i,item in group if lo<=i%count<hi]
            if not chosen: continue
            sec=sum(s["dt"] for s in chosen)
            metrics[policy+"_"+segment]=dict(seconds=round(sec,4),
                appFps=round(sum(s["frames"] for s in chosen)/sec,3),
                worldFps=round(sum(s["renders"] for s in chosen)/sec,3))
    modeDiff={}
    if len(limits)==total:
        diffs=[abs(limits[i]["trackMs"]-limits[j]["trackMs"]) for start,end in ((0,count),(3*count,2*count))
            for i,j in zip(range(start,start+count),range(end,end+count))]
        modeDiff["medianMatchedTrackDeltaMs"]=round(statistics.median(diffs),2)
        for segment in ("all",f"180to{window}"):
            f=metrics.get("full_"+segment,{})
            b=metrics.get("adaptive_"+segment,{})
            if f.get("worldFps",0)>0 and b:
                modeDiff["worldRenderReductionPct_"+segment]=round(100*(1-b["worldFps"]/f["worldFps"]),2)
    result={"state":state,"passed":not faults,"problems":faults,
        "resolution":[rows[0]["width"],rows[0]["height"]],"fullRun":digest(limits,rows[0]),
        "phases":phases,"rates":metrics,"comparison":modeDiff,
        "notes":"ABBA describes this device on its observed power source. Temperature carry-over and external power preclude causal energy or battery life claims. FPS measures the app loop and scene renders, not panel scanout."}
    (out/"summary.json").write_text(encode(result),encoding="utf-8")
    with (out/"phases.csv").open("w",encoding="utf-8",newline="") as f:
        w=csv.DictWriter(f,fieldnames=list(phases[0]))
        w.writeheader()
        w.writerows(phases)
    print(encode({"passed":not faults,"problems":faults,"fullRun":result["fullRun"],"comparison":modeDiff}))
    if faults:sys.exit(2)

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("action",choices=["start","status","collect","watch","analyse"])
    parser.add_argument("--out",type=Path,required=True)
    parser.add_argument("--window",type=int,choices=(300,450),default=450,help="Seconds per phase on start")
    parser.add_argument("--serial",help="Specified USB serial only")
    parser.add_argument("--adb",default="adb")
    parser.add_argument("--port",type=int,help="ADB server port, not a device address")
    opts=parser.parse_args()
    if opts.action=="analyse":return analyse(opts.out)
    client=Client(opts)
    if opts.action=="start":return client.start()
    client.restore()
    if opts.action=="status":print(client.status())
    elif opts.action=="collect":client.collect()
    elif opts.action=="watch":client.watch()

if __name__=="__main__":
    try:main()
    except (RuntimeError,ValueError,OSError,subprocess.TimeoutExpired) as error:
        print(error,file=sys.stderr)
        sys.exit(1)
