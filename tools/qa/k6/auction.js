// Auction (qa-test-plan UF-07, CC-03, plus the bid cases of NEG-01/02/04 and SEC-07).
// Needs a round that is OPEN with enough time for setup and flow: tools/qa/stack.sh auction-open 240, then this at once.
//   flow (1 VU, t=0):   bid, stale version, raise holds only the difference, one top lot at a time, too low,
//                       outbid -> one refund mail, refund claim once, someone else's refund, no money, negative amount
//   race (RACERS VUs):  in the last 12 s every racer bids on the last lot until the round closes (extensions included)
//   teardown:           one winner, the round extended by at most auction.extend.max, a bid after closing is refused
import { api, ok, verify, onboard, grant, adminApi, balance, until, caseSummary } from './lib.js';
import { sleep } from 'k6';
import exec from 'k6/execution';

const RACERS = parseInt(__ENV.RACERS || '20');
export const options = {
  setupTimeout: '180s', teardownTimeout: '120s',
  scenarios: {
    flow: { executor: 'shared-iterations', vus: 1, iterations: 1, exec: 'flow', maxDuration: '3m' },
    race: { executor: 'per-vu-iterations', vus: RACERS, iterations: 1, exec: 'race',
            maxDuration: '8m' },
  },
};

const board = (p) => api('GET', '/auctions', null, { token: p.token });
const bid = (p, b, lot, amount, version) => api('POST', '/auctions/bids',
  { roundId: b.body.roundId, lotId: lot.id, expectedVersion: version === undefined ? lot.version : version, amount },
  { token: p.token, name: '/auctions/bids' });

export function setup() {
  const t0 = Date.now();
  const make = (n) => { const out = []; for (let i = 0; i < n; i++) { const p = onboard(); grant(p, 20000); out.push(p); } return out; };
  const [a, b, c] = make(3);
  const racers = make(RACERS);
  const first = board(a);
  console.log(`setup ${((Date.now() - t0) / 1000).toFixed(0)} s, round ${first.body.roundId} ${first.body.status} remaining ${first.body.remainingSeconds} s`);
  return { a, b, c, racers, roundId: first.body.roundId, remaining0: first.body.remainingSeconds, setupSec: (Date.now() - t0) / 1000 };
}

export function flow(d) {
  const { a, b, c } = d;
  let bd = board(a);
  verify('UF-07', 'round is open', bd.body.status === 'OPEN' && bd.body.lots.length >= 3, { status: bd.body.status, lots: bd.body.lots.length });
  if (bd.body.status !== 'OPEN') return;
  const lot = bd.body.lots[0];
  const a0 = balance(a);
  const b1 = bid(a, bd, lot, lot.minimumBid);
  verify('UF-07', 'first bid at minimum', ok(b1), { status: b1.status, code: b1.code, min: lot.minimumBid });
  verify('UF-07', 'bid holds its amount', balance(a) === a0 - lot.minimumBid, { a0, now: balance(a), min: lot.minimumBid });
  const stale = bid(b, bd, lot, lot.minimumBid * 2, lot.version);
  verify('UF-07', 'stale version -> BID_CHANGED', stale.status === 409 && stale.code === 'BID_CHANGED', { status: stale.status, code: stale.code });
  bd = board(a);
  let mine = bd.body.lots.find((l) => l.id === lot.id);
  const a1 = balance(a);
  const raise = bid(a, bd, mine, mine.minimumBid);
  verify('UF-07', 'raise own top bid', ok(raise), { status: raise.status, code: raise.code });
  verify('UF-07', 'raise holds only the difference', balance(a) === a1 - (mine.minimumBid - mine.currentPrice), { a1, now: balance(a), min: mine.minimumBid, cur: mine.currentPrice });
  const other = bd.body.lots[1];
  const blocked = bid(a, bd, other, other.minimumBid);
  verify('UF-07', 'second lot while top -> BID_BLOCKED', blocked.status === 409 && blocked.code === 'BID_BLOCKED', { status: blocked.status, code: blocked.code });
  bd = board(b);
  mine = bd.body.lots.find((l) => l.id === lot.id);
  const low = bid(b, bd, mine, mine.minimumBid - 1);
  verify('NEG-01', 'bid below minimum -> BID_TOO_LOW', low.status === 409 && low.code === 'BID_TOO_LOW', { status: low.status, code: low.code });
  const neg = bid(b, bd, mine, -100);
  verify('NEG-04', 'negative bid -> 4xx', neg.status >= 400 && neg.status < 500, { status: neg.status, code: neg.code });
  const aHeld = a0 - balance(a);
  const over = bid(b, bd, mine, mine.minimumBid);
  verify('UF-07', 'outbid', ok(over), { status: over.status, code: over.code });
  const refund = until(() => { const r = board(a).body.refunds; return r && r.length ? r : null; }, 20, 1);
  verify('UF-07', 'one refund for the outbid', refund && refund.length === 1 && refund[0].amount === aHeld, { refund, aHeld });
  if (refund && refund.length) {
    expectSteal(b, refund[0].mailId);
    const a2 = balance(a);
    const claim = api('POST', `/auctions/refunds/${refund[0].mailId}/claim`, null, { token: a.token });
    verify('UF-07', 'refund claim gives back the hold', ok(claim) && balance(a) === a2 + aHeld, { status: claim.status, code: claim.code, a2, now: balance(a) });
    verify('UF-07', 'a0 restored after refund', balance(a) === a0, { a0, now: balance(a) });
    const twice = api('POST', `/auctions/refunds/${refund[0].mailId}/claim`, null, { token: a.token });
    verify('UF-07', 'refund twice -> REFUND_CLAIMED', twice.status === 409 && twice.code === 'REFUND_CLAIMED', { status: twice.status, code: twice.code });
  }
  // A player with no money.
  adminApi('POST', `/users/${c.userId}/revoke`, { amount: balance(c), reason: 'QA 입찰 재화 부족' });
  bd = board(c);
  const poor = bid(c, bd, bd.body.lots[1], bd.body.lots[1].minimumBid);
  verify('NEG-02', 'bid without money -> INSUFFICIENT_CURRENCY', poor.status === 409 && poor.code === 'INSUFFICIENT_CURRENCY', { status: poor.status, code: poor.code });
  verify('NEG-02', 'still 0', balance(c) === 0);
  const ext = board(a).body.extendCount;
  verify('UF-07', 'bids before the last 30 s do not extend', ext === 0, { ext });
}

function expectSteal(thief, mailId) {
  const r = api('POST', `/auctions/refunds/${mailId}/claim`, null, { token: thief.token });
  verify('SEC-07', "claim someone else's auction refund -> 4xx", r.status >= 400 && r.status < 500, { status: r.status, code: r.code });
}

export function race(d) {
  const p = d.racers[exec.vu.idInTest % d.racers.length];
  // Wait for the last 12 seconds of the round (the round was moved by stack.sh auction-open).
  until(() => { const b = board(p); return b.body.status !== 'OPEN' || b.body.remainingSeconds <= 12; }, 400, 1);
  let bids = 0, refused = 0, closed = false, extended = 0, lastRemain = null;
  const end = Date.now() + 240000;
  while (!closed && Date.now() < end) {
    const bd = board(p);
    if (!ok(bd) || bd.body.status !== 'OPEN' || bd.body.roundId !== d.roundId) { closed = true; break; }
    const lot = bd.body.lots[2];
    if (lot.mine && !lot.outbid) { sleep(0.3 + Math.random() * 0.4); continue; }
    if (lastRemain !== null && bd.body.remainingSeconds > lastRemain + 5) extended++;
    lastRemain = bd.body.remainingSeconds;
    const r = bid(p, bd, lot, lot.minimumBid);
    if (ok(r)) bids++;
    else if (r.code === 'AUCTION_CLOSED') closed = true;
    else if (r.status >= 500 || r.status === 0) verify('CC-03', 'no 5xx or dropped bid', false, { status: r.status, code: r.code });
    else refused++;
    sleep(0.2 + Math.random() * 0.6);
  }
  console.log(`racer ${exec.vu.idInTest} bids=${bids} refused=${refused} sawExtension=${extended}`);
}

export function teardown(d) {
  // Wait for the settlement, then look from every racer.
  const done = until(() => { const b = board(d.a); return b.body.roundId !== d.roundId || b.body.status === 'CLOSED' ? b : null; }, 200, 3);
  verify('CC-03', 'round closed', !!done);
  sleep(6);
  const views = d.racers.map((p) => ({ p, b: board(p) }));
  const lot2 = (v) => (v.b.body.lots || []).find((l) => l.id === views[0].b.body.lots[2].id) || {};
  const winners = views.filter((v) => lot2(v).mine && !lot2(v).outbid);
  verify('CC-03', 'exactly one winner on the raced lot', winners.length === 1, { winners: winners.length, sample: lot2(views[0]) });
  const withRefund = views.filter((v) => (v.b.body.refunds || []).length > 0).length;
  verify('CC-03', 'refund mails waiting for outbid racers', withRefund >= 1, { withRefund });
  const ext = views[0].b.body.extendCount;
  verify('UF-07', 'extended within the limit (1..5)', ext >= 1 && ext <= 5, { ext });
  const late = bid(d.racers[0], views[0].b, views[0].b.body.lots[2], 999999);
  verify('UF-07', 'bid after close refused', late.status >= 400 && late.status < 500, { status: late.status, code: late.code });
  console.log(`round ${d.roundId}: extendCount=${ext} winners=${winners.length} racersWithRefund=${withRefund}`);
}

export function handleSummary(x) {
  const t = caseSummary(x);
  return { stdout: t, [`${__ENV.OUT || '.'}/cases.txt`]: t, [`${__ENV.OUT || '.'}/summary.json`]: JSON.stringify(Object.assign({}, x, { setup_data: undefined })) };
}
