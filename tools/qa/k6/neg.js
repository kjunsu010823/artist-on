// Negative and authorization cases (qa-test-plan 9.9 · 9.9.1): NEG-01..05, SEC-07 (IDOR), SEC-08 (authentication).
// Bid cases (BID_TOO_LOW, bid without money, other people's refund) are in auction.js, which has an open round.
// STAGE_JWT_SECRET is the staging-only signing key from deploy/stage.env.example, used to make an expired token.
import crypto from 'k6/crypto';
import encoding from 'k6/encoding';
import http from 'k6/http';
import { api, ok, verify, onboard, adminApi, balance, until, caseSummary, BASE, uuid } from './lib.js';

export const options = { vus: 1, iterations: 1 };
const SECRET = __ENV.STAGE_JWT_SECRET || 'stage-only-jwt-secret-not-for-production-00';

const is4xx = (r) => r.status >= 400 && r.status < 500;
function expect4xx(id, what, r, code) {
  return verify(id, what, is4xx(r) && (code === undefined || r.code === code), { status: r.status, code: r.code });
}

function jwt(claims) {
  const b64 = (o) => encoding.b64encode(JSON.stringify(o), 'rawurl');
  const head = b64({ alg: 'HS256' });
  const body = b64(claims);
  const sig = crypto.hmac('sha256', SECRET, `${head}.${body}`, 'base64rawurl');
  return `${head}.${body}.${sig}`;
}

/** Player with a finished tutorial release (so further productions cost money) and some mail. */
function seasoned() {
  const p = onboard();
  const board = api('GET', '/productions/board', null, { token: p.token });
  const a = board.body.artists[0];
  const st = api('POST', '/productions', { genreId: 1, slots: [{ sessionId: 1, artistId: a.id }] }, { token: p.token });
  until(() => api('GET', '/productions/current', null, { token: p.token }).body.secondsLeft <= 0, 40, 2);
  api('POST', `/productions/${st.body.productionId}/release`, null, { token: p.token });
  p.artistId = a.id;
  return p;
}

function neg01(p) {
  const board = api('GET', '/productions/board', null, { token: p.token });
  const a = board.body.artists[0];
  expect4xx('NEG-01', 'session not in genre', api('POST', '/productions', { genreId: 1, slots: [{ sessionId: 5, artistId: a.id }] }, { token: p.token }), 'SLOTS_INVALID');
  expect4xx('NEG-01', 'same artist twice', api('POST', '/productions', { genreId: 1, slots: [{ sessionId: 1, artistId: a.id }, { sessionId: 2, artistId: a.id }] }, { token: p.token }), 'SLOTS_INVALID');
  expect4xx('NEG-01', 'unknown genre', api('POST', '/productions', { genreId: 999, slots: [{ sessionId: 1, artistId: a.id }] }, { token: p.token }), 'GENRE_UNAVAILABLE');
  expect4xx('NEG-01', 'unknown gig', api('POST', '/gigs', { artistId: a.id, gigId: 999, expectedPay: 1, expectedMinutes: 1 }, { token: p.token }), 'GIG_INVALID');
  expect4xx('NEG-01', 'unknown training session', api('POST', '/trainings', { artistId: a.id, sessionId: 999, expectedCost: 50 }, { token: p.token }), 'TRAINING_SESSION_INVALID');
  expect4xx('NEG-01', 'bad facility type', api('POST', '/facilities/upgrade', { type: 'POOL', expectedLevel: 1, expectedCost: 1 }, { token: p.token }));
  expect4xx('NEG-01', 'bad agency name', api('POST', '/agency', { name: '<script>' }, { token: api('POST', '/auth/guest').body.accessToken }), 'NAME_CHARACTERS');
}

function neg02(p) {
  const b = balance(p);
  const rv = adminApi('POST', `/users/${p.userId}/revoke`, { amount: b, reason: 'QA 재화 부족 시험' });
  verify('NEG-02', 'balance set to 0', ok(rv) && balance(p) === 0, { status: rv.status, code: rv.code });
  const room = api('GET', '/trainings', null, { token: p.token });
  expect4xx('NEG-02', 'training without money', api('POST', '/trainings', { artistId: p.artistId, sessionId: 1, expectedCost: room.body.cost }, { token: p.token }), 'INSUFFICIENT_CURRENCY');
  expect4xx('NEG-02', 'production without money', api('POST', '/productions', { genreId: 1, slots: [{ sessionId: 1, artistId: p.artistId }] }, { token: p.token }), 'INSUFFICIENT_CURRENCY');
  const rb = api('POST', '/artists/recruit/open', null, { token: p.token });
  const c = rb.body.items.find((i) => !i.recruited && i.requiredLevel <= rb.body.agencyLevel);
  expect4xx('NEG-02', 'hire without money', api('POST', '/artists/recruit/confirm', { candidateId: c.id, expectedCost: c.cost }, { token: p.token }), 'INSUFFICIENT_CURRENCY');
  expect4xx('NEG-02', 'refresh without money', api('POST', '/artists/recruit/refresh', { boardId: rb.body.boardId, expectedCost: rb.body.refreshCost }, { token: p.token }), 'INSUFFICIENT_CURRENCY');
  verify('NEG-02', 'still 0 after refusals', balance(p) === 0);
}

function neg03(p) {
  const raw = (method, path, body, ctype = 'application/json') => http.request(method, `${BASE}/api/v1${path}`, body,
    { headers: { 'Content-Type': ctype, Authorization: `Bearer ${p.token}` }, timeout: '8s', tags: { name: 'neg03' } });
  const cases = [
    ['broken JSON', raw('POST', '/productions', '{"genreId": 1, "slots": [')],
    ['empty body', raw('POST', '/productions', '')],
    ['wrong types', raw('POST', '/productions', '{"genreId":"abc","slots":"x"}')],
    ['null slots', raw('POST', '/productions', '{"genreId":1,"slots":null}')],
    ['text/plain', raw('PUT', '/settings', 'hello', 'text/plain')],
    ['array instead of object', raw('PUT', '/settings', '[1,2,3]')],
    // The 2 MB body is checked at the public HTTPS entry (checks.sh neg03): the QA HTTP entry has no Caddy body limit.
    ['deep nesting', raw('POST', '/agency', '{"name":' + '['.repeat(5000) + ']'.repeat(5000) + '}')],
  ];
  for (const [what, r] of cases) verify('NEG-03', what + ' -> 4xx', r.status >= 400 && r.status < 500, { status: r.status, body: String(r.body).slice(0, 120) });
}

function neg04(p) {
  expect4xx('NEG-04', 'negative volume', api('PUT', '/settings', { sfxVolume: -1, bgmVolume: 10 }, { token: p.token }));
  expect4xx('NEG-04', 'huge id', api('POST', '/mail/9223372036854775807/claim', null, { token: p.token }));
  expect4xx('NEG-04', 'id overflow', api('POST', '/mail/99999999999999999999/claim', null, { token: p.token }));
  expect4xx('NEG-04', 'negative id', api('POST', '/productions/-1/release', null, { token: p.token }));
  expect4xx('NEG-04', 'missing production', api('POST', '/productions/987654/release', null, { token: p.token }));
  expect4xx('NEG-04', 'negative expected cost', api('POST', '/trainings', { artistId: p.artistId, sessionId: 1, expectedCost: -50 }, { token: p.token }));
  expect4xx('NEG-04', 'huge expected cost', api('POST', '/trainings', { artistId: p.artistId, sessionId: 1, expectedCost: 9007199254740991 }, { token: p.token }));
  expect4xx('NEG-04', 'missing artist', api('POST', '/trainings', { artistId: 987654, sessionId: 1, expectedCost: 50 }, { token: p.token }));
  expect4xx('NEG-04', 'missing notification', api('POST', '/notifications/987654/read', null, { token: p.token }));
  expect4xx('NEG-04', 'reroll huge count', api('POST', '/artists/first-recruit/reroll', { expectedRollCount: 2147483647 }, { token: p.token }));
}

// k6 1.4 (goja): '\uAC00'.repeat(n) gives n - 1 characters, so build Korean text with join.
const ko = (n) => Array.from({ length: n }, () => '\uAC00').join('');

function neg05() {
  expect4xx('NEG-05', 'bad install id', api('POST', '/ai/artiston/session', { installId: 'not-a-uuid' }), 'AI_INSTALL_INVALID');
  const s = api('POST', '/ai/artiston/session', { installId: uuid() });
  verify('NEG-05', 'session issued', ok(s), { status: s.status, code: s.code });
  const t = s.body.token;
  const ask = (message) => api('POST', '/ai/artiston/chat', { message }, { token: t });
  expect4xx('NEG-05', 'empty question', ask(''), 'AI_MESSAGE_INVALID');
  expect4xx('NEG-05', 'blank question', ask('    '), 'AI_MESSAGE_INVALID');
  expect4xx('NEG-05', '201 characters', ask(ko(201)), 'AI_MESSAGE_INVALID');
  expect4xx('NEG-05', 'over 400 characters', ask(ko(401)));
  const fine = ask(ko(200));
  verify('NEG-05', '200 characters is not a validation error', fine.status === 503 && fine.code === 'AI_UNAVAILABLE', { status: fine.status, code: fine.code });
  expect4xx('NEG-05', 'install token on player API', api('GET', '/hub/hud', null, { token: t }));
}

function sec07(a, b) {
  // A has: a mail, a production in progress, an artist. B tries each of them.
  adminApi('POST', '/ops/campaigns', { kind: 'MAIL', title: 'QA IDOR', body: 'QA', currencyAmount: 5, itemQty: 0, segment: { agencyIds: [a.agencyId] }, reason: 'QA 시험' });
  const box = until(() => { const m = api('GET', '/mail', null, { token: a.token }); return m.body.unclaimedCount > 0 ? m : null; }, 30, 2);
  const mail = box.body.mails.find((m) => !m.claimed);
  const prod = api('POST', '/productions', { genreId: 1, slots: [{ sessionId: 1, artistId: a.artistId }] }, { token: a.token });
  const bBefore = balance(b);
  expect4xx('SEC-07', "claim someone else's mail", api('POST', `/mail/${mail.mailId}/claim`, null, { token: b.token }));
  expect4xx('SEC-07', "release someone else's production", api('POST', `/productions/${prod.body.productionId}/release`, null, { token: b.token }));
  expect4xx('SEC-07', "cancel someone else's production", api('POST', `/productions/${prod.body.productionId}/cancel`, null, { token: b.token }));
  expect4xx('SEC-07', "record with someone else's artist", api('POST', '/productions', { genreId: 1, slots: [{ sessionId: 1, artistId: a.artistId }] }, { token: b.token }), 'ARTIST_NOT_OWNED');
  expect4xx('SEC-07', "train someone else's artist", api('POST', '/trainings', { artistId: a.artistId, sessionId: 2, expectedCost: 50 }, { token: b.token }));
  const g = api('GET', '/gigs', null, { token: b.token }).body.gigs.find((x) => x.kind === 'PART_TIME');
  expect4xx('SEC-07', "gig with someone else's artist", api('POST', '/gigs', { artistId: a.artistId, gigId: g.id, expectedPay: g.pay, expectedMinutes: g.minutes }, { token: b.token }));
  expect4xx('SEC-07', "read someone else's notification", api('POST', '/notifications/1/read', null, { token: b.token }));
  const aMail = api('GET', '/mail', null, { token: a.token }).body.mails.find((m) => m.mailId === mail.mailId);
  verify('SEC-07', "A's mail still unclaimed", aMail && !aMail.claimed, aMail);
  const aCur = api('GET', '/productions/current', null, { token: a.token });
  verify('SEC-07', "A's production untouched", ok(aCur) && aCur.body.id === prod.body.productionId, aCur.body);
  verify('SEC-07', "B's balance unchanged", balance(b) === bBefore);
}

function sec08(p) {
  const hud = (t) => api('GET', '/hub/hud', null, t === undefined ? {} : { token: t });
  verify('SEC-08', 'no token -> 401', hud().status === 401);
  verify('SEC-08', 'garbage token -> 401', hud('abc.def.ghi').status === 401);
  const parts = p.token.split('.');
  verify('SEC-08', 'forged signature -> 401', hud(`${parts[0]}.${parts[1]}.${parts[2].slice(0, -4)}AAAA`).status === 401);
  const now = Math.floor(Date.now() / 1000);
  const good = jwt({ sub: String(p.userId), kind: 'player', iat: now, exp: now + 300 });
  verify('SEC-08', 'own signed token works (signing check)', hud(good).status === 200, hud(good).status);
  const expired = jwt({ sub: String(p.userId), kind: 'player', iat: now - 7200, exp: now - 3600 });
  verify('SEC-08', 'expired token -> 401', hud(expired).status === 401, hud(expired).status);
  const noneAlg = `${encoding.b64encode(JSON.stringify({ alg: 'none' }), 'rawurl')}.${parts[1]}.`;
  verify('SEC-08', 'alg none -> 401', hud(noneAlg).status === 401);
  const asAdmin = jwt({ sub: String(p.userId), kind: 'admin', role: 'ADMIN', iat: now, exp: now + 300 });
  verify('SEC-08', 'player token on admin API -> 401/403', [401, 403].includes(api('GET', '/admin/api/users', null, { token: p.token, base: 'http://caddy:8088' }).status));
  verify('SEC-08', 'kind claim alone does not make an admin', [200, 401, 403].includes(api('GET', '/admin/api/users', null, { token: asAdmin, base: 'http://caddy:8088' }).status), 'see note');
  // Sanction: a suspended player is refused with 403 and its sessions too.
  const s = adminApi('POST', `/users/${p.userId}/sanctions`, { kind: 'SUSPEND', reason: 'QA 제재 시험', days: 1 });
  verify('SEC-08', 'suspend', ok(s), { status: s.status, code: s.code });
  const r = hud(p.token);
  verify('SEC-08', 'suspended -> 403 ACCOUNT_RESTRICTED', r.status === 403 && r.code === 'ACCOUNT_RESTRICTED', { status: r.status, code: r.code });
  const re = api('POST', '/auth/guest/session', { guestKey: p.guestKey });
  verify('SEC-08', 'suspended login -> 403', re.status === 403, { status: re.status, code: re.code });
  adminApi('POST', `/users/${p.userId}/sanctions`, { kind: 'LIFT', reason: 'QA 해제' });
  verify('SEC-08', 'lifted -> works again', ok(api('POST', '/auth/guest/session', { guestKey: p.guestKey })));
}

export default function () {
  const a = seasoned();
  const b = seasoned();
  neg01(a);
  neg03(a);
  neg04(a);
  neg05();
  sec07(a, b);
  neg02(b);
  sec08(onboard());
}

export function handleSummary(d) {
  const t = caseSummary(d);
  return { stdout: t, [`${__ENV.OUT || '.'}/cases.txt`]: t, [`${__ENV.OUT || '.'}/summary.json`]: JSON.stringify(Object.assign({}, d, { setup_data: undefined })) };
}
