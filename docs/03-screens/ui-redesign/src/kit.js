const el=document.getElementById("app");
// 공용 부품. Unity의 Core/UI 공용 부품과 이름을 맞춘다.
const q=new URLSearchParams(location.search), P=q.get('p')==='1', S=q.get('s')||'hub';
const R='../../../../', ART=R+'src/game/Assets/_Project/Art/', CH=R+'docs/09-assets/characters/confirmed/';
const IMG={building:ART+'Hub/Resources/Hub/AgencyBuilding.png',studio:ART+'Hub/RoomBackgrounds/StudioLevel01.png',practice:ART+'Hub/RoomBackgrounds/PracticeLevel01.png',
 office:ART+'Hub/RoomBackgrounds/OfficeLevel01.png',lounge:ART+'Hub/RoomBackgrounds/LoungeLevel01.png'};
const WHO={하람:'haram',세이지:'sage',플럼:'plum',네이비:'navy',한결:'hangyeol',불쑥:'bulssuk'};
const SES={보컬:'mic',피아노:'piano',스트링:'strings',드럼:'drum',신스패드:'synth',베이스:'bass'};
const ico=(n,s=28,c='')=>`<svg class="x0" width="${s}" height="${s}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" style="${c}">${ICONS[n]||''}</svg>`;
const COIN=(s=34)=>`<svg class="x0" width="${s}" height="${s}" viewBox="0 0 24 24"><circle cx="12" cy="12" r="11" fill="#F5B544"/><circle cx="12" cy="12" r="8.2" fill="none" stroke="#A8701A" stroke-width="1.4"/><path d="M10 16.2V8.6l5.4-1.2v7.2" fill="none" stroke="#6B430A" stroke-width="1.6"/><circle cx="8.8" cy="16.2" r="1.7" fill="#6B430A"/><circle cx="14.2" cy="14.8" r="1.7" fill="#6B430A"/></svg>`;
const btn=(k,l,i='',sub='',st='')=>`<div class="btn ${k}" style="${st}">${i?(i==='coin'?COIN(28):ico(i,26)):''}<span>${l}</span>${sub?`<small>${sub}</small>`:''}</div>`;
const chip=(t,k='',i='')=>`<span class="chip ${k}">${i?ico(i,18):''}${t}</span>`;
const gr=g=>`<span class="gr g${g}">잠재력 ${g}</span>`;
const RK=['입문','실무','숙련','전문'];
const pip=n=>`<span class="pip">${[0,1,2,3].map(i=>`<i class="${i<=n?'o':''}"></i>`).join('')}</span>`;
const bar=(v,m,c='var(--teal)',h=12)=>`<div class="bar" style="height:${h}px"><i style="width:${Math.min(100,100*v/m)}%;background:${c}"></i></div>`;
const eq=(n,h,on=1,seed=3)=>`<div class="eq" style="height:${h}px">${Array.from({length:n},(_,i)=>`<i style="height:${on?22+Math.abs(Math.sin((i+seed)*1.7)*78):8}%;${on?'':'background:var(--line2)'}"></i>`).join('')}</div>`;
const por=(n,w,h,st='')=>WHO[n]?`<div class="por" style="width:${w};height:${h};background-image:url(${CH+WHO[n]}/illustration.png);${st}"></div>`
 :`<div class="por f ac jc" style="width:${w};height:${h};background:linear-gradient(160deg,#39405a,#20242f);color:#7d85a3;${st}">${ico('user',44)}</div>`;
const toon=(n,x,y,h,fl='')=>`<img class="a" src="${CH+WHO[n]}/cartoon.png" style="left:${x}px;top:${y}px;height:${h}px;filter:drop-shadow(0 4px 5px rgba(0,0,0,.55));${fl?'transform:scaleX(-1);':''}">`;
const bg=(k,pos='50% 45%',sz='cover',dark=.72)=>`<div class="bgi" style="background-image:linear-gradient(rgba(13,14,20,${dark}),rgba(13,14,20,${Math.min(1,dark+.14)})),url(${IMG[k]});background-size:${sz};background-position:${pos}"></div>`;
const ib=(i,b,nm='')=>`<div class="ib">${ico(i,32)}${b?`<span class="bd">${b}</span>`:''}</div>`;
// 한 줄 HUD: 허브에서는 기획사 정보, 화면 안에서는 [뒤로 + 제목]
const hud=(title,{bal='1,550',mail=2,noti=3,right=''}={})=>`<div class="a hud" style="z-index:5">${title?
 `<div class="ib">${ico('back',34)}</div><div class="h1 nw" style="font-size:${P?26:32}px">${title}</div>`:
 `<div class="f ac g12 card" style="height:68px;padding:0 ${P?14:20}px 0 8px;border-radius:16px"><div class="f ac jc" style="width:52px;height:52px;border-radius:12px;background:#55446A">${ico('disc',34)}</div><div class="c g4"><div class="f ac g8"><span class="b nw" style="font-size:20px">달빛기획</span><span class="amb b sm nw">Lv.3</span></div><div style="width:${P?118:150}px">${bar(62,100,'var(--amb)',8)}</div></div></div>`}
 <div class="x1"></div>${right}<div class="coin num">${COIN()}${bal}</div>${ib('mail',mail)}${ib('bell',noti)}${ib('settings')}</div>`;
// 본문 영역: HUD 아래
const body=(h,st='')=>`<div class="a" style="left:20px;right:20px;top:92px;bottom:20px;${st}">${h}</div>`;
const SCR={};
