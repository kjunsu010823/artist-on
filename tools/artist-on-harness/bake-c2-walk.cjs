// Bake approved C2 rig poses for the fixed, front-facing Studio camera.
// node bake-c2-walk.cjs PATH_TO_artist-on-hq-web/Tools OUTPUT_DIR
// Use the web art workspace's three, esbuild and playwright-core dependencies.
const fs=require('node:fs'), path=require('node:path')
const source=path.resolve(process.argv[2]), out=path.resolve(process.argv[3])
const roots=[source,path.resolve(source,'../../artist-on-studio-3d')]
const load=name=>require(require.resolve(name,{paths:roots}))
const {chromium}=load('playwright-core')
const portraitRoot=path.resolve(__dirname,'../../docs/09-assets/characters/walk-profile')
const portraitSpec=JSON.parse(fs.readFileSync(path.join(portraitRoot,'turns.json'),'utf8'))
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
  const portraits=Object.fromEntries(Object.entries(portraitSpec).map(([name,entry])=>[
   name,{views:entry.views,url:'data:image/png;base64,'+fs.readFileSync(path.join(portraitRoot,entry.file)).toString('base64')}
  ]))
  await page.evaluate(async data=>{
   window.walkPortraits={}
   for(const [name,entry] of Object.entries(data)){
    const image=new Image()
    image.src=entry.url
    await image.decode()
    if(entry.views.length!==4)throw Error('Four head angles required: '+name)
    for(const {crop,pivot,height} of entry.views){
     const [x,y,w,h]=crop
     if(x<0||y<0||w<=0||h<=0||x+w>image.width||y+h>image.height||
        pivot[0]<0||pivot[0]>w||pivot[1]<=0||pivot[1]>h||height<=0)
      throw Error('Invalid portrait crop: '+name)
    }
    window.walkPortraits[name]={image,views:entry.views}
   }
  },portraits)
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
 const skin='#ffcaac',cheek='#ed916d'
 let id,ink,coat,shadow,trim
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
 function face(heading){
  const art=window.walkPortraits[names[id]]
  const cel=art.views[heading-1]
  const [sx,sy,sw,sh]=cel.crop,[px,py]=cel.pivot
  const fit=cel.height/py
  c.drawImage(art.image,sx,sy,sw,sh,-px*fit,-py*fit,sw*fit,sh*fit)
 }
 function profileJacket(r,heading){
  const bomber=id===0,extra=heading===3?19:0,hem=bomber?16:92
  // The side panel follows the existing shoulder and hip motion. Collars,
  // hem and the back of each coat are drawn for the profile silhouette.
  at(0,0,r.lean,1,r.short,()=>{
   paint('M-50 -477 L-48 -410 Q-3 -392 43 -413 L34 -477Z',skin)
   paint('M-46 -469 Q-7 -458 35 -467 L36 -437 Q-13 -426 -46 -446Z',cheek,null)
   paint(`M-49 -411 Q${-102-extra} -415 ${-106-extra} -337
    C${-111-extra} -238 -86 -161 -96 -111 Q-104 -42 ${-99-extra} ${hem-9}
    Q-48 ${hem+13} 57 ${hem+6} Q94 ${hem-9} 85 -67
    C76 -171 92 -253 85 -326 Q63 -401 22 -416Z`,coat)
   paint(`M${-96-extra} -355 Q-67 -332 -69 -256 C-85 -185 -56 -132 -79 -85
    Q-86 -38 -71 ${hem-7} Q-95 ${hem-1} ${-96-extra} ${hem-10}
    Q-76 -75 -100 -144 Q-69 -226 ${-96-extra} -355Z`,shadow,null)
   paint('M-82 -394 Q-56 -411 -23 -405 Q-49 -402 -77 -375Z',light[id],null)
   // The shirt and fastening are a narrow frontal edge in the profile view.
   paint(`M45 -374 Q76 -352 77 -308 L74 ${bomber?-24:18} L45 0
    Q53 -158 42 -244Z`,id===3?'#4e6063':'#fae3cc',ink,7)
   if(bomber){
    paint('M-79 -403 Q-45 -434 -14 -410 Q5 -394 38 -414 L62 -388 L44 -365 Q-8 -383 -48 -372Z',trim,ink,8)
    paint('M-74 -400 Q-34 -422 -9 -399 M5 -396 L41 -406',null,'#ac8380',5)
    paint('M72 -356 Q76 -224 75 -32',null,'#ead9c9',8)
    paint('M-97 -34 Q-45 -18 58 -30 L62 18 Q-42 32 -99 16Z',trim,ink,9)
    for(let x=-84;x<55;x+=14)paint(`M${x} -26 l1 42`,null,'#3b282f',4)
    paint('M-15 -145 L24 -181 L39 -165 L0 -130Z',shadow,ink,6)
    if(heading===3)paint('M34 -304 L65 -305 L67 -288 L37 -285Z','#d8a450',ink,5)
    paint('M-57 -423 Q-82 -442 -63 -455 Q-16 -466 47 -420 L34 -405 Q-16 -438 -57 -423Z','#332a31',ink,8)
   }else{
    paint('M-51 -408 L-88 -369 L-29 -340 L-14 -380 L43 -353 L68 -381 L28 -415 Q-5 -392 -51 -408Z',coat,ink,9)
    paint('M-57 -399 Q-75 -377 -70 -369 L-29 -345Z',light[id],null)
    paint(`M55 -352 Q68 -322 69 -243 L64 ${hem-5}`,null,shadow,8)
    for(let y=-294;y<hem-16;y+=82)oval(69,y,8,9,'#e6ae5b',ink,4)
    // Profile pockets wrap toward the front rather than becoming frontal squares.
    paint('M-23 -267 L30 -270 L32 -210 Q8 -198 -21 -210Z',coat,ink,6)
    paint('M-27 -276 L32 -278 L30 -252 L-24 -251Z',light[id],ink,5)
    if(id===3){
     paint('M-57 -40 L32 -46 L31 34 Q-13 45 -58 34Z',coat,ink,7)
     paint('M-59 -53 L34 -56 L33 -30 L-59 -27Z',light[id],ink,6)
    }
    paint(`M-75 ${hem-28} Q-46 ${hem-8} 46 ${hem-7}`,null,shadow,6)
   }
  })
 }
 function jacket(r,heading){
  if(heading>=3){profileJacket(r,heading);return}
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
    // Sage and Navy wear longer open overshirts than Haram's bomber.
    paint('M-133 -33 Q-127 33 -137 74 Q-108 104 -30 92 L-22 -43 Q-60 -26 -133 -33Z',coat)
    paint('M81 -35 Q119 -30 134 -43 Q139 7 133 77 Q98 91 56 85 L47 -36Z',coat)
    paint('M-129 26 Q-91 40 -68 23 L-84 68 Q-105 82 -129 64Z',shadow,null)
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
  if(id===3){
   // The jacket's muted lavender shoulder stripe bends with the sleeve.
   c.beginPath()
   c.moveTo(a[0]-32*k,a[1]-35)
   c.quadraticCurveTo(a[0]-58*k,a[1]+57,(a[0]+e[0])*.5-35*k,(a[1]+e[1])*.5)
   c.quadraticCurveTo(e[0]-39*k,e[1]-20,C[0]-31*k,C[1]-15)
   c.lineWidth=15;c.strokeStyle=light[id];c.stroke()
  }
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
  ink=inks[id];coat=fabric[id];shadow=crease[id];trim=lining[id]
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
    jacket(r,heading)
    if(far.near)arm(r,far,1)
    arm(r,near,-1)
    if(id===0)at(heading>=3?-10:-99+110*sin(r.body),-355,0,1,1,()=>{
     oval(16,0,48,56,'#514850',ink)
     oval(15,1,33,42,'#352b31','#dec3b6',7)
     paint('M-11 -11 Q-2 -35 21 -29 Q3 -24 -11 -11','#898082',null)
    })
    const [x,y]=r.chin
    at(x,y+6*cos(yaw),r.tilt,1,1,()=>face(heading))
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
