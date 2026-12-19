"""Run a paired QA APK take. Screen capture begins only with the test package in front."""
import argparse, pathlib as pl, re, subprocess as sp, time, json
p=argparse.ArgumentParser()
p.add_argument('adb')
p.add_argument('dest',type=pl.Path)
p.add_argument('variant',choices=['before','after'])
p.add_argument('--orient',default='wide',choices=['wide','tall'])
p.add_argument('--at',type=int,default=60,choices=range(0,105))
opts=p.parse_args()
app='com.musictycoon.game.artistonmoments'
dest=opts.dest
dest.mkdir(parents=True,exist_ok=False)
def call(*args,check=True,timeout=32):
    return sp.run([opts.adb,'-d',*args],check=check,timeout=timeout,stdout=sp.PIPE,stderr=sp.STDOUT).stdout.decode('utf-8','replace').strip()
def sh(*args,**kw):return call('shell',*args,**kw)
def state():
    policy=sh('dumpsys','window','policy')
    if re.search(r'\bshowing=true',policy) or 'mWakefulness=Awake' not in sh('dumpsys','power'):
        raise RuntimeError('Device is locked or sleeping')
def foreground():
    return any(app+'/' in line for line in sh('dumpsys','window','windows').splitlines() if 'mCurrentFocus=' in line) or any(app+'/' in line for line in sh('dumpsys','activity','activities').splitlines() if 'ResumedActivity' in line)
def logs():
    raw=call('logcat','-d','--pid='+pid,'-s','Unity:I','AndroidRuntime:E')
    (dest/'session.log').write_text(raw,encoding='utf-8')
    return raw
state()
component=sh('cmd','package','resolve-activity','--brief','--user','current',app).splitlines()[-1]
assert component.startswith(app+'/') and re.fullmatch('[A-Za-z0-9./_$]+',component),component
print('Launching',component,opts.variant,opts.orient,flush=True)
launch=sh('am','start','-S','-W','--user','current','-n',component,'--es','stage',opts.variant,'--ei','at',str(opts.at),'--ei','wait','6','--es','orient',opts.orient,'--ez','mix','true','--ez','budget','true')
print(launch[-345:],flush=True)
pid=sh('pidof','-s',app)
assert pid.isdigit()
try:
    start=time.monotonic()
    while True:
        data=logs()
        if 'ON_STAGE READY variant='+opts.variant in data:break
        if time.monotonic()-start>22 or 'FATAL EXCEPTION:' in data:raise RuntimeError(data[-1200:])
        time.sleep(.25)
    if not foreground():raise RuntimeError('QA activity not in foreground')
    print('READY. Recording.',flush=True)
    filename='/data/local/tmp/artist-stage-'+opts.variant+'-'+str(time.time_ns())+'.mp4'
    recording=sp.Popen([opts.adb,'-d','shell','screenrecord','--time-limit','16','--bit-rate','12000000',filename],stdout=sp.PIPE,stderr=sp.STDOUT)
    while recording.poll() is None:
        time.sleep(.85)
        if not foreground():
            recording.terminate()
            raise RuntimeError('Test app no longer foreground. Excluding this take.')
    if recording.returncode!=0:raise RuntimeError(recording.stdout.read().decode(errors="replace"))
    data=logs()
    print('\n'.join(line.split('ON_STAGE ')[-1] for line in data.splitlines() if 'ON_STAGE ' in line)[-1140:],flush=True)
    call('pull',filename,str(dest/'raw.mp4'))
    if (dest/'raw.mp4').stat().st_size==int(sh('stat','-c','%s',filename)):
        sh('rm',filename)
    wav=re.search(r'ON_STAGE MIX .*?name=(stage-'+opts.variant+r'-\d+\.wav)',data)
    if not wav: raise RuntimeError('No mixer file. Check session.log')
    remote='/sdcard/Android/data/'+app+'/files/'+wav[1]
    call('pull',remote,str(dest/'game.wav'))
    if (dest/'game.wav').stat().st_size==int(sh('stat','-c','%s',remote)):
        sh('rm',remote)
    print('Captured video and game output',flush=True)
finally:
    if sh('pidof','-s',app,check=False)==pid:
        sh('am','force-stop','--user','current',app,check=False)
