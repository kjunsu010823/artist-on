// H-ccu (deploy-test-plan 3.1, v4): one VU is one player polling like the client (per 15 s: notifications 3,
// HUD 1, room 1, auction 1.5, with jitter). CCU=50 FOR=5m RAMP=30s BASE=... INSECURE=1
// Judged on p95 < 200 ms and errors < 0.5% (thresholds below fail the run when missed).
import http from 'k6/http';
import { check, sleep } from 'k6';

const BASE = __ENV.BASE || 'http://host.docker.internal:18590';
const CCU = parseInt(__ENV.CCU || '50');
export const options = {
  insecureSkipTLSVerify: __ENV.INSECURE === '1', setupTimeout: '300s',
  summaryTrendStats: ['p(50)', 'p(95)', 'p(99)', 'max'],
  stages: [{ duration: __ENV.RAMP || '30s', target: CCU }, { duration: __ENV.FOR || '5m', target: CCU },
           { duration: '10s', target: 0 }],
  thresholds: { 'http_req_duration{step:play}': ['p(95)<200'], 'http_req_failed{step:play}': ['rate<0.005'] },
};

export function setup() {
  const tokens = [];
  for (let i = 0; i < CCU; i++) {
    const s = http.post(`${BASE}/api/v1/auth/guest`, null, { tags: { step: 'setup' } });
    const t = s.json('accessToken');
    http.post(`${BASE}/api/v1/dev/agency`, null, { headers: { Authorization: `Bearer ${t}` }, tags: { step: 'setup' } });
    tokens.push(t);
  }
  return { tokens };
}

const CYCLE = ['/api/v1/notifications?limit=30', '/api/v1/hub/hud', '/api/v1/notifications?limit=30',
  '/api/v1/trainings', '/api/v1/auctions', '/api/v1/notifications?limit=30'];

export default function (data) {
  const t = data.tokens[(__VU - 1) % data.tokens.length];
  // 6.5 requests per 15 s on average; 1.5 auction polls are approximated by an extra auction poll every other cycle.
  const paths = __ITER % 2 === 0 ? [...CYCLE, '/api/v1/auctions'] : CYCLE;
  for (const p of paths) {
    const res = http.get(`${BASE}${p}`, { headers: { Authorization: `Bearer ${t}` },
      tags: { name: p.split('?')[0], step: 'play' } });
    check(res, { ok: r => r.status === 200 });
    sleep((15 / 6.5) * (0.8 + Math.random() * 0.4));
  }
}
