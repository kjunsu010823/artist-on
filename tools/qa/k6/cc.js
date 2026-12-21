// Concurrency suites (qa-test-plan 9.3). SCENARIO selects one:
//   mix      CC-01/CC-02: VUS players mixed by persona (8.2) for DURATION. SLO on step:play: p95 < 200 ms, failures < 0.5 %
//            (a failure is a 5xx or no answer; 4xx are game answers such as BID_CHANGED). Needs an open auction round.
//   same     CC-04: one account, three sessions, the same actions at the same instant (needs an open round, LVL_KEY)
//   tap      CC-05: the same request ten times within 100 ms (http.batch) for mail, release, first/paid recruit, bid
//   campaign CC-06: an operator mails 50 players while they claim-all in a loop
//   login    CC-07: 100 players open a session and the HUD in the same second
//   maint    CC-08: 30 players play while maintenance goes on for 60 s and off again
import http from 'k6/http';
import { sleep } from 'k6';
import exec from 'k6/execution';
import { api, ok, verify, onboard, relogin, grant, adminApi, balance, until, caseSummary, server5xx, BASE } from './lib.js';

http.setResponseCallback(http.expectedStatuses({ min: 200, max: 499 }));
const SCENARIO = __ENV.SCENARIO || 'mix';
const VUS = parseInt(__ENV.VUS || '30');
const DURATION = __ENV.DURATION || '10m';

const scenarios = {
  mix: { mix: { executor: 'constant-vus', vus: VUS, duration: DURATION, exec: 'mix', gracefulStop: '20s' } },
  same: { same: { executor: 'per-vu-iterations', vus: 3, iterations: 1, exec: 'same', maxDuration: '3m' } },
  tap: { tap: { executor: 'shared-iterations', vus: 1, iterations: 1, exec: 'tap', maxDuration: '5m' } },
  campaign: { campaign: { executor: 'per-vu-iterations', vus: 51, iterations: 1, exec: 'campaign', maxDuration: '3m' } },
  login: { login: { executor: 'per-vu-iterations', vus: 100, iterations: 1, exec: 'login', maxDuration: '2m' } },
  maint: { play: { executor: 'constant-vus', vus: 30, duration: '150s', exec: 'mix' },
           switch: { executor: 'shared-iterations', vus: 1, iterations: 1, exec: 'maintSwitch', startTime: '30s', maxDuration: '3m' } },
}[SCENARIO];

const thresholds = { server_5xx: ['count<1'] };
if (SCENARIO === 'mix') {
  thresholds['http_req_duration{step:play}'] = ['p(95)<200'];
  thresholds['http_req_failed{step:play}'] = ['rate<0.005'];
}
export const options = { scenarios, thresholds, setupTimeout: '600s', teardownTimeout: '120s',
  summaryTrendStats: ['avg', 'p(50)', 'p(95)', 'p(99)', 'max'] };

const play = (p, method, path, body, name) => api(method, path, body, { token: p.token, tags: { step: 'play' }, name });

// ---------- setup ----------
export function setup() {
  if (SCENARIO === 'same') return prepareSame();
  const t0 = Date.now();
  const n = { mix: VUS, maint: 30, tap: 0, campaign: 50, login: 100 }[SCENARIO];
  const players = [];
  for (let i = 0; i < n; i++) {
    const p = onboard();
    if (!p) continue;
    if (SCENARIO === 'mix' || SCENARIO === 'maint') grant(p, 5000);
    players.push(p);
  }
  console.log(`setup ${players.length} players in ${((Date.now() - t0) / 1000).toFixed(0)} s`);
  return { players };
}

// ---------- CC-01 / CC-02: mixed personas ----------
// VU % 20: 0-1 new, 2-10 idle, 11-14 production, 15-17 auction, 18-19 tidy (10/45/20/15/10 %).
function persona(vu) { const k = vu % 20; return k < 2 ? 'new' : k < 11 ? 'idle' : k < 15 ? 'prod' : k < 18 ? 'auction' : 'tidy'; }
const think = (a, b) => sleep(a + Math.random() * (b - a));

export function mix(d) {
  const kind = persona(exec.vu.idInTest);
  let p = d.players[(exec.vu.idInTest - 1) % d.players.length];
  if (kind === 'new') {
    const fresh = onboard({});
    if (fresh) p = fresh;
  }
  if (kind === 'idle') {
    // players.js cycle: notifications x3, HUD, room, auction x1.5 per 15 s
    for (const path of ['/notifications?limit=30', '/hub/hud', '/notifications?limit=30', '/trainings', '/auctions', '/notifications?limit=30']) {
      play(p, 'GET', path);
      sleep((15 / 6.5) * (0.8 + Math.random() * 0.4));
    }
    return;
  }
  if (kind === 'prod' || kind === 'new') {
    const board = play(p, 'GET', '/productions/board');
    if (!ok(board)) { think(3, 8); return; }
    if (board.body.hasCurrent) {
      const cur = play(p, 'GET', '/productions/current');
      if (ok(cur) && cur.body.secondsLeft <= 0) play(p, 'POST', `/productions/${cur.body.id}/release`, null, '/productions/{id}/release');
    } else {
      const g = board.body.genres[0];
      const free = board.body.artists.filter((a) => a.status === 'IDLE');
      const slots = [];
      for (const s of g.sessions) { const a = free.find((x) => !slots.some((y) => y.artistId === x.id)); if (a) slots.push({ sessionId: s.id, artistId: a.id }); }
      if (slots.length) play(p, 'POST', '/productions', { genreId: g.id, slots });
    }
    play(p, 'GET', '/facilities');
    think(3, 8);
    return;
  }
  if (kind === 'auction') {
    const h = play(p, 'GET', '/auctions');
    if (ok(h) && h.body.status === 'OPEN' && !h.body.lots.some((l) => l.mine && !l.outbid)) {
      const lots = h.body.lots.filter((l) => !l.blockedReason && l.minimumBid > 0 && l.minimumBid <= h.body.currency);
      if (lots.length) { const l = lots[Math.floor(Math.random() * lots.length)];
        play(p, 'POST', '/auctions/bids', { roundId: h.body.roundId, lotId: l.id, expectedVersion: l.version, amount: l.minimumBid }, '/auctions/bids'); }
    }
    if (ok(h) && h.body.refunds && h.body.refunds.length)
      play(p, 'POST', `/auctions/refunds/${h.body.refunds[0].mailId}/claim`, null, '/auctions/refunds/{id}/claim');
    think(2, 6);
    return;
  }
  // tidy
  const m = play(p, 'GET', '/mail');
  if (ok(m) && m.body.unclaimedCount) play(p, 'POST', '/mail/claim-all');
  play(p, 'GET', '/settings');
  play(p, 'PUT', '/settings', { sfxVolume: Math.floor(Math.random() * 100), bgmVolume: 50 });
  play(p, 'POST', '/notifications/read-all');
  think(5, 10);
}

// ---------- CC-04: one account, three sessions ----------
// setup (SCENARIO=same) prepares the LVL_KEY agency: a finished production, three mails of 50, an office it can
// upgrade and an open lot. Three sessions then do claim-all, release, office upgrade and a bid at the same instant.
function prepareSame() {
  const key = __ENV.LVL_KEY;
  const s = api('POST', '/auth/guest/session', { guestKey: key });
  const p = { token: s.body.accessToken, userId: s.body.userId, guestKey: key };
  api('POST', '/tutorial/open', null, { token: p.token });
  api('POST', '/artists/first-recruit/open', null, { token: p.token });
  api('POST', '/artists/first-recruit/confirm', { rollNumber: 1 }, { token: p.token });
  const b = api('GET', '/productions/board', null, { token: p.token });
  const a = b.body.artists.find((x) => x.status === 'IDLE');
  const st = api('POST', '/productions', { genreId: 1, slots: [{ sessionId: 1, artistId: a.id }] }, { token: p.token });
  until(() => api('GET', '/productions/current', null, { token: p.token }).body.secondsLeft <= 0, 100, 2);
  const agencyId = adminApi('GET', `/users/${p.userId}`).body.user.agencyId;
  for (let i = 0; i < 3; i++) adminApi('POST', '/ops/campaigns', { kind: 'MAIL', title: 'QA CC-04', body: 'QA', currencyAmount: 50, itemQty: 0, segment: { agencyIds: [agencyId] }, reason: 'QA CC-04' });
  until(() => api('GET', '/mail', null, { token: p.token }).body.unclaimedCount >= 3, 30, 1);
  const office = api('GET', '/facilities', null, { token: p.token }).body.facilities.find((f) => f.type === 'OFFICE');
  const h = api('GET', '/auctions', null, { token: p.token });
  const lot = h.body.status === 'OPEN' ? h.body.lots.find((l) => !l.mine && l.minimumBid > 0) : null;
  return { p, productionId: st.body.productionId, office, roundId: h.body.roundId, lot, b0: balance(p), at: Date.now() + 8000 };
}

export function same(d) {
  const t = relogin(d.p.guestKey);
  const me = { token: t };
  while (Date.now() < d.at) sleep(0.01);
  const res = http.batch([
    ['POST', `${BASE}/api/v1/mail/claim-all`, null],
    ['POST', `${BASE}/api/v1/productions/${d.productionId}/release`, null],
    ['POST', `${BASE}/api/v1/facilities/upgrade`, JSON.stringify({ type: 'OFFICE', expectedLevel: d.office.level, expectedCost: d.office.cost })],
    ...(d.lot ? [['POST', `${BASE}/api/v1/auctions/bids`, JSON.stringify({ roundId: d.roundId, lotId: d.lot.id, expectedVersion: d.lot.version, amount: d.lot.minimumBid })]] : []),
  ].map(([m, u, b]) => ({ method: m, url: u, body: b, params: { headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${t}` }, timeout: '8s' } })));
  console.log(`session ${exec.vu.idInTest}: ${res.map((r) => r.status + (r.status >= 400 ? ':' + (r.json('code') || '') : '')).join(' ')}`);
  for (const r of res) if (r.status >= 500) server5xx.add(1);
}

export function teardown(d) {
  if (SCENARIO !== 'same') return;
  sleep(2);
  const p = { token: relogin(d.p.guestKey) };
  const rel = api('GET', '/productions/releases', null, { token: p.token }).body.items; // the level account has only this release
  const office = api('GET', '/facilities', null, { token: p.token }).body.facilities.find((f) => f.type === 'OFFICE');
  const h = api('GET', '/auctions', null, { token: p.token });
  const myLot = d.lot ? h.body.lots.find((l) => l.id === d.lot.id) : null;
  const revenue = rel.length ? rel[0].revenue : 0;
  const held = myLot && myLot.mine ? myLot.currentPrice : 0;
  const expected = d.b0 + 150 + revenue - d.office.cost - held;
  verify('CC-04', 'released once', rel.length === 1, rel);
  verify('CC-04', 'office upgraded once', office.level === d.office.level + 1, office);
  verify('CC-04', 'bid placed once at the minimum', !d.lot || (myLot.mine && myLot.currentPrice === d.lot.minimumBid), myLot);
  verify('CC-04', 'balance = start + 3 mails + revenue - office - bid', balance(p) === expected, { b0: d.b0, revenue, office: d.office.cost, held, expected, now: balance(p) });
}

// ---------- CC-05: double tap ----------
function burst(p, method, path, body, n = 10) {
  const req = { method, url: `${BASE}/api/v1${path}`, body: body ? JSON.stringify(body) : null,
    params: { headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${p.token}` }, timeout: '8s', tags: { name: path.replace(/\d+/g, '{id}') } } };
  const res = http.batch(Array.from({ length: n }, () => req));
  for (const r of res) if (r.status >= 500) server5xx.add(1);
  return res.map((r) => r.status);
}

export function tap() {
  // 1) mail claim
  const p = onboard();
  adminApi('POST', '/ops/campaigns', { kind: 'MAIL', title: 'QA 연타', body: 'QA', currencyAmount: 100, itemQty: 0, segment: { agencyIds: [p.agencyId] }, reason: 'QA' });
  const box = until(() => { const m = api('GET', '/mail', null, { token: p.token }); return m.body.unclaimedCount ? m : null; }, 30, 1);
  const mail = box.body.mails.find((m) => !m.claimed);
  let b0 = balance(p);
  let st = burst(p, 'POST', `/mail/${mail.mailId}/claim`);
  verify('CC-05', 'mail claim x10: paid once', balance(p) === b0 + 100 && st.filter((s) => s === 200).length >= 1, { st, b0, now: balance(p) });
  b0 = balance(p);
  st = burst(p, 'POST', '/mail/claim-all');
  verify('CC-05', 'claim-all x10 with nothing left: no change', balance(p) === b0, { st });
  // 2) release
  const board = api('GET', '/productions/board', null, { token: p.token });
  const a = board.body.artists[0];
  const prod = api('POST', '/productions', { genreId: 1, slots: [{ sessionId: 1, artistId: a.id }] }, { token: p.token });
  until(() => api('GET', '/productions/current', null, { token: p.token }).body.secondsLeft <= 0, 40, 1);
  b0 = balance(p);
  st = burst(p, 'POST', `/productions/${prod.body.productionId}/release`);
  const rel = api('GET', '/productions/releases', null, { token: p.token }).body.items;
  verify('CC-05', 'release x10: one release, revenue once', st.filter((s) => s === 200).length === 1 && rel.length === 1 && balance(p) === b0 + rel[0].revenue, { st, rel: rel.length, b0, now: balance(p) });
  // 3) first recruit confirm on a new agency
  const q = onboard({ artist: false });
  api('POST', '/tutorial/open', null, { token: q.token });
  api('POST', '/artists/first-recruit/open', null, { token: q.token });
  st = burst(q, 'POST', '/artists/first-recruit/confirm', { rollNumber: 1 });
  const hud = api('GET', '/hub/hud', null, { token: q.token });
  verify('CC-05', 'first recruit confirm x10: one artist', hud.body.artistCount === 1, { st, artists: hud.body.artistCount });
  // 4) paid recruit confirm
  grant(q, 2000);
  const rb = api('POST', '/artists/recruit/open', null, { token: q.token });
  const c = rb.body.items.find((i) => !i.recruited && i.requiredLevel <= rb.body.agencyLevel);
  b0 = balance(q);
  st = burst(q, 'POST', '/artists/recruit/confirm', { candidateId: c.id, expectedCost: c.cost });
  const hud2 = api('GET', '/hub/hud', null, { token: q.token });
  verify('CC-05', 'paid recruit x10: one hire, cost once', hud2.body.artistCount === 2 && balance(q) === b0 - c.cost, { st, artists: hud2.body.artistCount, b0, now: balance(q) });
  // 5) bid (needs an open round)
  const h = api('GET', '/auctions', null, { token: q.token });
  if (h.body.status === 'OPEN') {
    const lot = h.body.lots.find((l) => !l.blockedReason && l.minimumBid > 0 && !l.mine) || h.body.lots[0];
    grant(q, lot.minimumBid + 100);
    b0 = balance(q);
    st = burst(q, 'POST', '/auctions/bids', { roundId: h.body.roundId, lotId: lot.id, expectedVersion: lot.version, amount: lot.minimumBid });
    verify('CC-05', 'bid x10: held once', balance(q) === b0 - lot.minimumBid && st.filter((s) => s === 200).length === 1, { st, b0, now: balance(q), min: lot.minimumBid });
  } else console.warn('CC-05 bid skipped: no open round');
}

// ---------- CC-06: campaign while claiming ----------
export function campaign(d) {
  const vu = exec.vu.idInTest;
  if (vu === 51) {
    sleep(5);
    const ids = d.players.map((p) => p.agencyId);
    const r = adminApi('POST', '/ops/campaigns', { kind: 'MAIL', title: 'QA 일괄', body: 'QA', currencyAmount: 77, itemQty: 0, segment: { agencyIds: ids }, reason: 'QA CC-06' });
    verify('CC-06', 'campaign to 50 accepted', ok(r), { status: r.status, code: r.code });
    return;
  }
  const p = d.players[vu - 1];
  const b0 = balance(p);
  const end = Date.now() + 40000;
  while (Date.now() < end) { api('POST', '/mail/claim-all', null, { token: p.token }); sleep(0.3 + Math.random() * 0.4); }
  const m = api('GET', '/mail', null, { token: p.token });
  const qa = m.body.mails.filter((x) => x.title === 'QA 일괄');
  verify('CC-06', 'one campaign mail each, claimed, paid 77 once', qa.length === 1 && qa[0].claimed && balance(p) === b0 + 77, { mails: qa.length, b0, now: balance(p) });
}

// ---------- CC-07: login rush ----------
export function login(d) {
  const p = d.players[exec.vu.idInTest - 1];
  // Everyone waits for the same whole second.
  const at = Math.ceil((Date.now() + 3000) / 1000) * 1000;
  while (Date.now() < at) sleep(0.01);
  const s = api('POST', '/auth/guest/session', { guestKey: p.guestKey }, { tags: { step: 'rush' } });
  const h = ok(s) ? api('GET', '/hub/hud', null, { token: s.body.accessToken, tags: { step: 'rush' } }) : s;
  verify('CC-07', 'session + HUD in the rush', ok(s) && ok(h), { s: s.status, h: h.status });
}

// ---------- CC-08: maintenance under load ----------
export function maintSwitch(d) {
  const p = d.players[0];
  const on = adminApi('PUT', '/ops/control/maintenance', { enabled: true, message: 'QA 부하 중 점검', allowUserIds: [] });
  const t0 = Date.now();
  const m = until(() => api('GET', '/hub/hud', null, { token: p.token }).code === 'MAINTENANCE', 15, 0.25);
  verify('CC-08', 'maintenance within 5 s under load', ok(on) && m && (Date.now() - t0) / 1000 <= 5.5, { sec: (Date.now() - t0) / 1000 });
  sleep(60);
  const off = adminApi('PUT', '/ops/control/maintenance', { enabled: false, message: '', allowUserIds: [] });
  const t1 = Date.now();
  const n = until(() => ok(api('GET', '/hub/hud', null, { token: p.token })), 15, 0.25);
  verify('CC-08', 'normal within 5 s after maintenance', ok(off) && n && (Date.now() - t1) / 1000 <= 5.5, { sec: (Date.now() - t1) / 1000 });
}

export function handleSummary(x) {
  const t = caseSummary(x);
  return { stdout: t, [`${__ENV.OUT || '.'}/cases.txt`]: t, [`${__ENV.OUT || '.'}/summary.json`]: JSON.stringify(Object.assign({}, x, { setup_data: undefined })) };
}
