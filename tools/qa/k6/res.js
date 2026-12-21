// RES-02 (qa-test-plan 9.7, confirmation test for R-05): database slow, then cut, then back, under player load.
// Phases (seconds from the start): base 0-30, slow 30-150 (500 ms on every DB reply), cut 150-180 (db proxy off),
// recover 180-260. Every request is tagged with its phase; teardown prints the status mix per phase.
// Judged: slow -> requests still succeed; cut -> 503 SERVICE_UNAVAILABLE within 3.5 s (p95), no 500;
// recover -> answers 200 again by itself within 60 s; ledger invariants (run.sh) clean.
import http from 'k6/http';
import { sleep } from 'k6';
import { Counter, Trend } from 'k6/metrics';
import exec from 'k6/execution';
import { api, ok, verify, onboard, grant, toxic, clearToxics, caseSummary, TOXI } from './lib.js';

const T = { base: 30, slow: 150, cut: 180, end: 260 };
const status = new Counter('phase_status');
const dur = new Trend('phase_ms', true);
http.setResponseCallback(http.expectedStatuses({ min: 200, max: 499 }));
export const options = {
  setupTimeout: '120s', teardownTimeout: '60s',
  scenarios: {
    players: { executor: 'constant-vus', vus: parseInt(__ENV.VUS || '20'), duration: `${T.end}s`, exec: 'player' },
    fault: { executor: 'shared-iterations', vus: 1, iterations: 1, exec: 'fault', maxDuration: `${T.end + 30}s` },
  },
  summaryTrendStats: ['p(50)', 'p(95)', 'max'],
  thresholds: {
    'phase_ms{phase:cut}': ['p(95)<3500'], 'phase_ms{phase:slow}': ['p(95)<10000'],
    'phase_status{phase:cut,status:500}': ['count<1'], 'phase_status{phase:slow,status:503}': ['count>=0'],
    'phase_status{phase:recover,status:200}': ['count>=0'], 'phase_status{phase:cut,status:503}': ['count>=0'],
    'phase_status{phase:cut,status:502}': ['count>=0'], 'phase_status{phase:cut,status:0}': ['count>=0'],
    'phase_status{phase:slow,status:200}': ['count>=0'], 'phase_status{phase:slow,status:0}': ['count>=0'],
    'phase_status{phase:base,status:200}': ['count>=0'], 'phase_status{phase:recover,status:503}': ['count>=0'],
    'phase_status{phase:recover,status:502}': ['count>=0'], 'phase_status{phase:cut,status:200}': ['count>=0'],
  },
};

export function setup() {
  const players = [];
  for (let i = 0; i < parseInt(__ENV.VUS || '20'); i++) { const p = onboard(); grant(p, 3000); players.push(p); }
  return { players, start: Date.now() + 2000 };
}

const phaseAt = (d) => { const s = (Date.now() - d.start) / 1000; return s < T.base ? 'base' : s < T.slow ? 'slow' : s < T.cut ? 'cut' : 'recover'; };

export function player(d) {
  const p = d.players[(exec.vu.idInTest - 1) % d.players.length];
  while (Date.now() < d.start) sleep(0.1);
  const phase = phaseAt(d);
  const paths = ['/hub/hud', '/notifications?limit=30', '/auctions', '/mail', '/trainings'];
  const path = paths[Math.floor(Math.random() * paths.length)];
  const r = api('GET', path, null, { token: p.token, timeout: '8s', tags: { step: 'res' } });
  // a write too, so the pool and the transactions are exercised
  const w = Math.random() < 0.2 ? api('PUT', '/settings', { sfxVolume: 50, bgmVolume: 50 }, { token: p.token, timeout: '8s', tags: { step: 'res' } }) : null;
  for (const x of [r, w]) {
    if (!x) continue;
    status.add(1, { phase, status: String(x.status), code: x.code || '-' });
    dur.add(x.ms, { phase });
    if (phase === 'cut' && x.status >= 500) console.log(`cut ${x.status} ${x.code || '-'} ${Math.round(x.ms)} ms`);
  }
  sleep(1 + Math.random());
}

export function fault(d) {
  while (Date.now() < d.start) sleep(0.1);
  sleep(T.base);
  console.log(`${new Date().toISOString()} DB latency 500 ms`);
  toxic('db', { name: 'slow', type: 'latency', stream: 'downstream', toxicity: 1, attributes: { latency: 500, jitter: 0 } });
  sleep(T.slow - T.base);
  console.log(`${new Date().toISOString()} DB cut`);
  http.post(`${TOXI}/proxies/db`, JSON.stringify({ enabled: false }));
  sleep(T.cut - T.slow);
  console.log(`${new Date().toISOString()} DB back`);
  clearToxics('db');
  // Time until a player gets 200 again.
  const t0 = Date.now();
  let back = false;
  while (!back && Date.now() - t0 < 60000) { back = ok(api('GET', '/hub/hud', null, { token: d.players[0].token })); if (!back) sleep(0.5); }
  verify('RES-02', 'answers 200 again within 60 s after the DB returns', back, { sec: (Date.now() - t0) / 1000 });
  console.log(`recovered after ${((Date.now() - t0) / 1000).toFixed(1)} s`);
}

export function teardown() { clearToxics('db'); }

export function handleSummary(x) {
  const lines = [];
  for (const [k, v] of Object.entries(x.metrics)) {
    if (k.startsWith('phase_status{') && v.values.count > 0) lines.push(`status\t${k}\t${v.values.count}`);
    if (k.startsWith('phase_ms{')) lines.push(`latency\t${k}\tp50=${Math.round(v.values['p(50)'])}\tp95=${Math.round(v.values['p(95)'])}\tmax=${Math.round(v.values.max)}`);
  }
  for (const [k, v] of Object.entries(x.metrics)) if (v.thresholds) for (const [t, r] of Object.entries(v.thresholds)) if (!t.includes('>=0')) lines.push(`${r.ok ? 'PASS' : 'FAIL'}\tRES-02 ${k} ${t}`);
  const t = caseSummary(x) + lines.join('\n') + '\n';
  return { stdout: t, [`${__ENV.OUT || '.'}/cases.txt`]: t, [`${__ENV.OUT || '.'}/summary.json`]: JSON.stringify(Object.assign({}, x, { setup_data: undefined })) };
}
