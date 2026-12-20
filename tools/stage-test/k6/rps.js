// H-rps (deploy-test-plan 3.1, v4 scale-down): fixed request mix at fixed arrival rates.
//   RATES=10,20,40 STEP=30   step ladder, one scenario per rate, tagged step:r<rate>
//   RATE=40 DURATION=60s     one constant step (ci/perf-smoke.sh)
//   MEASURE=30 MEASURE_FOR=40  optional fixed-rate step before the ladder, tagged step:measure
//   STOP_ON_FAIL=1           abort at the first ladder step that misses p95 < 200 ms / errors < 0.5% / 98% throughput
// The first iteration of every step logs "STEP <name> <epoch ms>" so sweep.sh can line up container CPU samples.
//   WARM=20 WARM_FOR=60      warm-up rate and seconds before everything (tagged step:warm, not judged)
//   USERS=100 BASE=http://host.docker.internal:18590 INSECURE=1 (self-signed staging TLS)
import http from 'k6/http';
import exec from 'k6/execution';
import { check } from 'k6';

const BASE = __ENV.BASE || 'http://host.docker.internal:18590';
const USERS = parseInt(__ENV.USERS || '100');
const STEP = parseInt(__ENV.STEP || '30');
const GAP = 5;
const single = __ENV.RATE ? [{ name: 'run', rate: Number(__ENV.RATE), duration: __ENV.DURATION || '60s' }] : [];
const ladder = (__ENV.RATES || '').split(',').filter(Boolean).map(Number)
  .map(r => ({ name: `r${r}`, rate: r, duration: `${STEP}s` }));
const pre = [];
if (__ENV.WARM) pre.push({ name: 'warm', rate: Number(__ENV.WARM), duration: `${__ENV.WARM_FOR || 20}s` });
if (__ENV.MEASURE) pre.push({ name: 'measure', rate: Number(__ENV.MEASURE), duration: `${__ENV.MEASURE_FOR || 40}s` });
const steps = [...pre, ...single, ...ladder];

const scenarios = {};
let start = 0;
for (const s of steps) {
  scenarios[s.name] = {
    executor: 'constant-arrival-rate', rate: s.rate, timeUnit: '1s', duration: s.duration, startTime: `${start}s`,
    preAllocatedVUs: Math.max(10, Math.ceil(s.rate / 4)), maxVUs: Math.max(20, s.rate * 2), tags: { step: s.name },
  };
  start += parseInt(s.duration) + GAP;
}
// A threshold per step makes k6 keep the tagged sub-metrics in --summary-export. Without STOP_ON_FAIL the limits
// never fail the run; with it a ladder step that misses the judgement ends the test, so no heavier step follows.
const stop = __ENV.STOP_ON_FAIL === '1';
const judged = s => stop && s.name.startsWith('r');
const limit = (expr, s) => judged(s) ? [{ threshold: expr, abortOnFail: true, delayAbortEval: '10s' }] : [];
export const options = {
  scenarios, setupTimeout: '300s', insecureSkipTLSVerify: __ENV.INSECURE === '1',
  summaryTrendStats: ['p(50)', 'p(95)', 'p(99)', 'max'],
  thresholds: Object.fromEntries(steps.flatMap(s => [
    [`http_req_duration{step:${s.name}}`, ['p(95)<1000000', ...limit('p(95)<200', s)]],
    [`http_req_failed{step:${s.name}}`, ['rate<=1', ...limit('rate<0.005', s)]],
    [`http_reqs{step:${s.name}}`, ['count>=0']],
    [`dropped_iterations{scenario:${s.name}}`, ['count>=0',
      ...limit(`count<${Math.ceil(s.rate * parseInt(s.duration) * 0.02) + 1}`, s)]]])),
};

export function setup() {
  const tokens = [];
  for (let i = 0; i < USERS; i++) {
    const s = http.post(`${BASE}/api/v1/auth/guest`, null, { tags: { step: 'setup' } });
    const t = s.json('accessToken');
    http.post(`${BASE}/api/v1/dev/agency`, null, { headers: { Authorization: `Bearer ${t}` }, tags: { step: 'setup' } });
    tokens.push(t);
  }
  return { tokens };
}

// Client polling mix per player per 15 s (pilot): notifications 3, HUD 1, room 1, auction 1.5 = 0.433 rps per player.
const MIX = [['/api/v1/notifications?limit=30', 3], ['/api/v1/hub/hud', 1], ['/api/v1/trainings', 1], ['/api/v1/auctions', 1.5]];
const TOTAL = MIX.reduce((a, m) => a + m[1], 0);

export default function (data) {
  if (exec.scenario.iterationInTest === 0) console.log(`STEP ${exec.scenario.name} ${Date.now()}`);
  const t = data.tokens[Math.floor(Math.random() * data.tokens.length)];
  let x = Math.random() * TOTAL, path = MIX[0][0];
  for (const [p, w] of MIX) { if ((x -= w) < 0) { path = p; break; } }
  const res = http.get(`${BASE}${path}`, { headers: { Authorization: `Bearer ${t}` }, tags: { name: path.split('?')[0] } });
  check(res, { ok: r => r.status === 200 });
}
