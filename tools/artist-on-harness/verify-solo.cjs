'use strict'
// Run with Node.js. Uses ffprobe and ffmpeg to read media; only verification.json is written.
const fs = require('node:fs')
const path = require('node:path')
const cp = require('node:child_process')
const crypto = require('node:crypto')
const W = 1460, H = 720, count = W * H, scale = W / 1672
const first = 50, last = 119, threshold = 12, pngTolerance = 1
const singer = [408,95,675,590] // inclusive screen bounds
if (!process.argv[2]) throw Error('Usage: node verify-solo.cjs <directory containing 00, 01 and 02>')
const root = path.resolve(process.argv[2])
const round = x => Math.round(x*1000)/1000
const sha = data => crypto.createHash('sha256').update(data).digest('hex')
const ffmpeg = args => cp.execFileSync('ffmpeg',['-v','error','-nostdin','-xerror',...args],{maxBuffer:count*4,windowsHide:true})
const paper = (x,y) => [Math.round(x*scale), Math.round(360+(y-470.5)*scale)]
function latest(id) {
  const dir = path.join(root,id)
  if (!fs.existsSync(dir)) return null
  const stamp = fs.readdirSync(dir,{withFileTypes:true}).filter(d => d.isDirectory() && /^\d{8}-\d{6}-\d{3}$/.test(d.name))
    .map(d => d.name).sort().reverse().find(name => fs.existsSync(path.join(dir,name,'summary.txt')))
  return stamp ? path.join(dir,stamp) : null
}
function readPng(dir,file) {
  const name = path.join(dir,file+'.png')
  const png = fs.readFileSync(name)
  if (png.readUInt32BE(16) !== W || png.readUInt32BE(20) !== H) throw Error(name+' size mismatch')
  const rgb = ffmpeg(['-i',name,'-frames:v','1','-pix_fmt','rgb24','-f','rawvideo','pipe:1'])
  if (rgb.length !== count*3) throw Error(name+' invalid RGB')
  return {sha256:sha(png),rgb}
}
const probes = {
  micShaft: [[607,321],[614,321],[614,571],[607,571]],
  micHeadCenter: [[581,255],[594,255],[594,267],[581,267]],
  micBase: [[583,580],[640,580],[640,594],[583,594]],
  pianoFront: [[398,375],[434,365],[439,361],[502,394],[494,413],[550,444],[546,532],[449,541],[399,507]],
  pianoKeys: [[332,418],[385,404],[478,485],[446,506]]
}
function inside(poly,x,y) {
  let hit=false
  for (let i=0,j=poly.length-1;i<poly.length;j=i++) {
    const [xi,yi]=poly[i], [xj,yj]=poly[j]
    if ((yi>y)!==(yj>y) && x<(xj-xi)*(y-yi)/(yj-yi)+xi) hit=!hit
  }
  return hit
}
const masks = Object.entries(probes).map(([name,poly])=>{
  const indices=[]
  const xs=poly.map(p=>p[0]), ys=poly.map(p=>p[1])
  const x1=Math.max(...xs),y1=Math.max(...ys)
  for(let y=Math.min(...ys);y<y1;y++)
    for(let x=Math.min(...xs);x<x1;x++) if(inside(poly,x+.5,y+.5)) indices.push(y*W+x)
  return [name,indices]
})
function comparison(a,b,blank) {
  const delta=Buffer.alloc(count)
  let any=0, pixels=0, max=0, total=0, x0=W, x1=-1, y0=H, y1=-1, outside=0, outsideAny=0, outsideMax=0
  let restored=0, residual=0
  for (let n=0;n<count;n++) {
    const i=n*3
    const d=delta[n]=Math.max(Math.abs(a[i]-b[i]),Math.abs(a[i+1]-b[i+1]),Math.abs(a[i+2]-b[i+2]))
    if (!d) continue
    any++; max=Math.max(max,d); total+=d
    const x=n%W, y=Math.floor(n/W)
    if (x<singer[0] || y<singer[1] || x>singer[2] || y>singer[3]) {
      outsideAny++; outsideMax=Math.max(outsideMax,d)
      if (d>pngTolerance) {
        outside++
        if (blank) {
          const e=Math.max(Math.abs(a[i]-blank[i]),Math.abs(a[i+1]-blank[i+1]),Math.abs(a[i+2]-blank[i+2]))
          if (e<=pngTolerance) restored++
          else residual++
        }
      }
    }
    if (d<=pngTolerance) continue
    pixels++; x0=Math.min(x0,x); x1=Math.max(x1,x); y0=Math.min(y0,y); y1=Math.max(y1,y)
  }
  const regions={}
  for (const [name,indices] of masks) {
    let changed=0, peak=0, sum=0, nonzero=0
    for (const n of indices) {
      const d=delta[n]
      peak=Math.max(peak,d); sum+=d
      if(d>0) nonzero++
      if(d>pngTolerance) changed++
    }
    regions[name]={samples:indices.length,nonzero,changed,peak,mean:round(sum/indices.length)}
  }
  return {nonzero:any,changed:pixels,changedPercent:round(pixels/count*100),bounds:pixels?[x0,y0,x1,y1]:null,
          peak:max,mean:round(total/count),outside:{nonzero:outsideAny,changed:outside,peak:outsideMax,
            ...(blank ? {crossStageIdentical:outside===0,restoredToEmpty:restored,residual} : {})},regions}
}
// Centers are in screen pixels; the first three are transformed from paper coordinates.
const roi = {
  mouth:[...paper(647,335),25,16],
  eyes:[...paper(636,308),49,25],
  hands:[...paper(611,414),52,42],
  visibleShoe:[575,531,48,28],
  originalMouth:[580,239,23,16],
  originalEyes:[570,217,46,24],
  originalHands:[595,294,38,33],
  originalShoe:[603,533,51,23],
  controlWall:[399,277,42,41],
  controlMic:[588,261,12,12],
  controlShaft:[610,420,7,170],
  controlPiano:[510,464,48,38]
}
function readRoi(y,[cx,cy,width,height]) {
  const pixels=Buffer.alloc(width*height)
  let start=(cy-Math.floor(height/2))*W+cx-Math.floor(width/2)
  for(let row=0;row<height;row++,start+=W) y.copy(pixels,row*width,start,start+width)
  return pixels
}
function difference(a,b) {
  let changed=0,peak=0,sum=0
  for(let i=0;i<a.length;i++) {
    const d=Math.abs(a[i]-b[i])
    if (d>=threshold) changed++
    peak=Math.max(peak,d);sum+=d
  }
  return {changed,peak,mean:round(sum/a.length)}
}
function motion(frames) {
  const minPixels=Math.max(6,Math.ceil(frames[0].length*.01))
  const deltas=frames.slice(1).map((cur,i)=>difference(frames[i],cur))
  const hits=deltas.map((d,i)=>d.changed>=minPixels?i+first+1:0).filter(Boolean)
  return {minPixels,transitions:hits.length,changedFrames:hits,
          maxChanged:Math.max(...deltas.map(d=>d.changed)),peak:Math.max(...deltas.map(d=>d.peak)),
          endpoint:difference(frames[0],frames.at(-1))}
}
async function movie(file) {
  const streams=JSON.parse(cp.execFileSync('ffprobe',['-v','error','-show_entries',
    'stream=codec_type,codec_name,width,height,avg_frame_rate,pix_fmt,nb_frames,duration','-of','json',file],
    {windowsHide:true,encoding:'utf8'})).streams
  const video=streams.find(s=>s.codec_type==='video'), audio=streams.find(s=>s.codec_type==='audio')
  if(!video || video.width!==W || video.height!==H || video.avg_frame_rate!=='20/1' ||
     Number(video.duration)!==6 || video.pix_fmt!=='yuv420p' || !audio || Math.abs(Number(audio.duration)-6)>.05)
    throw Error(file+' invalid streams')
  const audioPCM=ffmpeg(['-i',file,'-map','0:a:0','-f','hash','-hash','sha256','pipe:1']).toString().trim()
  const args=['-v','error','-nostdin','-xerror','-i',file,'-map','0:v:0','-vf','extractplanes=y','-pix_fmt','gray','-fps_mode','passthrough','-f','rawvideo','pipe:1']
  const proc=cp.spawn('ffmpeg',args,{windowsHide:true,stdio:['ignore','pipe','inherit']})
  const done=new Promise((resolve,reject)=>{proc.on('error',reject);proc.on('close',resolve)})
  const samples=Object.fromEntries(Object.keys(roi).map(key=>[key,[]]))
  const y=Buffer.alloc(count)
  let written=0, decoded=0
  for await (const chunk of proc.stdout) {
    let off=0
    while(off<chunk.length) {
      const take=Math.min(count-written,chunk.length-off)
      chunk.copy(y,written,off,off+take)
      written+=take; off+=take
      if(written===count) {
        if(decoded>=first && decoded<=last)
          for(const [key,rect] of Object.entries(roi)) samples[key].push(readRoi(y,rect))
        decoded++;written=0
      }
    }
  }
  if((await done)!==0 || decoded!==120 || written!==0) throw Error('Incomplete video '+file)
  const measures=Object.fromEntries(Object.keys(roi).map(key=>[key,motion(samples[key])]))
  return {video,audio,audioPCM,decoded,measures}
}
async function verify() {
  const report={
    status:'PASS',skipped:[],failures:[],warnings:[],observations:[],
    method:{
      frame:[W,H], scale, paperCenter:[836,470.5], screenCenter:[730,360],
      png:'8-bit RGB max-channel absolute change; changed counts exclude changes <=1. Bounds and singer box are inclusive.',
      outside:'Old compositor spill and cross-stage differences restored to empty are reported as observations. New pixels outside the singer box or in protected probes require review.',
      singer,probes,roiCenterAndSize:roi,
      video:'Decoded Y plane. Frames 50–119 inclusive. A transition needs at least 12 luma codes in max(6,ceil(1% of ROI)) pixels between adjacent frames. Endpoint compares 50 with 119. Counts describe pixel changes, not semantic gestures.',
      first,last,adjacentPairs:last-first
    },phases:{}
  }
  let baseline=null, previous=null
  for(const id of ['00','01','02']) {
    const dir=latest(id)
    if(!dir){report.skipped.push(id);continue}
    const phase=report.phases[id]={run:path.basename(dir)}
    const failures=report.failures.length, warnings=report.warnings.length
    try {
      const empty=readPng(dir,'empty'),still=readPng(dir,'still'),hold=readPng(dir,'hold')
      const movieData=await movie(path.join(dir,'SOLO.mp4'))
      if(id==='00') baseline={empty,still,hold,audio:movieData.audioPCM}
      if(!baseline) throw Error('Baseline 00 unavailable')
      phase.emptySha256=empty.sha256
      phase.emptyPngIdentical=baseline.empty.sha256===empty.sha256
      phase.audioMatches00=movieData.audioPCM===baseline.audio
      phase.emptyVs00=comparison(empty.rgb,baseline.empty.rgb)
      phase.stillVsEmpty=comparison(still.rgb,empty.rgb)
      phase.holdVsEmpty=comparison(hold.rgb,empty.rgb)
      phase.stillVsHold=comparison(still.rgb,hold.rgb)
      phase.stillVs00=comparison(still.rgb,baseline.still.rgb,baseline.empty.rgb)
      phase.holdVs00=comparison(hold.rgb,baseline.hold.rgb,baseline.empty.rgb)
      if(id==='01') previous={still,hold}
      if(id==='02' && previous) {
        phase.stillVs01=comparison(still.rgb,previous.still.rgb,baseline.empty.rgb)
        phase.holdVs01=comparison(hold.rgb,previous.hold.rgb,baseline.empty.rgb)
      }
      phase.movie=movieData
      if(!phase.audioMatches00) report.failures.push(`${id} PCM mismatch`)
      if(phase.emptyVs00.nonzero) report.failures.push(`${id} empty background differs`)
      if(!phase.stillVsEmpty.changed) report.failures.push(`${id} no singer in still`)
      if(!phase.stillVsHold.changed) report.warnings.push(`${id} still and hold did not change`)
      for(const key of ['stillVsEmpty','holdVsEmpty','stillVs00','holdVs00','stillVsHold']) {
        const test=phase[key]
        if(test.outside.changed) {
          const note=`${id} ${key} outside ${test.outside.changed} px`
          if(id==='00') report.observations.push(note+' in baseline')
          else if(test.outside.residual===0) report.observations.push(note+' restored to empty')
          else report.warnings.push(note)
        }
        if(id!=='00' && ['stillVsEmpty','holdVsEmpty'].includes(key))
          for(const [probe,n] of Object.entries(test.regions)) if(n.changed)
            report.warnings.push(`${id} ${key} ${probe} ${n.changed}/${n.samples} px peak ${n.peak}`)
      }
      for(const [key,m] of Object.entries(movieData.measures)) {
        if(id!=='00' && key.startsWith('control') && m.transitions)
          report.warnings.push(`${id} ${key} has ${m.transitions} video transitions`)
        if(id!=='00' && ['mouth','eyes'].includes(key) && !m.transitions)
          report.warnings.push(`${id} ${key} has no transitions`)
        if(id==='02' && key==='hands' && !m.transitions) report.warnings.push('02 hands have no transitions')
      }
      console.log(id,phase.run,'empty identical',phase.emptyPngIdentical,'audio match',phase.audioMatches00)
      console.log('still vs empty',phase.stillVsEmpty.changed,phase.stillVsEmpty.bounds,'vs 00',phase.stillVs00.changed,phase.stillVs00.bounds)
      console.log('probes',Object.fromEntries(Object.entries(phase.stillVsEmpty.regions).map(([k,v])=>[k,v.changed])))
      console.log('transitions',Object.fromEntries(Object.entries(movieData.measures).map(([k,v])=>[k,v.transitions])))
    } catch(err) {
      report.failures.push(`${id} ${err.message}`)
    }
    phase.status=report.failures.length>failures?'FAIL':report.warnings.length>warnings?'REVIEW':id==='00'?'REFERENCE':'PASS'
  }
  if (report.skipped.length) report.failures.push('Missing capture: '+report.skipped.join(', '))
  if(!baseline) report.failures.push('No 00 capture')
  report.status=report.failures.length?'FAIL':report.warnings.length?'REVIEW':'PASS'
  fs.writeFileSync(path.join(root,'verification.json'),JSON.stringify(report,null,2)+'\n')
  console.log(report.status, {skipped: report.skipped, warnings:report.warnings, failures:report.failures, observations:report.observations})
  if(report.failures.length) process.exitCode=1
}
verify().catch(err=>{console.error(err);process.exitCode=1})
