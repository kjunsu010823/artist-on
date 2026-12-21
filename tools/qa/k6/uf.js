// UF regression (qa-test-plan 9.2): one player per flow, checks on status, error code and money in the body.
//   SCOPE=smoke  only UF-01 -> UF-03 (SMK-03)
//   LVL_KEY      guest key of an agency at level 3 (tools/qa/prep.sh level 3), for the facility upgrades in UF-05
// UF-07 (auction) and UF-11 (ARTIST ON limits through Caddy) have their own suites: auction.js, uf11.sh.
import { api, ok, verify, onboard, relogin, grant, adminApi, balance, rid, until, caseSummary, BASE } from './lib.js';
import { sleep } from 'k6';

export const options = { vus: 1, iterations: 1, setupTimeout: '60s',
  thresholds: { checks: ['rate>=0'] } };

const is = (r, status, code) => r.status === status && (code === undefined || r.code === code);
function expectCode(id, what, r, status, code) {
  return verify(id, what, is(r, status, code), { status: r.status, code: r.code });
}

function uf01() {
  const g = api('POST', '/auth/guest');
  verify('UF-01', 'guest created', g.status === 201 && g.body.guestKey && g.body.hasAgency === false, g.body);
  const p = { userId: g.body.userId, token: g.body.accessToken, guestKey: g.body.guestKey };
  const name = 'U' + rid(9);
  const nc = api('GET', `/agency/name-check?name=${name}`, null, { token: p.token });
  verify('UF-01', 'name available', ok(nc) && nc.body.available === true, nc.body);
  const a = api('POST', '/agency', { name }, { token: p.token });
  verify('UF-01', 'agency created with 600', ok(a) && a.body.currency === 600, a.body);
  p.agencyId = a.body.agencyId;
  expectCode('UF-01', 'second agency refused', api('POST', '/agency', { name: 'U' + rid(9) }, { token: p.token }), 409, 'AGENCY_EXISTS');
  verify('UF-01', 'tutorial open', ok(api('POST', '/tutorial/open', null, { token: p.token })));
  let offer = api('POST', '/artists/first-recruit/open', null, { token: p.token });
  verify('UF-01', 'first offer', ok(offer) && offer.body.rolls.length === 1, offer.body);
  const again = api('POST', '/artists/first-recruit/open', null, { token: p.token });
  verify('UF-01', 'reopen keeps the roll', ok(again) && again.body.rolls.length === 1, again.body);
  expectCode('UF-01', 'stale roll count', api('POST', '/artists/first-recruit/reroll', { expectedRollCount: 0 }, { token: p.token }), 409, 'STALE_ROLL_COUNT');
  let rolls = 1;
  while (offer.body.remainingRerolls > 0 && rolls < 10) {
    offer = api('POST', '/artists/first-recruit/reroll', { expectedRollCount: rolls }, { token: p.token });
    if (!ok(offer)) break;
    rolls = offer.body.rolls.length;
  }
  verify('UF-01', 'rerolls used up (3)', rolls === 4, { rolls, body: offer.body });
  expectCode('UF-01', 'reroll limit', api('POST', '/artists/first-recruit/reroll', { expectedRollCount: rolls }, { token: p.token }), 409, 'REROLL_LIMIT');
  expectCode('UF-01', 'roll out of range', api('POST', '/artists/first-recruit/confirm', { rollNumber: 9 }, { token: p.token }), 400, 'INVALID_ROLL');
  const c = api('POST', '/artists/first-recruit/confirm', { rollNumber: 2 }, { token: p.token });
  verify('UF-01', 'confirm roll 2', ok(c) && c.body.selectedRollNumber === 2, c.body);
  expectCode('UF-01', 'second confirm refused', api('POST', '/artists/first-recruit/confirm', { rollNumber: 1 }, { token: p.token }), 409, 'ALREADY_RECRUITED');
  const hud = api('GET', '/hub/hud', null, { token: p.token });
  verify('UF-01', 'one artist, balance 600', ok(hud) && hud.body.artistCount === 1 && hud.body.balance === 600, hud.body);
  return p;
}

function uf02(p) {
  const s = api('POST', '/auth/guest/session', { guestKey: p.guestKey });
  verify('UF-02', 'same user, has agency', ok(s) && s.body.userId === p.userId && s.body.hasAgency === true, s.body);
  verify('UF-02', 'token issued', !!s.body.accessToken && s.body.expiresAt);
  p.token = s.body.accessToken;
  verify('UF-02', 'hud', ok(api('GET', '/hub/hud', null, { token: p.token })));
  verify('UF-02', 'notifications', ok(api('GET', '/notifications?limit=30', null, { token: p.token })));
  verify('UF-02', 'mail', ok(api('GET', '/mail', null, { token: p.token })));
  expectCode('UF-02', 'unknown guest key', api('POST', '/auth/guest/session', { guestKey: 'x' + rid(40) }), 401);
}

function artistsOf(p) {
  const t = api('GET', '/trainings', null, { token: p.token });
  return ok(t) ? t.body.artists : [];
}

/** Starts a production in genre 1 with every idle artist on the parts they rank best in. */
function startProduction(p, genreId = 1) {
  const board = api('GET', '/productions/board', null, { token: p.token });
  const genre = board.body.genres.find((g) => g.id === genreId);
  const free = board.body.artists.filter((a) => a.status === 'IDLE');
  const slots = [];
  for (const s of genre.sessions) {
    const a = free.find((x) => !slots.some((y) => y.artistId === x.id));
    if (a) slots.push({ sessionId: s.id, artistId: a.id });
  }
  return { board, res: api('POST', '/productions', { genreId, slots }, { token: p.token }), slots };
}

function waitDone(p, limit = 150) {
  return until(() => {
    const c = api('GET', '/productions/current', null, { token: p.token });
    return ok(c) && c.body.secondsLeft <= 0 ? c : null;
  }, limit, 2);
}

function uf03(p) {
  verify('UF-03', 'genres', ok(api('GET', '/hub/production-genres', null, { token: p.token })));
  verify('UF-03', 'advice', ok(api('GET', '/productions/advice?genreId=1', null, { token: p.token })));
  const before = balance(p);
  const { board, res, slots } = startProduction(p);
  verify('UF-03', 'tutorial board', board.body.tutorial === true, board.body.tutorial);
  verify('UF-03', 'start (201)', res.status === 201 && res.body.productionId > 0, { status: res.status, code: res.code });
  const id = res.body.productionId;
  expectCode('UF-03', 'second start refused', api('POST', '/productions', { genreId: 1, slots }, { token: p.token }), 409, 'PRODUCTION_ACTIVE');
  expectCode('UF-03', 'release before done', api('POST', `/productions/${id}/release`, null, { token: p.token }), 409, 'PRODUCTION_NOT_DONE');
  const cur = api('GET', '/productions/current', null, { token: p.token });
  verify('UF-03', 'current is it', ok(cur) && cur.body.id === id, cur.body);
  const done = waitDone(p, 60);
  verify('UF-03', 'finishes (tutorial 10 s)', !!done);
  const rel = api('POST', `/productions/${id}/release`, null, { token: p.token });
  verify('UF-03', 'release pays revenue', ok(rel) && rel.body.revenue > 0 && rel.body.balance === before - (res.body.current ? res.body.current.cost : 0) + rel.body.revenue, rel.body);
  verify('UF-03', 'tutorial first release 600 -> 780', ok(rel) && before === 600 && rel.body.balance === 780, { before, after: rel.body.balance });
  expectCode('UF-03', 'second release refused', api('POST', `/productions/${id}/release`, null, { token: p.token }), 409, 'ALREADY_RELEASED');
  const hist = api('GET', '/productions/releases', null, { token: p.token });
  verify('UF-03', 'in release history', ok(hist) && hist.body.items.length >= 1, hist.body);
  verify('UF-03', 'balance after = 780 (paid once)', balance(p) === 780);
  // A paid production after the tutorial: cost is taken at the start, revenue once at the release.
  const b2 = balance(p);
  const second = startProduction(p);
  verify('UF-03', 'paid production starts', second.res.status === 201, { status: second.res.status, code: second.res.code });
  const cost = second.res.body.current ? second.res.body.current.cost : 0;
  verify('UF-03', 'cost taken once', balance(p) === b2 - cost, { b2, cost, now: balance(p) });
  if (second.res.status === 201) {
    waitDone(p, 100);
    const r2 = api('POST', `/productions/${second.res.body.productionId}/release`, null, { token: p.token });
    verify('UF-03', 'paid release', ok(r2) && r2.body.balance === b2 - cost + r2.body.revenue, r2.body);
  }
}

function uf04(p) {
  grant(p, 3000);
  let board = api('POST', '/artists/recruit/open', null, { token: p.token });
  verify('UF-04', 'board', ok(board) && board.body.items.length > 0, board.body);
  const b0 = balance(p);
  const ref = api('POST', '/artists/recruit/refresh', { boardId: board.body.boardId, expectedCost: board.body.refreshCost }, { token: p.token });
  verify('UF-04', 'refresh charges its cost once', ok(ref) && balance(p) === b0 - board.body.refreshCost, { status: ref.status, code: ref.code, b0, cost: board.body.refreshCost });
  expectCode('UF-04', 'refresh of an old board', api('POST', '/artists/recruit/refresh', { boardId: board.body.boardId, expectedCost: board.body.refreshCost }, { token: p.token }), 409, 'RECRUIT_BOARD_CHANGED');
  board = ok(ref) ? ref : api('POST', '/artists/recruit/open', null, { token: p.token });
  const pick = (b) => b.body.items.filter((i) => !i.recruited && i.requiredLevel <= b.body.agencyLevel);
  let items = pick(board);
  expectCode('UF-04', 'price changed', api('POST', '/artists/recruit/confirm', { candidateId: items[0].id, expectedCost: items[0].cost + 1 }, { token: p.token }), 409, 'RECRUIT_PRICE_CHANGED');
  const b1 = balance(p);
  const c1 = api('POST', '/artists/recruit/confirm', { candidateId: items[0].id, expectedCost: items[0].cost }, { token: p.token });
  verify('UF-04', 'hire 1 charges cost', ok(c1) && balance(p) === b1 - items[0].cost, { status: c1.status, code: c1.code });
  const b1b = balance(p);
  const re = api('POST', '/artists/recruit/confirm', { candidateId: items[0].id, expectedCost: items[0].cost }, { token: p.token });
  verify('UF-04', 'same candidate again: no second charge', balance(p) === b1b && artistsOf(p).length === 2, { status: re.status, code: re.code });
  // The price of the others follows the roster size, so read the board again after each hire.
  items = pick(api('POST', '/artists/recruit/open', null, { token: p.token }));
  const c2 = api('POST', '/artists/recruit/confirm', { candidateId: items[0].id, expectedCost: items[0].cost }, { token: p.token });
  verify('UF-04', 'hire 2', ok(c2), { status: c2.status, code: c2.code });
  const hud = api('GET', '/hub/hud', null, { token: p.token });
  verify('UF-04', 'roster at capacity 3', hud.body.artistCount === 3 && hud.body.artistCapacity === 3, hud.body);
  items = pick(api('POST', '/artists/recruit/open', null, { token: p.token }));
  const b2 = balance(p);
  expectCode('UF-04', 'capacity full', api('POST', '/artists/recruit/confirm', { candidateId: items[0].id, expectedCost: items[0].cost }, { token: p.token }), 409, 'RECRUIT_CAPACITY_FULL');
  verify('UF-04', 'refused hire costs nothing', balance(p) === b2);
}

function uf05(p) {
  // Training: two seats at practice level 1, so the third artist gets TRAINING_FULL.
  const room = api('GET', '/trainings', null, { token: p.token });
  const idle = room.body.artists.filter((a) => a.status === 'IDLE');
  expectCode('UF-05', 'training price changed', api('POST', '/trainings', { artistId: idle[0].id, sessionId: 1, expectedCost: room.body.cost + 1 }, { token: p.token }), 409, 'TRAINING_PRICE_CHANGED');
  const b0 = balance(p);
  const t1 = api('POST', '/trainings', { artistId: idle[0].id, sessionId: 1, expectedCost: room.body.cost }, { token: p.token });
  verify('UF-05', 'training 1 charges cost', ok(t1) && balance(p) === b0 - room.body.cost, { status: t1.status, code: t1.code });
  expectCode('UF-05', 'same artist twice', api('POST', '/trainings', { artistId: idle[0].id, sessionId: 2, expectedCost: room.body.cost }, { token: p.token }), 409);
  const t2 = api('POST', '/trainings', { artistId: idle[1].id, sessionId: 1, expectedCost: room.body.cost }, { token: p.token });
  verify('UF-05', 'training 2', ok(t2), { status: t2.status, code: t2.code });
  if (idle.length > 2)
    expectCode('UF-05', 'seats full', api('POST', '/trainings', { artistId: idle[2].id, sessionId: 1, expectedCost: room.body.cost }, { token: p.token }), 409, 'TRAINING_FULL');
  const fac = api('GET', '/facilities', null, { token: p.token });
  const office = fac.body.facilities.find((f) => f.type === 'OFFICE');
  expectCode('UF-05', 'office needs level 2', api('POST', '/facilities/upgrade', { type: 'OFFICE', expectedLevel: office.level, expectedCost: office.cost }, { token: p.token }), 409, 'FACILITY_LEVEL_REQUIRED');
  // Trainings finish in 30 s (TW-06); results then show in the room.
  const done = until(() => { const r = api('GET', '/trainings', null, { token: p.token }); return r.body.active.length === 0 ? r : null; }, 90, 3);
  verify('UF-05', 'trainings complete', !!done);

  if (!__ENV.LVL_KEY) { console.warn('UF-05 upgrades skipped: no LVL_KEY'); return; }
  const lv = { token: relogin(__ENV.LVL_KEY) };
  const f1 = api('GET', '/facilities', null, { token: lv.token });
  const off = f1.body.facilities.find((f) => f.type === 'OFFICE');
  expectCode('UF-05', 'facility price changed', api('POST', '/facilities/upgrade', { type: 'OFFICE', expectedLevel: off.level, expectedCost: off.cost + 1 }, { token: lv.token }), 409, 'FACILITY_PRICE_CHANGED');
  expectCode('UF-05', 'facility level changed', api('POST', '/facilities/upgrade', { type: 'OFFICE', expectedLevel: off.level + 1, expectedCost: off.cost }, { token: lv.token }), 409, 'FACILITY_LEVEL_CHANGED');
  const b1 = balance(lv);
  const u1 = api('POST', '/facilities/upgrade', { type: 'OFFICE', expectedLevel: off.level, expectedCost: off.cost }, { token: lv.token });
  verify('UF-05', 'office 1 -> 2 charges cost', ok(u1) && balance(lv) === b1 - off.cost, { status: u1.status, code: u1.code });
  const f2 = api('GET', '/facilities', null, { token: lv.token }).body.facilities.find((f) => f.type === 'OFFICE');
  verify('UF-05', 'office level 2, capacity 4', f2.level === 2 && f2.current.capacity === 4, f2);
  const u2 = api('POST', '/facilities/upgrade', { type: 'OFFICE', expectedLevel: f2.level, expectedCost: f2.cost }, { token: lv.token });
  verify('UF-05', 'office 2 -> 3', ok(u2), { status: u2.status, code: u2.code });
  const f3 = api('GET', '/facilities', null, { token: lv.token }).body.facilities.find((f) => f.type === 'OFFICE');
  expectCode('UF-05', 'max level', api('POST', '/facilities/upgrade', { type: 'OFFICE', expectedLevel: f3.level, expectedCost: f3.cost || 1 }, { token: lv.token }), 409, 'FACILITY_MAX_LEVEL');
}

function uf06(p) {
  const board = api('GET', '/gigs', null, { token: p.token });
  const idle = artistsOf(p).filter((a) => a.status === 'IDLE');
  const g = board.body.gigs.find((x) => x.kind === 'PART_TIME');
  expectCode('UF-06', 'pay changed', api('POST', '/gigs', { artistId: idle[0].id, gigId: g.id, expectedPay: g.pay + 1, expectedMinutes: g.minutes }, { token: p.token }), 409, 'GIG_CHANGED');
  const s = api('POST', '/gigs', { artistId: idle[0].id, gigId: g.id, expectedPay: g.pay, expectedMinutes: g.minutes }, { token: p.token });
  verify('UF-06', 'gig starts', ok(s), { status: s.status, code: s.code });
  expectCode('UF-06', 'busy artist', api('POST', '/gigs', { artistId: idle[0].id, gigId: g.id, expectedPay: g.pay, expectedMinutes: g.minutes }, { token: p.token }), 409, 'ARTIST_BUSY');
  const rankGig = board.body.gigs.find((x) => x.requiredRank >= 2);
  if (rankGig) expectCode('UF-06', 'rank required', api('POST', '/gigs', { artistId: idle[1].id, gigId: rankGig.id, expectedPay: rankGig.pay, expectedMinutes: rankGig.minutes }, { token: p.token }), 409, 'GIG_RANK_REQUIRED');
  // gig minutes are fixed (10 min); tools/qa/ff.sh moves ends_at to now while this suite runs.
  const b0 = balance(p);
  const paid = until(() => { const r = api('GET', '/gigs', null, { token: p.token }); return r.body.active && r.body.active.length === 0 ? r : null; }, 120, 3);
  verify('UF-06', 'gig completes', !!paid);
  verify('UF-06', 'pay added once', balance(p) === b0 + g.pay, { b0, pay: g.pay, now: balance(p) });
}

function campaign(agencyIds, amount, title) {
  return adminApi('POST', '/ops/campaigns', { kind: 'MAIL', title, body: 'QA', currencyAmount: amount, itemQty: 0,
    segment: { agencyIds }, reason: 'QA 시험' });
}

function waitMail(p, n, limit = 60) {
  return until(() => { const m = api('GET', '/mail', null, { token: p.token }); return m.body.unclaimedCount >= n ? m : null; }, limit, 2);
}

function uf08(p) {
  for (const amt of [11, 22, 33]) verify('UF-08', `campaign ${amt} sent`, ok(campaign([p.agencyId], amt, `QA 우편 ${amt}`)));
  const box = waitMail(p, 3);
  verify('UF-08', 'three mails arrive', !!box, box && box.body);
  if (!box) return;
  const mails = box.body.mails.filter((m) => !m.claimed && m.currencyAmount > 0);
  const first = mails[0];
  const b0 = balance(p);
  const c = api('POST', `/mail/${first.mailId}/claim`, null, { token: p.token });
  verify('UF-08', 'claim pays once', ok(c) && balance(p) === b0 + first.currencyAmount, { status: c.status, code: c.code });
  expectCode('UF-08', 'claim again', api('POST', `/mail/${first.mailId}/claim`, null, { token: p.token }), 409, 'MAIL_CLAIMED');
  const rest = mails.slice(1).reduce((s, m) => s + m.currencyAmount, 0);
  const b1 = balance(p);
  const all = api('POST', '/mail/claim-all', null, { token: p.token });
  verify('UF-08', 'claim-all = sum of the rest', ok(all) && balance(p) === b1 + rest, { rest, b1, now: balance(p), body: all.body });
  const again = api('POST', '/mail/claim-all', null, { token: p.token });
  verify('UF-08', 'second claim-all pays nothing', ok(again) && balance(p) === b1 + rest, again.body);
  expectCode('UF-08', 'unknown mail', api('POST', '/mail/99999999/claim', null, { token: p.token }), 404, 'MAIL_NOT_FOUND');
  const n = api('GET', '/notifications?limit=30', null, { token: p.token });
  if (n.body.notifications && n.body.notifications.length) {
    verify('UF-08', 'read one', ok(api('POST', `/notifications/${n.body.notifications[0].notificationId}/read`, null, { token: p.token })));
  }
  verify('UF-08', 'read all', ok(api('POST', '/notifications/read-all', null, { token: p.token })));
  verify('UF-08', 'no unread', api('GET', '/notifications?limit=30', null, { token: p.token }).body.unreadCount === 0);
}

function uf09(p) {
  const put = api('PUT', '/settings', { sfxVolume: 30, bgmVolume: 40 }, { token: p.token });
  const got = api('GET', '/settings', null, { token: p.token });
  verify('UF-09', 'volumes saved', ok(put) && got.body.sfxVolume === 30 && got.body.bgmVolume === 40, got.body);
  const songs = api('GET', '/songs', null, { token: p.token });
  const locked = songs.body.songs.find((s) => !s.unlocked);
  expectCode('UF-09', 'locked song as BGM', api('PUT', '/songs/bgm', { songId: locked.id }, { token: p.token }), 409, 'SONG_LOCKED');
  const open = songs.body.songs.find((s) => s.unlocked);
  if (open) verify('UF-09', 'unlocked song as BGM', ok(api('PUT', '/songs/bgm', { songId: open.id }, { token: p.token })));
  expectCode('UF-09', 'volume out of range', api('PUT', '/settings', { sfxVolume: 101, bgmVolume: 40 }, { token: p.token }), 400);
}

function uf10(p) {
  verify('UF-10', 'suggestions', ok(api('GET', '/ai/suggestions', null, { token: p.token })));
  expectCode('UF-10', 'chat when AI off', api('POST', '/ai/chat', { message: '다음에 뭘 하면 좋을까?' }, { token: p.token }), 503, 'AI_UNAVAILABLE');
  verify('UF-10', 'game still answers', ok(api('GET', '/hub/hud', null, { token: p.token })));
}

function control(path, body) { return adminApi('PUT', '/ops/control' + path, body); }

function uf12(p, q) {
  // Campaign to two agencies: each gets exactly one mail.
  const before = [p, q].map((x) => api('GET', '/mail', null, { token: x.token }).body.mails.length);
  verify('UF-12', 'campaign sent', ok(campaign([p.agencyId, q.agencyId], 7, 'QA 운영 캠페인')));
  sleep(8);
  const after = [p, q].map((x) => api('GET', '/mail', null, { token: x.token }).body.mails.length);
  verify('UF-12', 'one mail each', after[0] - before[0] === 1 && after[1] - before[1] === 1, { before, after });
  // Channel lock: STUDIO blocks a new production, others keep working; both changes show within 5 s.
  verify('UF-12', 'lock STUDIO', ok(control('/channels/STUDIO', { locked: true, message: 'QA 점검' })));
  const t0 = Date.now();
  const locked = until(() => { const r = startProduction(q).res; return r.code === 'FEATURE_LOCKED' ? r : null; }, 10, 0.5);
  const lockSec = (Date.now() - t0) / 1000;
  verify('UF-12', 'FEATURE_LOCKED within 5 s', locked && locked.status === 503 && lockSec <= 5.5, { lockSec });
  verify('UF-12', 'other API still works', ok(api('GET', '/hub/hud', null, { token: q.token })));
  verify('UF-12', 'unlock STUDIO', ok(control('/channels/STUDIO', { locked: false, message: '' })));
  const t1 = Date.now();
  const back = until(() => { const r = startProduction(q).res; return r.status === 201 ? r : null; }, 10, 0.5);
  verify('UF-12', 'works again within 5 s', !!back && (Date.now() - t1) / 1000 <= 5.5, { sec: (Date.now() - t1) / 1000 });
  // Maintenance for everyone, then off.
  verify('UF-12', 'maintenance on', ok(control('/maintenance', { enabled: true, message: 'QA 점검 중', allowUserIds: [] })));
  const t2 = Date.now();
  const m = until(() => { const r = api('GET', '/hub/hud', null, { token: p.token }); return r.code === 'MAINTENANCE' ? r : null; }, 10, 0.5);
  verify('UF-12', 'MAINTENANCE 503 within 5 s', m && m.status === 503 && (Date.now() - t2) / 1000 <= 5.5, { sec: (Date.now() - t2) / 1000 });
  verify('UF-12', 'maintenance off', ok(control('/maintenance', { enabled: false, message: '', allowUserIds: [] })));
  const t3 = Date.now();
  const n = until(() => ok(api('GET', '/hub/hud', null, { token: p.token })), 10, 0.5);
  verify('UF-12', 'normal within 5 s', n && (Date.now() - t3) / 1000 <= 5.5, { sec: (Date.now() - t3) / 1000 });
}

export default function () {
  const p = uf01();
  uf02(p);
  uf03(p);
  if (__ENV.SCOPE === 'smoke') return;
  uf04(p);
  uf05(p);
  uf06(p);
  uf08(p);
  uf09(p);
  uf10(p);
  const q = onboard();
  uf12(p, q);
}

export function handleSummary(d) {
  const t = caseSummary(d);
  return { stdout: t, [`${__ENV.OUT || '.'}/cases.txt`]: t, [`${__ENV.OUT || '.'}/summary.json`]: JSON.stringify(Object.assign({}, d, { setup_data: undefined })) };
}
