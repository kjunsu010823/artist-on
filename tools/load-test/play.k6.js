// Isolated Docker network only. Never log credentials or send the fixture to cloud.
import http from 'k6/http';
import exec from 'k6/execution';
import {check, sleep} from 'k6';
import {SharedArray} from 'k6/data';
import {Counter, Trend} from 'k6/metrics';

const origin = __ENV.BASE_URL;
if (!/^http:\/\/(127\.0\.0\.1|192\.168\.\d+\.\d+|172\.(1[6-9]|2\d|3[01])\.\d+\.\d+):\d+$/.test(origin) || __ENV.K6_HTTP_DEBUG)
    throw new Error('Use the isolated test network without HTTP debugging');
const url = origin + '/api/v1/';
const vus = Number(__ENV.VUS);
const after = __ENV.ARM === 'events';
if (!['events','poll'].includes(__ENV.ARM) || ![50,1500,2000,3000].includes(vus)) throw new Error('Bad scenario');
const warm = vus === 50;
const retries = !warm && after && __ENV.RETRY_HUD === '1';
const guests = new SharedArray('guest', () => JSON.parse(open('./guests.json')));
const plans = new SharedArray('actions', () => JSON.parse(open('./actions.json')));
const expected = action => plans.slice(0,vus).filter(x=>x===action).length;
const refused=new Counter('tcp_refused'), timeouts=new Counter('timeouts'), polls=new Counter('hud_periodic');
const ready=new Trend('login_to_hud_ms',true), recover=new Trend('recover_to_hud_ms',true);
const routes = {};
for (const r of ['login','return_login','hud_first','hud_retry','hud_event','hud_resume','hud_poll','facilities','notifications','training_board','training_start','gig_board','gig_start'])
    routes[r] = {ms:new Trend(r+'_ms',true), n:new Counter(r+'_reqs')};
export const options = {
    scenarios:{play:{executor:'per-vu-iterations',vus,iterations:1,maxDuration:'2m'}},
    maxRedirects:0, summaryTrendStats:['avg','min','med','p(90)','p(95)','p(99)','max','count'],
    thresholds:{checks:['rate==1'],http_req_failed:['rate==0'],iterations:['count=='+vus],
        hud_first_reqs:['count=='+vus],tcp_refused:['count==0'],timeouts:['count==0'],
        ...(warm?{}:{training_start_reqs:['count=='+expected('training')],gig_start_reqs:['count=='+expected('gig')],
            hud_periodic:[after?'count==0':'count>0'],hud_resume_reqs:['count=='+(expected('resume')+expected('return'))]})}
};
const validMoney=d=>Number.isSafeInteger(d.balance)&&d.balance>=0;

export default function() {
    const index=exec.vu.idInTest-1, user=guests[index], action=plans[index];
    let token='', nextHud=Infinity;
    function call(route,path,payload,validate,attempt=0){
        const headers={'Content-Type':'application/json','X-App':'load/v'+vus};
        if(token)headers.Authorization='Bearer '+token;
        const r=http.request(payload?'POST':'GET',url+path,payload?JSON.stringify(payload):null,
            {headers,timeout:'10s',tags:{endpoint:route},responseCallback:http.expectedStatuses(200)});
        routes[route].ms.add(r.timings.duration); routes[route].n.add(1);
        timeouts.add(!r.status && /timeout|deadline/i.test(r.error||'')?1:0);
        refused.add(!r.status && /refused/i.test(r.error||'')?1:0);
        let d=null;
        try { if(r.status===200)d=r.json(); } catch (_) {}
        // Optional recovery measurement only. Always count original HTTP failures and timeout thresholds.
        if(retries && path==='hub/hud' && r.status!==200 && attempt<2){
            sleep(attempt===0?1:4);
            return call('hud_retry',path,null,validate,attempt+1);
        }
        if(!check(d,{[route]:x=>!!x && !!validate(x)}))throw new Error(route+' failed, HTTP '+r.status);
        return d;
    }
    function login(route){
        token='';
        token=call(route,'auth/guest/session',{guestKey:user.guestKey},
            d=>d.userId===user.userId&&d.hasAgency&&d.accessToken).accessToken;
    }
    function hud(route){
        nextHud=after?Infinity:Date.now()+15000;
        return call(route,'hub/hud',null,d=>validMoney(d)&&d.agencyName&&Array.isArray(d.activities));
    }
    function facilities(){ call('facilities','facilities',null,d=>validMoney(d)&&d.facilities.length>0); }
    function change(){
        const train=action==='training', key=train?'training':'gig', path=train?'trainings':'gigs';
        const board=call(key+'_board',path,null,d=>validMoney(d)&&Array.isArray(d.artists));
        if(!after)hud('hud_event');
        const a=board.artists.find(x=>x.status==='IDLE'&&(!train||x.skills.some(s=>!s.capped)));
        const gig=train?null:board.gigs.find(g=>g.kind==='PART_TIME');
        const body=train?{artistId:a.id,sessionId:a.skills.find(s=>!s.capped).id,expectedCost:board.cost}
            :{artistId:a.id,gigId:gig.id,expectedPay:gig.pay,expectedMinutes:gig.minutes};
        sleep(1.2+(index%5)*0.23);
        call(key+'_start',path,body,d=>validMoney(d)&&d.active.some(t=>t.artistId===a.id&&(train||t.gigId===gig.id)));
        const updated=hud('hud_event');
        check(updated,{'activity visible':d=>d.activities.some(x=>x.kind===(train?'TRAINING':'GIG'))});
    }
    const start=Date.now();
    login('login');
    const first=hud('hud_first');
    ready.add(Date.now()-start);
    polls.add(0);
    if(warm)return;
    const t=Date.now(), end=t+42000;
    facilities();
    let alert=t, event=action==='idle'?Infinity:t+(action==='training'||action==='gig'?6800:11600)+(index*137%4200);
    while(true){
        const next=Math.min(alert,event,nextHud,end);
        if(next>Date.now())sleep(Math.max(0,next-Date.now())/1000);
        if(next>=end)break;
        if(next===event){
            event=Infinity;
            if(action==='return'||action==='resume'){
                sleep(10+(index%3));
                const back=Date.now();
                if(action==='return')login('return_login');
                hud('hud_resume');recover.add(Date.now()-back);
                facilities();alert=Date.now();
            } else change();
        }else if(next===nextHud){
            hud('hud_poll');polls.add(1);
        }else{
            call('notifications','notifications?limit=30',null,d=>Array.isArray(d.notifications)&&d.unreadCount>=0);
            alert=Date.now()+5000;
        }
    }
}
