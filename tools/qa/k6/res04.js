// RES-04 (qa-test-plan 9.7): the worker is stopped while productions, trainings and gigs are running, so they all
// come due with nobody to finish them. After the worker comes back, each must finish exactly once.
// tools/qa/res04.sh runs this and stops the worker STOP_AT seconds in for STOP_FOR seconds (training.seconds=30 and
// ff-gigs make everything due inside that gap). Judged here: training and gig artists IDLE, production done (its artist waits for the release), gig pay once, one notification
// per finished thing; the ledger invariants (one_shot_event_once, gig_paid_once, artist_busy_once) in run.sh.
import { sleep } from 'k6';
import { api, ok, verify, onboard, grant, balance, until, caseSummary } from './lib.js';

const N = parseInt(__ENV.PLAYERS || '5');
const WAIT = parseInt(__ENV.WAIT || '230'); // past the worker's return
export const options = { vus: 1, iterations: 1, setupTimeout: '180s', teardownTimeout: '30s' };

function hire(t) {
  const b = api('POST', '/artists/recruit/open', null, t);
  const c = b.body.items.find((i) => !i.recruited && i.requiredLevel <= b.body.agencyLevel);
  return ok(api('POST', '/artists/recruit/confirm', { candidateId: c.id, expectedCost: c.cost }, t));
}

export function setup() {
  const players = [];
  for (let i = 0; i < N; i++) {
    const p = onboard();
    grant(p, 5000);
    const t = { token: p.token };
    hire(t); hire(t);
    const board = api('GET', '/productions/board', null, t);
    const genre = board.body.genres.find((g) => g.id === 1);
    const idle = board.body.artists.filter((a) => a.status === 'IDLE');
    const prod = api('POST', '/productions', { genreId: 1, slots: [{ sessionId: genre.sessions[0].id, artistId: idle[0].id }] }, t);
    const room = api('GET', '/trainings', null, t);
    const tr = api('POST', '/trainings', { artistId: idle[1].id, sessionId: 1, expectedCost: room.body.cost }, t);
    const g = api('GET', '/gigs', null, t).body.gigs.find((x) => x.kind === 'PART_TIME');
    const gig = api('POST', '/gigs', { artistId: idle[2].id, gigId: g.id, expectedPay: g.pay, expectedMinutes: g.minutes }, t);
    verify('RES-04', 'production, training and gig started', prod.status === 201 && ok(tr) && ok(gig),
      { prod: prod.status, tr: tr.status, gig: gig.status, code: [prod.code, tr.code, gig.code] });
    players.push({ token: p.token, pay: g.pay, b0: balance(p), notes: api('GET', '/notifications?limit=50', null, t).body.notifications.length });
  }
  console.log(`setup ${players.length} players at ${new Date().toISOString()}`);
  return { players };
}

export default function (d) {
  sleep(WAIT);
  for (const p of d.players) {
    const t = { token: p.token };
    // The producing artist stays PRODUCING until the player releases (ProductionService: "Artists stay until release").
    const settled = until(() => {
      const a = api('GET', '/trainings', null, t).body.artists;
      const g = api('GET', '/gigs', null, t).body.active;
      const c = api('GET', '/productions/current', null, t);
      return a.filter((x) => x.status === 'IDLE').length === 2 && g.length === 0 && ok(c) && c.body.secondsLeft <= 0 ? c : null;
    }, 60, 3);
    verify('RES-04', 'training and gig finished, production done', !!settled);
    verify('RES-04', 'gig pay added once', balance(p) === p.b0 + p.pay, { b0: p.b0, pay: p.pay, now: balance(p) });
    const notes = api('GET', '/notifications?limit=50', null, t).body.notifications;
    const fresh = notes.slice(0, notes.length - p.notes);
    const byType = {};
    for (const n of fresh) byType[n.type] = (byType[n.type] || 0) + 1;
    verify('RES-04', 'one notification per finished thing (no repeats)', Object.values(byType).every((c) => c === 1), byType);
    if (settled) {
      const rel = api('POST', `/productions/${settled.body.id}/release`, null, t);
      verify('RES-04', 'the finished production releases', ok(rel) && rel.body.revenue > 0, { status: rel.status, code: rel.code });
    }
  }
}

export function handleSummary(x) {
  const t = caseSummary(x);
  return { stdout: t, [`${__ENV.OUT || '.'}/cases.txt`]: t, [`${__ENV.OUT || '.'}/summary.json`]: JSON.stringify(Object.assign({}, x, { setup_data: undefined })) };
}
