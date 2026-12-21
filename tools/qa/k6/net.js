// NET-01 / NET-02 (qa-test-plan 9.4): a write whose answer is lost, then the same request again.
//   PROFILE=N4  the answer comes after 10 s, the client gives up at 8 s (status 0)
//   PROFILE=N6  the connection closes as the answer starts (status 0)
// The server did the work the first time; the second request must not do it again (4xx "already" or the same
// result without a second effect), and the money moves once. Needs an open auction round and LVL_KEY.
// Run it alone: the profile is set on edge_http, which every QA client shares.
import { api, ok, verify, onboard, grant, adminApi, balance, until, net, caseSummary, relogin } from './lib.js';
import { sleep } from 'k6';

const PROFILE = __ENV.PROFILE || 'N4';
const ID = PROFILE === 'N6' ? 'NET-02' : 'NET-01';
export const options = { vus: 1, iterations: 1, setupTimeout: '120s', teardownTimeout: '30s' };

/** Sends `call` with the answer lost, then again on a good line. Returns [first, second]. */
function lost(call) {
  net(PROFILE);
  sleep(0.5);
  const first = call();
  net('N0');
  sleep(PROFILE === 'N4' ? 4 : 1.5); // let the first one finish on the server
  const second = call();
  return [first, second];
}

function judge(what, pair, before, after, expectDelta, codes) {
  const [first, second] = pair;
  verify(ID, `${what}: first answer lost`, first.status === 0, { status: first.status, code: first.code });
  const secondOk = (second.status === 409 && (!codes || codes.includes(second.code))) || (second.status === 200 && codes && codes.includes('200'));
  verify(ID, `${what}: retry says already done`, secondOk, { status: second.status, code: second.code });
  verify(ID, `${what}: effect once (balance ${expectDelta >= 0 ? '+' : ''}${expectDelta})`, after - before === expectDelta, { before, after, expectDelta });
}

export default function () {
  const p = onboard();
  grant(p, 20000);
  const t = { token: p.token };

  // 1. production start (tutorial, free) -> PRODUCTION_ACTIVE
  const board = api('GET', '/productions/board', null, t);
  const genre = board.body.genres.find((g) => g.id === 1);
  const artist = board.body.artists.find((a) => a.status === 'IDLE');
  let b0 = balance(p);
  let pair = lost(() => api('POST', '/productions', { genreId: 1, slots: [{ sessionId: genre.sessions[0].id, artistId: artist.id }] }, t));
  judge('production start', pair, b0, balance(p), 0, ['PRODUCTION_ACTIVE']);
  const cur = api('GET', '/productions/current', null, t);
  verify(ID, 'production start: exactly one production', ok(cur), cur.status);

  // 2. release -> ALREADY_RELEASED, revenue once
  until(() => api('GET', '/productions/current', null, t).body.secondsLeft <= 0, 40, 1);
  b0 = balance(p);
  pair = lost(() => api('POST', `/productions/${cur.body.id}/release`, null, t));
  const rel = api('GET', '/productions/releases', null, t).body.items;
  judge('release', pair, b0, balance(p), rel.length ? rel[0].revenue : -1, ['ALREADY_RELEASED']);
  verify(ID, 'release: one release row', rel.length === 1, rel.length);

  // 3. first recruit confirm on a new agency -> ALREADY_RECRUITED
  const q = onboard({ artist: false });
  api('POST', '/tutorial/open', null, { token: q.token });
  api('POST', '/artists/first-recruit/open', null, { token: q.token });
  pair = lost(() => api('POST', '/artists/first-recruit/confirm', { rollNumber: 1 }, { token: q.token }));
  // the same roll again is answered with the same offer (FirstRecruitService.confirm), a different roll with ALREADY_RECRUITED
  judge('first recruit', pair, 0, 0, 0, ['200', 'ALREADY_RECRUITED']);
  verify(ID, 'first recruit: one artist', api('GET', '/hub/hud', null, { token: q.token }).body.artistCount === 1);

  // 4. paid recruit confirm -> same answer again, no second charge
  const rb = api('POST', '/artists/recruit/open', null, t);
  const c = rb.body.items.find((i) => !i.recruited && i.requiredLevel <= rb.body.agencyLevel);
  b0 = balance(p);
  pair = lost(() => api('POST', '/artists/recruit/confirm', { candidateId: c.id, expectedCost: c.cost }, t));
  judge('paid recruit', pair, b0, balance(p), -c.cost, ['200', 'RECRUIT_BOARD_CHANGED', 'RECRUIT_PRICE_CHANGED']);
  verify(ID, 'paid recruit: two artists', api('GET', '/hub/hud', null, t).body.artistCount === 2);

  // 5. training -> busy, cost once
  const room = api('GET', '/trainings', null, t);
  const idle = room.body.artists.find((a) => a.status === 'IDLE');
  b0 = balance(p);
  pair = lost(() => api('POST', '/trainings', { artistId: idle.id, sessionId: 1, expectedCost: room.body.cost }, t));
  judge('training', pair, b0, balance(p), -room.body.cost, ['ARTIST_BUSY', 'TRAINING_IN_PROGRESS']);

  // 6. gig -> busy, started once (pay comes at the end)
  const gigs = api('GET', '/gigs', null, t);
  const g = gigs.body.gigs.find((x) => x.kind === 'PART_TIME');
  const free = api('GET', '/trainings', null, t).body.artists.find((a) => a.status === 'IDLE');
  pair = lost(() => api('POST', '/gigs', { artistId: free.id, gigId: g.id, expectedPay: g.pay, expectedMinutes: g.minutes }, t));
  judge('gig', pair, 0, 0, 0, ['ARTIST_BUSY', 'GIG_CHANGED']);
  verify(ID, 'gig: one running', api('GET', '/gigs', null, t).body.active.length === 1);

  // 7. mail claim -> MAIL_CLAIMED; claim-all -> nothing more
  adminApi('POST', '/ops/campaigns', { kind: 'MAIL', title: 'QA 응답 유실', body: 'QA', currencyAmount: 40, itemQty: 0, segment: { agencyIds: [p.agencyId] }, reason: 'QA' });
  const box = until(() => { const m = api('GET', '/mail', null, t); return m.body.unclaimedCount ? m : null; }, 30, 1);
  const mail = box.body.mails.find((m) => !m.claimed);
  b0 = balance(p);
  pair = lost(() => api('POST', `/mail/${mail.mailId}/claim`, null, t));
  judge('mail claim', pair, b0, balance(p), 40, ['MAIL_CLAIMED']);
  adminApi('POST', '/ops/campaigns', { kind: 'MAIL', title: 'QA 응답 유실 2', body: 'QA', currencyAmount: 60, itemQty: 0, segment: { agencyIds: [p.agencyId] }, reason: 'QA' });
  until(() => api('GET', '/mail', null, t).body.unclaimedCount > 0, 30, 1);
  b0 = balance(p);
  pair = lost(() => api('POST', '/mail/claim-all', null, t));
  verify(ID, 'claim-all: paid once', balance(p) - b0 === 60, { b0, now: balance(p) });

  // 8. bid -> BID_CHANGED; refund claim -> REFUND_CLAIMED
  const h = api('GET', '/auctions', null, t);
  if (h.body.status === 'OPEN') {
    const lot = h.body.lots.find((l) => !l.mine && l.minimumBid > 0);
    b0 = balance(p);
    pair = lost(() => api('POST', '/auctions/bids', { roundId: h.body.roundId, lotId: lot.id, expectedVersion: lot.version, amount: lot.minimumBid }, t));
    judge('bid', pair, b0, balance(p), -lot.minimumBid, ['BID_CHANGED']);
    // someone outbids p, then p's refund claim answer is lost
    const r = onboard(); grant(r, 20000);
    const hb = api('GET', '/auctions', null, { token: r.token });
    const l2 = hb.body.lots.find((l) => l.id === lot.id);
    api('POST', '/auctions/bids', { roundId: hb.body.roundId, lotId: l2.id, expectedVersion: l2.version, amount: l2.minimumBid }, { token: r.token });
    const refund = until(() => { const x = api('GET', '/auctions', null, t).body.refunds; return x && x.length ? x[0] : null; }, 20, 1);
    b0 = balance(p);
    pair = lost(() => api('POST', `/auctions/refunds/${refund.mailId}/claim`, null, t));
    judge('refund claim', pair, b0, balance(p), refund.amount, ['REFUND_CLAIMED']);
  } else console.warn(`${ID} bid skipped: no open round`);

  // 9. facility upgrade (level account) -> FACILITY_LEVEL_CHANGED
  if (__ENV.LVL_KEY) {
    const lv = { token: relogin(__ENV.LVL_KEY) };
    const off = api('GET', '/facilities', null, lv).body.facilities.find((f) => f.type === 'OFFICE');
    verify(ID, 'facility upgrade: level account can still upgrade (fresh LVL_KEY per run)', !!off.cost, off);
    b0 = balance(lv);
    pair = lost(() => api('POST', '/facilities/upgrade', { type: 'OFFICE', expectedLevel: off.level, expectedCost: off.cost }, lv));
    judge('facility upgrade', pair, b0, balance(lv), -off.cost, ['FACILITY_LEVEL_CHANGED']);
  }
}

export function teardown() { net('N0'); }

export function handleSummary(x) {
  const t = caseSummary(x);
  return { stdout: t, [`${__ENV.OUT || '.'}/cases.txt`]: t, [`${__ENV.OUT || '.'}/summary.json`]: JSON.stringify(Object.assign({}, x, { setup_data: undefined })) };
}
