// Shared helpers for the QA k6 suites (qa-test-plan 9, TW-02). Runs inside the stage network (tools/qa/run.sh):
//   BASE   player traffic, through Toxiproxy edge_http  (default http://toxiproxy:28089)
//   DIRECT the same Caddy entry without the proxy        (default http://caddy:8088)
//   TOXI   Toxiproxy API                                  (default http://toxiproxy:8474)
// Accounts are made by the real onboarding (the staging dev API is off) and money comes from the operator grant API.
// Every request has the client's 8 s timeout, so N4/N6 reproduce "the client gave up, the server did it".
import http from 'k6/http';
import { check, sleep } from 'k6';
import { Counter } from 'k6/metrics';

export const BASE = __ENV.BASE || 'http://toxiproxy:28089';
export const DIRECT = __ENV.DIRECT || 'http://caddy:8088';
export const TOXI = __ENV.TOXI || 'http://toxiproxy:8474';
export const ADMIN_PASSWORD = __ENV.ADMIN_PASSWORD || 'stage-admin-1234';
export const server5xx = new Counter('server_5xx');

/** One API call. Returns { status, body (parsed or {}), code (error code or ''), ms }. */
export function api(method, path, body, opt = {}) {
  const headers = { 'Content-Type': 'application/json' };
  if (opt.token) headers.Authorization = `Bearer ${opt.token}`;
  const url = (opt.base || BASE) + (path.startsWith('/admin/') ? path : '/api/v1' + path);
  const params = { headers, timeout: opt.timeout || '8s', tags: Object.assign({ name: opt.name || path.replace(/\d+/g, '{id}') }, opt.tags || {}) };
  const payload = body === undefined || body === null ? null : (typeof body === 'string' ? body : JSON.stringify(body));
  const res = http.request(method, url, payload, params);
  let parsed = {};
  try { parsed = res.body ? JSON.parse(res.body) : {}; } catch (e) { parsed = {}; }
  // 503 with a game code (MAINTENANCE, FEATURE_LOCKED, AI_UNAVAILABLE ...) is an answer, not a server failure.
  if (res.status >= 500 && !(res.status === 503 && parsed.code && parsed.code !== 'SERVICE_UNAVAILABLE'))
    server5xx.add(1, { path: params.tags.name, status: String(res.status) });
  return { status: res.status, body: parsed, code: parsed.code || '', ms: res.timings.duration, raw: res };
}

export const ok = (r) => r.status >= 200 && r.status < 300;

/** check() with a case id in its name, so the summary lists each case. Logs the detail of a failure. */
export function verify(caseId, what, cond, detail) {
  const passed = check(null, { [`${caseId} ${what}`]: () => !!cond });
  if (!passed) console.warn(`FAIL ${caseId} ${what}${detail !== undefined ? ' :: ' + JSON.stringify(detail).slice(0, 400) : ''}`);
  return passed;
}

export function rid(n = 8) {
  const a = 'abcdefghijklmnopqrstuvwxyz0123456789';
  let s = '';
  for (let i = 0; i < n; i++) s += a[Math.floor(Math.random() * a.length)];
  return s;
}

export function uuid() {
  const h = () => Math.floor(Math.random() * 16).toString(16);
  let s = '';
  for (let i = 0; i < 32; i++) s += h();
  return `${s.slice(0, 8)}-${s.slice(8, 12)}-4${s.slice(13, 16)}-a${s.slice(17, 20)}-${s.slice(20, 32)}`;
}

/** New guest with an agency and the free first artist (UF-01 without its checks). */
export function onboard(opt = {}) {
  const g = api('POST', '/auth/guest', null, { base: opt.base, tags: { step: 'setup' } });
  if (!ok(g)) return null;
  const p = { userId: g.body.userId, token: g.body.accessToken, guestKey: g.body.guestKey };
  // digits only: the ban filter ignores digits, so random letters can't spell a banned word (NAME_BANNED)
  const name = 'Q' + String(Math.floor(Math.random() * 1e10)).padStart(10, '0');
  const a = api('POST', '/agency', { name }, { token: p.token, base: opt.base, tags: { step: 'setup' } });
  if (!ok(a)) { console.warn(`onboard agency ${a.status} ${a.code}`); return null; }
  p.agencyId = a.body.agencyId; p.name = name;
  if (opt.artist !== false) {
    api('POST', '/tutorial/open', null, { token: p.token, base: opt.base, tags: { step: 'setup' } });
    api('POST', '/artists/first-recruit/open', null, { token: p.token, base: opt.base, tags: { step: 'setup' } });
    const c = api('POST', '/artists/first-recruit/confirm', { rollNumber: 1 }, { token: p.token, base: opt.base, tags: { step: 'setup' } });
    if (!ok(c)) console.warn(`onboard confirm ${c.status} ${c.code}`);
  }
  return p;
}

/** Fresh session for an existing guest (UF-02). */
export function relogin(guestKey, opt = {}) {
  const s = api('POST', '/auth/guest/session', { guestKey }, { base: opt.base, tags: { step: opt.step || 'setup' } });
  return ok(s) ? s.body.accessToken : null;
}

let adminToken = null;
export function admin() {
  if (adminToken) return adminToken;
  const r = api('POST', '/admin/api/auth/login', { loginId: 'admin', password: ADMIN_PASSWORD }, { base: DIRECT, tags: { step: 'setup' } });
  if (!ok(r)) throw new Error(`admin login ${r.status} ${r.code}`);
  adminToken = r.body.accessToken;
  return adminToken;
}

export function adminApi(method, path, body) {
  return api(method, '/admin/api' + path, body, { token: admin(), base: DIRECT, tags: { step: 'admin' } });
}

/** Operator grant. It arrives as a mail (FR-007), so the player claims everything in the box right after. */
export function grant(p, amount, reason = 'QA 시험 재화') {
  const g = adminApi('POST', `/users/${p.userId}/grant`, { amount, reason });
  if (!ok(g)) { console.warn(`grant ${g.status} ${g.code}`); return g; }
  until(() => api('GET', '/mail', null, { token: p.token, tags: { step: 'setup' } }).body.unclaimedCount > 0, 20, 1);
  api('POST', '/mail/claim-all', null, { token: p.token, tags: { step: 'setup' } });
  return g;
}

/** Balance from the HUD. */
export function balance(p) {
  const h = api('GET', '/hub/hud', null, { token: p.token, tags: { step: 'probe' } });
  return ok(h) ? h.body.balance : null;
}

// ---- Toxiproxy (qa-test-plan 6.3). Profiles act on edge_http unless another proxy is named. ----
const PROFILES = {
  N0: [],
  N1: [{ type: 'latency', attributes: { latency: 60, jitter: 20 } }],
  N2: [{ type: 'latency', attributes: { latency: 300, jitter: 100 } }, { type: 'bandwidth', attributes: { rate: 128 } }],
  N3: [{ type: 'reset_peer', toxicity: 0.05, attributes: { timeout: 0 } }],
  N4: [{ type: 'latency', attributes: { latency: 10000, jitter: 0 } }],
  N5: 'cut',
  N6: [{ type: 'limit_data', attributes: { bytes: 0 } }],
};

export function net(profile, proxy = 'edge_http') {
  const p = http.get(`${TOXI}/proxies/${proxy}`, { tags: { step: 'toxi' } });
  for (const t of (p.json('toxics') || [])) http.del(`${TOXI}/proxies/${proxy}/toxics/${t.name}`, null, { tags: { step: 'toxi' } });
  const wanted = PROFILES[profile];
  const enabled = wanted !== 'cut';
  http.post(`${TOXI}/proxies/${proxy}`, JSON.stringify({ enabled }), { tags: { step: 'toxi' } });
  if (!enabled) return;
  wanted.forEach((t, i) => http.post(`${TOXI}/proxies/${proxy}/toxics`, JSON.stringify({
    name: `${t.type}${i}`, type: t.type, stream: 'downstream', toxicity: t.toxicity === undefined ? 1 : t.toxicity,
    attributes: t.attributes }), { tags: { step: 'toxi' } }));
}

export function toxic(proxy, body) {
  return http.post(`${TOXI}/proxies/${proxy}/toxics`, JSON.stringify(body), { tags: { step: 'toxi' } });
}

export function clearToxics(proxy) {
  const p = http.get(`${TOXI}/proxies/${proxy}`, { tags: { step: 'toxi' } });
  for (const t of (p.json('toxics') || [])) http.del(`${TOXI}/proxies/${proxy}/toxics/${t.name}`, null, { tags: { step: 'toxi' } });
  http.post(`${TOXI}/proxies/${proxy}`, JSON.stringify({ enabled: true }), { tags: { step: 'toxi' } });
}

export function wait(seconds) { sleep(seconds); }

/** Polls fn() every `every` seconds until it returns truthy or `limit` seconds pass. Returns the last value. */
export function until(fn, limit = 90, every = 2) {
  const end = Date.now() + limit * 1000;
  let v = fn();
  while (!v && Date.now() < end) { sleep(every); v = fn(); }
  return v;
}

/** Text summary: one line per check name (case id first) with passes and fails, then the key metrics. */
export function caseSummary(data) {
  const lines = [];
  const walk = (g) => {
    for (const c of (g.checks || [])) lines.push(`${c.fails === 0 ? 'PASS' : 'FAIL'}\t${c.name}\t${c.passes}/${c.passes + c.fails}`);
    for (const sub of (g.groups || [])) walk(sub);
  };
  walk(data.root_group);
  const m = data.metrics;
  const v = (k, f) => (m[k] && m[k].values && m[k].values[f] !== undefined ? m[k].values[f] : '-');
  lines.push(`metric\thttp_reqs\t${v('http_reqs', 'count')}`);
  lines.push(`metric\thttp_req_failed\t${v('http_req_failed', 'rate')}`);
  lines.push(`metric\tserver_5xx\t${v('server_5xx', 'count')}`);
  for (const k of Object.keys(m).filter((k) => k.startsWith('http_req_duration{'))) {
    lines.push(`metric\t${k}\tp95=${v(k, 'p(95)')}\tmax=${v(k, 'max')}`);
  }
  return lines.join('\n') + '\n';
}
