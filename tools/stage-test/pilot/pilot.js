import http from 'k6/http';
import { check } from 'k6';
const BASE = __ENV.BASE || 'http://host.docker.internal:18490';
const USERS = parseInt(__ENV.USERS || '300');
const RATES = (__ENV.RATES || '50,100,200,400,800').split(',').map(Number);
const STEP = parseInt(__ENV.STEP || '45');
const scenarios = {};
RATES.forEach((r, i) => {
  scenarios[`r${r}`] = { executor: 'constant-arrival-rate', rate: r, timeUnit: '1s', duration: `${STEP}s`,
    startTime: `${i * (STEP + 5)}s`, preAllocatedVUs: Math.max(20, Math.ceil(r / 4)), maxVUs: r * 2, tags: { step: `r${r}` } };
});
export const options = { scenarios, setupTimeout: '300s', summaryTrendStats: ['p(50)', 'p(95)', 'p(99)', 'max'],
  thresholds: Object.fromEntries(RATES.flatMap(r => [[`http_req_duration{step:r${r}}`, ['p(95)<100000']], [`http_req_failed{step:r${r}}`, ['rate<1']]])) };
export function setup() {
  const tokens = [];
  for (let i = 0; i < USERS; i++) {
    const s = http.post(`${BASE}/api/v1/auth/guest`, null);
    const t = s.json('accessToken');
    http.post(`${BASE}/api/v1/dev/agency`, null, { headers: { Authorization: `Bearer ${t}` } });
    tokens.push(t);
  }
  return { tokens };
}
// weights per player per 15 s: notifications 3, hud 1, room 1, auction 1.5
const MIX = [['/api/v1/notifications?limit=30', 3], ['/api/v1/hub/hud', 1], ['/api/v1/trainings', 1], ['/api/v1/auctions', 1.5]];
const TOTAL = MIX.reduce((a, m) => a + m[1], 0);
export default function (data) {
  const t = data.tokens[Math.floor(Math.random() * data.tokens.length)];
  let x = Math.random() * TOTAL, path = MIX[0][0];
  for (const [p, w] of MIX) { if ((x -= w) < 0) { path = p; break; } }
  const name = path.split('?')[0];
  const res = http.get(`${BASE}${path}`, { headers: { Authorization: `Bearer ${t}` }, tags: { name } });
  check(res, { ok: r => r.status === 200 });
}
