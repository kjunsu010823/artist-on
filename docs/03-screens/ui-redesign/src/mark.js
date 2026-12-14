// 명세서용: 주소 뒤 #spec=[위치 표현,...] 이 있으면 요소에 번호를 찍고 크기를 재서 #measure에 적는다.
// 위치 표현: "=글자^.btn" 글자가 있는 요소에서 가장 가까운 .btn / ".eq@1" CSS 두 번째 / 앞에 "!"를 붙이면 맨 위 패널 안에서 찾는다.
(()=>{
 if(!location.hash.startsWith('#spec='))return;
 const list=JSON.parse(decodeURIComponent(location.hash.slice(6))), app=document.getElementById('app'), O=app.getBoundingClientRect();
 const shown=e=>{const r=e.getBoundingClientRect();return r.width>0&&r.height>0&&getComputedStyle(e).visibility!=='hidden'};
 const find=q=>{
  if(q.includes('|')){for(const a of q.split('|')){const e=find(a);if(e)return e}return}
  let root=app;if(q[0]==='!'){root=[...app.querySelectorAll('.sheet')].pop()||app;q=q.slice(1)}
  let n=0;const m=q.match(/@(\d+)$/);if(m){n=+m[1];q=q.slice(0,-m[0].length)}
  let hit;
  if(q[0]==='='){
   const [t,up]=q.slice(1).split('^');
   const all=[...root.querySelectorAll('*')].filter(e=>!e.closest('svg')&&e.textContent.includes(t)&&![...e.children].some(c=>c.textContent.includes(t)));
   const rank=e=>(e.textContent.trim()===t?0:1);
   hit=all.sort((a,b)=>rank(a)-rank(b)).map(e=>up?e.closest(up):e).filter(Boolean);
   hit=[...new Set(hit)];
  }else hit=[...root.querySelectorAll(q)];
  return hit.filter(shown)[n];
 };
 const TOK={'242, 240, 234':'Ink','169, 173, 189':'Muted','138, 143, 163':'Disabled','245, 181, 68':'Amber','26, 20, 6':'AmberInk','79, 209, 197':'Teal','11, 37, 34':'TealInk','255, 155, 143':'Coral','232, 160, 180':'Ballad','157, 176, 255':'Rnb','255, 255, 255':'White','31, 31, 31':'Black'};
 const look=e=>{
  const c=e.classList,s=getComputedStyle(e),o=[];
  if(c.contains('btn'))o.push(({p:'주 버튼',s:'보조 버튼',t:'소리 버튼',d:'잠긴 버튼',q:'글자 버튼',w:'흰 버튼'})[['p','s','t','d','q','w'].find(k=>c.contains(k))]||'버튼');
  else if(c.contains('ib'))o.push('아이콘 버튼');else if(c.contains('coin'))o.push('재화 알약');else if(c.contains('chip'))o.push('알약');
  else if(c.contains('tab'))o.push('탭');else if(c.contains('card'))o.push(c.contains('sel')?'카드(선택됨)':'카드');else if(c.contains('por'))o.push('초상');
  else if(c.contains('lp'))o.push('LP');else if(c.contains('eq'))o.push('이퀄라이저');else if(c.contains('bar'))o.push('막대');else if(c.contains('in'))o.push('안쪽 면');
  if(s.borderTopStyle==='dashed'&&!c.contains('btn'))o.push('점선');
  const w=document.createTreeWalker(e,4);let t;while((t=w.nextNode())&&(!t.data.trim()||t.parentElement.closest('svg')));
  if(t&&!c.contains('ib')){const f=getComputedStyle(t.parentElement),k=(f.color.match(/\d+, \d+, \d+/)||[''])[0];
   o.push((f.fontFamily.includes('Black Han')?'Display ':'')+parseFloat(f.fontSize)+(f.fontFamily.includes('Black Han')?'':+f.fontWeight>=600?' Bold':' Regular')+(TOK[k]?' · '+TOK[k]:''));}
  return o.join(' · ');
 };
 const run=()=>{
  const out=[],used=[];
  const els=list.map(q=>{try{return find(q)}catch(x){return null}});
  els.forEach((e,i)=>{
   if(!e){out.push(null);return}
   const r=e.getBoundingClientRect(),x=r.left-O.left,y=r.top-O.top;out.push({x:Math.round(x),y:Math.round(y),w:Math.round(r.width),h:Math.round(r.height),look:look(e)});
   const b=document.createElement('div');b.style.cssText=`position:absolute;z-index:90;pointer-events:none;left:${x-3}px;top:${y-3}px;width:${r.width+6}px;height:${r.height+6}px;border:2.5px solid #FF2E88;border-radius:12px`;app.append(b);
   let nx=Math.max(1,Math.min(app.clientWidth-29,x-22)),ny=Math.max(1,Math.min(app.clientHeight-29,y-21));
   while(used.some(u=>Math.abs(u[0]-nx)<27&&Math.abs(u[1]-ny)<27)){nx+=28;if(nx>app.clientWidth-29){nx=1;ny+=28}}used.push([nx,ny]);
   const d=document.createElement('div');d.textContent=i+1;d.style.cssText=`position:absolute;z-index:95;left:${nx}px;top:${ny}px;width:28px;height:28px;border-radius:14px;background:#FF2E88;color:#fff;font:700 16px/24px 'IBM Plex Sans KR';text-align:center;border:2px solid #fff`;app.append(d);
  });
  const m=document.createElement('script');m.type='application/json';m.id='measure';m.textContent=JSON.stringify(out);document.body.append(m);
 };
 document.fonts.ready.then(()=>setTimeout(run,300));
})();
