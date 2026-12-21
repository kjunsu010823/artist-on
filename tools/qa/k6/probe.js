import { api, onboard, admin, adminApi, grant, caseSummary } from './lib.js';
export const options = { vus: 1, iterations: 1 };
const show = (n, r) => console.log(`${n} ${r.status} ${r.code} ${JSON.stringify(r.body).slice(0, 1500)}`);
export default function () {
  const g = api('POST', '/auth/guest'); show('guest', g);
  const p = onboard();
  console.log('player ' + JSON.stringify(p));
  for (const path of ['/hub/hud', '/productions/board', '/trainings', '/facilities', '/gigs', '/auctions', '/mail', '/notifications?limit=5', '/settings', '/songs', '/summary', '/hub/recruit-candidates'])
    show(path, api('GET', path, null, { token: p.token }));
  show('recruit/open', api('POST', '/artists/recruit/open', null, { token: p.token }));
  show('admin', { status: 200, code: '', body: { t: !!admin() } });
  show('grant', grant(p.userId, 5000));
  show('control', adminApi('GET', '/ops/control'));
}
export function handleSummary(d) { return { stdout: caseSummary(d) }; }
