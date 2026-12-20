// Bake approved C2 rig poses for the fixed, front-facing Studio camera.
// node bake-c2-walk.cjs PATH_TO_artist-on-hq-web/Tools OUTPUT_DIR
// Use the web art workspace's three, esbuild and playwright-core dependencies.
const fs=require('node:fs'), path=require('node:path')
const source=path.resolve(process.argv[2]), out=path.resolve(process.argv[3])
const roots=[source,path.resolve(source,'../../artist-on-studio-3d')]
const load=name=>require(require.resolve(name,{paths:roots}))
const {chromium}=load('playwright-core')
async function run(){
 const bundle=await load('esbuild').build({
  stdin:{resolveDir:source,contents:[
   "import {gaitPose} from './gait.js'",
   "import {drawPlum,layout,armKeys,relaxed,F} from './plum-cartoon.js'",
   "import {drawLeg} from './plum-legs.js'",
   "window.rig={gaitPose,drawPlum,layout,armKeys,relaxed,F,drawLeg}"
  ].join('\n')},
  plugins:[{name:'walk-keys',setup(build){build.onLoad({filter:/plum-cartoon\.js$/},({path})=>({
   contents:fs.readFileSync(path,'utf8')+'\nexport {armKeys,relaxed}'
  }))}}],
  nodePaths:roots.map(p=>path.resolve(p,'node_modules')),write:false,bundle:true
 })
 const browser=await chromium.launch({channel:'chrome',headless:true,args:['--disable-accelerated-2d-canvas']})
 try{
  const page=await browser.newPage({offline:true})
  await page.addScriptTag({content:bundle.outputFiles[0].text})
  const data=await page.evaluate(draw)
  fs.mkdirSync(out,{recursive:true})
  fs.writeFileSync(path.join(out,'WalkCrown.bytes'),Buffer.from(data.anchors))
  delete data.anchors
  for(const [name,png] of Object.entries(data))
   if(name!=='Sample'||process.env.C2_SAMPLE)fs.writeFileSync(path.join(out,name+'.png'),Buffer.from(png,'base64'))
 }finally{await browser.close()}
}

function draw(){
 const {gaitPose,drawPlum,layout,armKeys,relaxed,F,drawLeg}=window.rig
 const {cos,sin,PI,atan2}=Math
 const names=['Haram','Sage','Plum','Navy']
 const c=document.createElement('canvas').getContext('2d',{willReadFrequently:true})
 const width=208,height=320,scale=.192,ground=303
 c.canvas.width=width;c.canvas.height=height
 const make=(x,y)=>{
  const g=document.createElement('canvas').getContext('2d')
  g.canvas.width=x*width;g.canvas.height=y*height;return g
 }
 const sample=make(6,4),result={anchors:[]}
 const png=g=>g.canvas.toDataURL('image/png').split(',')[1]
 const inks=['#251724','#351b14','','#201621']
 const fabric=['#c0552d','#96814d','','#433650']
 const crease=['#7f311f','#504023','','#221925']
 const lining=['#553643','#fae4cf','','#c3b5c7']
 const light=['#ed8552','#cab17a','','#967691']
 const hairs=['#513340','#a15038','','#f3b78c']
 const sheen=['#8c5469','#ed9660','','#ffe2ac']
 const shade=['#301c27','#622d22','','#985d52']
 const skin='#ffcaac',cheek='#ed916d'
 let id,ink,coat,shadow,trim,hair,hi,lo
 function paint(d,col,stroke=ink,w=9){
  const p=new Path2D(d)
  if(col){c.fillStyle=col;c.fill(p)}
  if(stroke){c.strokeStyle=stroke;c.lineWidth=w;c.stroke(p)}
 }
 function oval(x,y,a,b,color,edge=null,w=8){
  c.beginPath();c.ellipse(x,y,a,b,0,0,PI*2)
  c.fillStyle=color;c.fill()
  if(edge){c.lineWidth=w;c.strokeStyle=edge;c.stroke()}
 }
 function at(x,y,r,k,t,fn){c.save();c.translate(x,y);c.rotate(r);c.scale(k,t);fn();c.restore()}
 function eye(x,y,w){
  if(w<.13)return
  at(x,y,-.04,w*1.14,id===1?1.26:.95,()=>{
   paint('M-55 -5 Q-17 -36 43 -11 C30 33 -32 33 -55 -5','#fff8ec',null)
   oval(6,0,20,20,'#743919','#23121a',5);oval(11,-3,11,14,'#251319')
   oval(10,-9,6,6,'#fff9f2');oval(3,10,4,3,'#bc642b')
   paint('M-57 -17 Q-49 -12 -29 -19 Q15 -34 46 -10 Q24 -13 8 -14 Q-30 -17 -42 2 L-63 -13 Z','#180d12',null)
   paint('M-46 -47 Q-5 -89 36 -55 Q-1 -68 -46 -47Z',ink,null)
  })
 }
 function face(turn,sway){
  // The ear follows the jaw round the cheek. Keep the curl clear of the eye.
  const d=sin(turn),fx=120*d
  if(id===1)at(-134-75*d,-350,.13*sway-.14,1.21,1.28,()=>{
   paint('M-59 -79 C-138 -109 -206 -15 -195 53 Q-207 73 -229 63 Q-216 97 -166 78 C-220 170 -153 199 -145 203 Q-119 194 -83 182Z',hair);paint('M-130 -40 Q-186 -4 -184 48 Q-169 5 -133 8 Q-153 12 -130 -40',hi,null)
   paint('M49 -62 C38 -171 -61 -131 -68 -67 C-115 -96 -161 -33 -139 4 C-224 11 -177 98 -223 108 C-167 122 -229 203 -169 232 C-218 241 -189 304 -158 308 Q-183 361 -211 324 C-218 408 -100 372 -104 294 C-70 307 -35 223 -76 199 C-14 217 36 137 1 100Z',hair)
   paint('M-32 -90 Q-109 -45 -128 39 Q-163 8 -181 93 Q-150 66 -111 88 Q-118 3 -52 -16Q-97 -6 -32 -90 M-180 176 Q-96 239 -151 297 Q-144 254 -193 234 Q-151 241 -180 176',hi,null)
   paint('M-121 56 Q-140 146 -189 138 Q-112 215 -96 146 Q-72 251 -150 363 Q-51 321 -80 220 Q-11 188 -22 110Z',lo,null)
  })
  paint('M-187 -143 C-259 -200 -196 -329 -125 -348 C-82 -446 142 -434 179 -321 C233 -289 226 -138 163 -151 C200 -64 116 -19 71 -50 Q-9 37 -120 -26 Q-186 -5 -180 -68 Q-234 -77 -187 -143Z',lo)
  at(18*d,0,0,1-.11*d,1,()=>{
   if(d<.5)paint('M-152 -229 C-105 -374 88 -370 162 -243 C213 -91 135 -4 56 -4 Q-58 -3 -139 -102 Q-166 -108 -152 -229Z',skin)
   else paint('M-153 -229 C-105 -374 88 -370 162 -243 Q180 -190 167 -140 L194 -110 Q194 -99 172 -89 Q147 -15 115 -6 C62 7 -99 -37 -139 -102 Q-166 -108 -153 -229Z',skin)
   paint('M-142 -224 Q-101 -311 -15 -276 Q35 -300 123 -216 Q101 -258 106 -267 Q-64 -394 -142 -224Z',cheek,null)
  })
  eye(-66+fx*1.51,-135,1.13-.46*d)
  eye(64+fx*.86,-137,Math.max(0,1.33-d*1.33))
  if(d<.86)paint('M'+(fx+7)+' -93l11 11 -11 7Z',cheek,null)
  at(8+142*d,-62,0,1-d*.45,1,()=>paint('M-29 -4 Q-2 11 30 -2',null,'#8f3f31',6))
  at(-147+133*d,-104,0,.92,.9,()=>{
   oval(0,0,42,39,skin,ink);paint("M-56 -66 Q-98 -111 -48 -208 Q-37 -146 -4 -140 Q-35 -97 1 -60 Q-36 -66 -51 -104 L-58 -41Z",hair,null)
   paint('M-25 4 Q-27 -28 -2 -21 Q16 -17 16 12 Q-12 -12 -25 4',cheek,null)
   if(id===1)paint('M20 -47 Q68 4 32 47 Q4 74 48 113 Q-16 97 8 44 Q39 11 -2 -33Z',hair,ink,6)
  })
  // Front and side silhouettes have independent bangs, parting and flyaways.
  at(12*d,-8,0,1,1,()=>{
   if(id===1){
    paint('M-148 -154 Q-204 -149 -234 -95 Q-254 -149 -221 -190 C-320 -192 -259 -308 -191 -321 C-188 -402 -49 -446 6 -368 C66 -454 168 -392 184 -330 C274 -308 255 -180 214 -173 Q192 -206 154 -214 Q91 -215 75 -269 Q50 -296 3 -276 Q-65 -316 -110 -210 Q-154 -201 -148 -154Z',hair)
    paint('M-207 -294 Q-134 -410 -12 -353 Q-85 -378 -136 -302 L-134 -322 Q-197 -245 -240 -255Z M32 -351 Q126 -410 170 -300 Q131 -370 32 -351',hi,null)
    paint('M-204 -226 Q-107 -244 -94 -317 Q-71 -284 -12 -311 Q-65 -296 -112 -207 Q-176 -195 -172 -155Z M20 -285 Q73 -346 119 -284 Q144 -251 192 -274 Q159 -222 103 -264 Q89 -300 20 -285',lo,null)
   }else{
    paint('M-192 -105 Q-212 -149 -200 -172 Q-245 -149 -255 -201 Q-229 -190 -214 -235 C-244 -235 -263 -281 -222 -312 Q-225 -267 -172 -329 Q-257 -303 -224 -389 Q-220 -350 -140 -390 Q-107 -410 -82 -407 Q-111 -435 -72 -454 C-106 -384 67 -491 92 -397 Q156 -438 179 -351 Q232 -341 223 -265 Q246 -249 255 -272 Q269 -213 198 -211 Q204 -189 223 -181 Q176 -156 137 -202 C115 -262 87 -295 54 -271 Q10 -311 -25 -218 Q-62 -146 -122 -163 Q-127 -122 -91 -94 Q-170 -92 -163 -145Z',hair)
    paint('M-195 -355 Q-119 -372 -66 -400 Q-19 -426 41 -395 Q-23 -405 -55 -356 Q-64 -388 -103 -344 Q-173 -313 -195 -355 M-222 -288 Q-132 -269 -90 -332 Q-116 -253 -222 -288 M93 -378 Q180 -367 166 -299 Q138 -360 93 -378',hi,null)
    paint('M-165 -252 Q-79 -265 -18 -344 Q-33 -252 -165 -252 M-162 -177 Q-64 -187 -8 -269 Q18 -315 66 -269 Q54 -333 -2 -298 Q-39 -231 -162 -177 M83 -293 Q111 -331 131 -274 Q151 -226 194 -226 Q168 -199 141 -232 Q111 -304 83 -293',lo,null)
    if(id===0){
     paint('M-27 -281 Q43 -245 9 -133 Q104 -208 36 -288',hair)
     paint('M-11 -395 C94 -398 90 -461 -5 -472 Q137 -507 100 -386',hair)
     paint('M28 -468 Q84 -466 87 -419 Q66 -448 28 -468',hi,null)
    }else{
     paint('M-100 -386 Q-25 -488 53 -409 Q-27 -450 -100 -386 M-121 -248 Q-48 -261 2 -353 Q-9 -269 -121 -248',hi,null)
     paint('M-43 -296 Q-6 -264 -48 -157 Q36 -200 10 -306',hair);paint("M65 -360 Q110 -247 174 -276 Q195 -284 205 -294 Q206 -237 148 -240 Q173 -217 214 -233 Q171 -174 114 -219 Q88 -247 65 -260",hair);paint("M99 -312 Q130 -247 175 -259 Q120 -236 99 -312",hi,null);paint("M-128 -311 Q-65 -353 -39 -396 Q-85 -381 -128 -311",hi,null)
    }
   }
  })
 }

 function jacket(r){
  at(0,0,r.lean,1-.22*sin(r.body),r.short,()=>{
   paint('M-50 -477 L-48 -370 Q8 -349 46 -376 L40 -480Z',skin)
   paint('M-64 -407 Q-161 -399 -151 -261 L-122 -201 Q-164 -63 -138 12 Q0 40 133 13 Q147 -33 126 -141 C111 -227 211 -377 53 -410Z',coat)
   paint('M-147 -329 Q-116 -211 -77 -218 Q-136 -102 -124 -57 Q-69 -108 -73 -133 Q-73 -26 -131 7 L-89 20 Q-103 -34 86 -23 L29 -63 L-99 -21 Q-33 -98 -24 -203Z',shadow,null)
   at(111*sin(r.body),0,0,Math.max(.27,cos(r.body)),1,()=>{
    paint('M-54 -376 Q-9 -337 53 -373 L39 -96 L-30 -96Z',id===3?'#4e6063':'#fae3cc')
    paint('M-28 -280 Q-12 -228 26 -256 L-28 -210Z',id===3?'#273338':'#d3af98',null)
    paint('M-31 -91 L38 -91 L54 22 L-52 22Z',id===1?'#e4a37d':'#523c48')
    paint('M-32 -100 L43 -96 L43 -67 L-41 -67Z','#3b2631')
    paint('M-22 -103 L21 -101 L21 -77 L-22 -77Z',null,'#ebcab0',6)
   })
   const seam=113*sin(r.body)-42
   if(id!==0){
    at(seam,-299,0,1,1,()=>{
     paint('M-47 -97 L-86 -20 L-17 -45 L20 -4 L-6 -71Z',coat)
     paint('M-68 -37 L-30 -86 L-37 -68Z',light[id],null)
     paint('M-85 10 H-15 L-18 90 H-86Z',shadow,ink,6)
     paint('M-83 10 H-15 L-16 33 L-83 36Z',coat,ink,6)
     for(let y=41;y<320;y+=80)oval(0,y,10,10,'#e6ae5b',ink,4)
    })
   }else{
    paint('M-131 -30 Q-70 -14 -14 -34 L-21 22 L-136 12Z',trim)
    at(seam+19,0,0,1,1,()=>paint('M6 -308 L-13 12',null,'#ebd6c9',9))
    at(-99+110*sin(r.body),-358,0,1,1,()=>{
     paint('M-98 -34 Q-19 -74 103 -13 Q-64 -4 -95 0Z','#413037')
     oval(72+98*cos(r.body),-6,40,50,'#41363b',ink)
     oval(71+98*cos(r.body),-6,26,39,'#352b31','#dec3b6',6)
    })
   }
  })
 }
 function arm(r,j,k){
  const a=j.a,e=[j.e[0]+k*73*(1-r.side),j.e[1]],w=[j.w[0]+k*33*(1-r.side),j.w[1]]
  const long=id===0, far=k===1&&r.side>.45
  const cloth=far?shadow:coat
  const wrist=atan2(e[0]-w[0],w[1]-e[1])
  relaxed(c,w,k,wrist*.66,0)
  if(!long)at(w[0],w[1],wrist,1,1,()=>{
   paint('M-36 -189 Q-38 -69 -26 10 L29 14 Q34 -78 37 -186',skin);paint('M-26 -47 L-27 21 Q-7 43 28 22 L26 -41Z',skin,null)
   paint('M-27 -122 Q5 -135 30 -109 L29 -146 L-32 -145Z',cheek,null)
  })
  const stop=long?1:.29
  const C=[e[0]+stop*(w[0]-e[0]),e[1]+stop*(w[1]-e[1])]
  const T=[a[0]-k*24,a[1]-42]
  // Both sleeve edges run uninterrupted over the elbow. The cuff and buried palm rotate about one wrist.
  const p=new Path2D()
  p.moveTo(...T)
  p.quadraticCurveTo(a[0]-76,a[1]-33,a[0]-66,a[1]+48)
  p.bezierCurveTo(a[0]-59,a[1]+99,e[0]-111,e[1]+3,C[0]-53,C[1]-16)
  p.quadraticCurveTo(C[0]-33,C[1]+22,C[0]+50,C[1]-7)
  p.bezierCurveTo(e[0]+94,e[1]-7,a[0]+58,a[1]+96,a[0]+59,a[1]+41)
  p.quadraticCurveTo(a[0]+65,a[1]-17,...T)
  c.strokeStyle=ink;c.lineWidth=15;c.stroke(p)
  c.fillStyle=cloth;c.fill(p)
  if(!far)oval(a[0]-k*18,a[1]+7,44,50,coat)
  c.save();c.clip(p)
  at(a[0],a[1],0,k,1,()=>{
   paint('M29 -53 Q83 -6 35 110 Q47 34 8 -44Z',light[id],null)
   paint('M-38 45 Q-26 95 25 107 Q-27 102 -36 152Z',shadow,null)
  })
  at(...e,wrist,1,1,()=>paint('M-61 -33 Q-14 -14 -50 37 L18 46 Q-6 24 -34 23Z',shadow,null))
  c.restore()
  at(...C,wrist,1,1,()=>{
   paint('M-50 -46 Q-10 -60 51 -44 Q64 -19 43 7 Q7 -2 -42 8 Q-59 -16 -50 -46Z',far&&long?ink:trim,ink,8)
   if(long)for(let i=-30;i<=30;i+=15)paint('M'+i+' -44l0 43',null,'#362430',4)
  })
 }
 function tintedLegs(){
  const pants=id===1?['#361d18','#865640','#a86e53','#bd8263','#e1a57f','#f4c493']:
                       ['#231624','#2c1e29','#382632','#42303f','#56404d','#7b5669']
  const swatches=['#320d20','#401125 #481128','#50122b #5a142e #60132e',
   '#621631 #681832 #71213e #761c39','#782444 #7d1f3e #812141 #82223d',
   '#92264b #93264a #9a2d4c #a03350 #a33452']
  const colors={}
  swatches.forEach((set,index)=>set.split(' ').forEach(col=>colors[col]=pants[index]))
  if(id!==0)Object.assign(colors,{'#fce4d2':id===1?'#694237':'#48323f','#edd5cd':'#432933','#c59d9b':'#281822','#e8b9a7':'#34212a'})
  const dye=v=>colors[v]||v
  return new Proxy(c,{
   get(t,k){
    if(k==='createLinearGradient')return (...args)=>{
     const g=c.createLinearGradient(...args),add=g.addColorStop.bind(g)
     g.addColorStop=(s,v)=>add(s,dye(v));return g
    }
    return typeof t[k]==='function'?t[k].bind(t):t[k]
   },
   set(t,k,v){t[k]=k==='strokeStyle'||k==='fillStyle'?dye(v):v;return true}
  })
 }
 for(id=0;id<4;id++){
  const sheet=make(8,6),legs=tintedLegs()
  ink=inks[id];coat=fabric[id];shadow=crease[id];trim=lining[id];hair=hairs[id];hi=sheen[id];lo=shade[id]
  for(let i=0;i<48;i++){
   const heading=i<24?4:1+Math.floor((i-24)/8)
   const yaw=heading*PI/8,n=i<24?i:(i%8)*3
   const s=gaitPose(n*1.1/24,1,yaw,0,n/24)
   c.clearRect(0,0,width,height)
   c.lineJoin=c.lineCap='round'
   at(width/2+F*scale*s.hip.x*cos(yaw),ground-F*scale*s.hip.y,0,scale,scale,()=>{
    if(id===2){drawPlum(c,c,{},s,yaw,.055*cos(yaw));return}
    const r=layout(s,yaw,.055*cos(yaw)),near=armKeys(s,r,-1),far=armKeys(s,r,1)
    if(!far.near)arm(r,far,1)
    r.legs.forEach(({k,h,kn,a,angle,slope},index)=>drawLeg(legs,k,h,kn,a,angle,slope,index===0&&r.side>.3))
    jacket(r)
    if(far.near)arm(r,far,1)
    arm(r,near,-1)
    if(id===0)at(-99+110*sin(r.body),-355,0,1,1,()=>{
     oval(16,0,48,56,'#514850',ink)
     oval(15,1,33,42,'#352b31','#dec3b6',7)
     paint('M-11 -11 Q-2 -35 21 -29 Q3 -24 -11 -11','#898082',null)
    })
    const [x,y]=r.chin
    at(x,y+6*cos(yaw),r.tilt,1,1,()=>face(yaw,s.step.swing))
   })
   const pixels=c.getImageData(0,0,width,height).data
   let left=width,right=0,top=height,bottom=0
   for(let j=3;j<pixels.length;j+=4)if(pixels[j]>63){
    const n=j>>2,col=n%width,row=Math.floor(n/width)
    left=Math.min(left,col);right=Math.max(right,col);top=Math.min(top,row);bottom=Math.max(bottom,row)
   }
   if(left<2||right>=width-2||top<2||bottom>=height-2||bottom<ground-6)
    throw Error('Frame bounds '+[id,i,left,right,top,bottom])
   let l=width,r=0
   for(let y=top;y<top+64;y++)
    for(let x=0;x<width;x++)if(pixels[(y*width+x)*4+3]>96){l=Math.min(l,x);r=Math.max(r,x)}
   result.anchors.push(Math.round((l+r+1)/2),top)
   sheet.drawImage(c.canvas,(i%8)*width,Math.floor(i/8)*height)
   const test=[24,32,40,0,6,12].indexOf(i)
   if(test>=0)sample.drawImage(c.canvas,test*width,id*height)
  }
  result['Walk'+names[id]]=png(sheet)
 }
 result.Sample=png(sample)
 return result
}
run().catch(e=>{console.error(e);process.exitCode=1})
