// Local dummy accounts only. The private Docker network has no external routes.
import http from 'k6/http';
import exec from 'k6/execution';
import { check, sleep } from 'k6';
import { SharedArray } from 'k6/data';
import { Counter, Rate, Trend } from 'k6/metrics';

const origin = 'http://api:8080';
if (__ENV.K6_HTTP_DEBUG) throw new Error('Disable HTTP debugging to protect local credentials.');

if (!['500', '1000', '1500', '2000', '3000'].includes(__ENV.VUS)) {
  throw new Error('VUS must be 500, 1000, 1500, 2000 or 3000.');
}

const vus = Number(__ENV.VUS);
const rounds = 12;
const wait = 1;
const only200 = http.expectedStatuses(200);

const guests = new SharedArray('local seeded agencies', () => {
  let rows;
  try { rows = JSON.parse(open('./guests.json')); }
  catch (_) { throw new Error('A valid local guests.json is required.'); }
  if (!Array.isArray(rows) || rows.length < vus) throw new Error('Insufficient local guests.');
  const users = new Set(), agencies = new Set(), keys = new Set();
  // All seeded accounts already own an agency, including those awaiting their first recruit.
  return rows.slice(0, vus).map(row => {
    if (!row || !Number.isSafeInteger(row.userId) || row.userId < 1 ||
        !Number.isSafeInteger(row.agencyId) || row.agencyId < 1 ||
        typeof row.guestKey !== 'string' || !/^[A-Za-z0-9_-]{43}$/.test(row.guestKey) ||
        users.has(row.userId) || agencies.has(row.agencyId) || keys.has(row.guestKey)) {
      throw new Error('Each VU requires a distinct, valid local guest and agency.');
    }
    users.add(row.userId);
    agencies.add(row.agencyId);
    keys.add(row.guestKey);
    return { uid: row.userId, key: row.guestKey };
  });
});

export const options = {
  scenarios: {
    // Start all VUs together. Each executes a single login followed by its own sequential HUD loop.
    baseline: { executor: 'per-vu-iterations', vus, iterations: 1, maxDuration: '15m' },
  },
  maxRedirects: 0,
  summaryTrendStats: ['avg', 'min', 'med', 'p(90)', 'p(95)', 'p(99)', 'max', 'count'],
  thresholds: {
    checks: ['rate==1'],
    tcp_refused: ['count==0'],
    http_req_failed: ['rate==0'],
    guest_session_reqs: ['count==' + vus],
    hud_reqs: ['count==' + (vus * rounds)],
    guest_session_failed: ['rate==0'],
    hud_failed: ['rate==0'],
  },
};

function metrics(name) {
  return {
    requests: new Counter(name + '_reqs'),
    failed: new Rate(name + '_failed'),
    successTime: new Trend(name + '_ms', true),
    network: new Counter(name + '_transport_errors'),
    client: new Counter(name + '_4xx'),
    server: new Counter(name + '_5xx'),
    other: new Counter(name + '_other_status'),
    invalid: new Counter(name + '_invalid_200'),
  };
}
const tcpDial = new Trend('login_tcp_ms', true);
const totalLogin = new Trend('login_total_ms', true);
const refused = new Counter('tcp_refused');
const login = metrics('guest_session');
const hud = metrics('hud');
const firstHud = new Trend('hud_first_ms', true);
const lateHud = new Trend('hud_tail_ms', true);
const skipped = new Counter('hud_skipped');
const nonnegative = n => Number.isSafeInteger(n) && n >= 0;

function record(m, res, validations, tags) {
  refused.add(!res.status && /actively refused|connection refused/i.test(res.error || '') ? 1 : 0);
  let data = null;
  if (res.status === 200) {
    try { data = res.json(); } catch (_) { /* Count invalid JSON without printing the response. */ }
  }
  const valid = check(data, validations, tags);
  const labels = { endpoint: tags.endpoint, status: String(res.status) };
  m.requests.add(1, labels);
  m.failed.add(!valid, labels);
  if (valid) {
    m.successTime.add(res.timings.duration, labels);
    return data;
  }
  const kind = !res.status ? 'network' : res.status === 200 ? 'invalid' :
    res.status >= 500 && res.status < 600 ? 'server' :
    res.status >= 400 && res.status < 500 ? 'client' : 'other';
  m[kind].add(1, labels);
  return null;
}

export default function () {
  const guest = guests[exec.vu.idInTest - 1];
  if (!guest) exec.test.abort('Unexpected VU ID. Use only the configured local scenario.');
  const loginTags = { endpoint: 'guest_session' };
  const t0 = Date.now();
  const response = http.post(origin + '/api/v1/auth/guest/session', JSON.stringify({ guestKey: guest.key }), {
    headers: { 'Content-Type': 'application/json', 'X-App': 'load/v' + vus },
    tags: loginTags, responseCallback: only200, timeout: '10s', redirects: 0,
  });
  totalLogin.add(Date.now() - t0);
  tcpDial.add(response.timings.connecting);
  const session = record(login, response, {
    'login: HTTP 200 and expected user': d => !!d && d.userId === guest.uid,
    'login: agency and token': d => !!d && d.hasAgency === true &&
      typeof d.accessToken === 'string' && d.accessToken.trim().length > 0,
  }, loginTags);
  if (!session) {
    // Keep other VUs running and report the missing requests instead of retrying the login.
    skipped.add(rounds);
    return;
  }

  const hudTags = { endpoint: 'hud' };
  const params = {
    headers: { Authorization: 'Bearer ' + session.accessToken, 'X-App': 'load/v' + vus },
    tags: hudTags, responseCallback: only200, timeout: '10s', redirects: 0,
  };
  for (let i = 0; i < rounds; i++) {
    const result = http.get(origin + '/api/v1/hub/hud', params);
    if (result.status === 200 && i === 0) firstHud.add(result.timings.duration);
    if (result.status === 200 && i >= 6) lateHud.add(result.timings.duration);
    record(hud, result, {
      'HUD: HTTP 200 and valid agency': d => !!d && typeof d.agencyName === 'string' &&
        d.agencyName.length > 0 && nonnegative(d.agencyLevel) && d.agencyLevel >= 1,
      'HUD: balance and counts': d => !!d &&
        [d.balance, d.unclaimedMail, d.notifications, d.artistCount, d.artistCapacity].every(nonnegative),
      'HUD: activities array': d => !!d && Array.isArray(d.activities),
    }, hudTags);
    if (i + 1 < rounds && wait > 0) sleep(wait);
  }
}
