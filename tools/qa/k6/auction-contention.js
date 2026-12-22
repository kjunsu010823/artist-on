import http from 'k6/http';
import exec from 'k6/execution';
import { sleep } from 'k6';
import { Counter, Trend, Rate } from 'k6/metrics';

const config = JSON.parse(open(__ENV.AUCTION_INPUT));
const accepted = new Counter('bid_accepted');
const conflicts = new Counter('bid_conflict');
const unexpected = new Counter('bid_unexpected');
const durations = new Trend('bid_duration', true);
const arrival = new Trend('bid_send_offset', true);
const bidOk = new Rate('bid_expected_status');

export const options = {
  scenarios: { burst: { executor: 'per-vu-iterations', vus: config.players.length,
    iterations: 1, maxDuration: '3m' } },
  thresholds: { bid_expected_status: ['rate==1'] },
  summaryTrendStats: ['avg', 'min', 'med', 'p(90)', 'p(95)', 'p(99)', 'max'],
};
http.setResponseCallback(http.expectedStatuses(200, 409));
const waitUntil = t => sleep(Math.max(0, (t - Date.now()) / 1000));

export default function () {
  const player = config.players[exec.vu.idInTest - 1];
  const headers = { Authorization: 'Bearer ' + player.token, 'Content-Type': 'application/json' };
  for (const time of config.times) {
    waitUntil(time - 2500);
    const board = http.get(config.base + '/auctions', { headers, tags: { name: 'board' } });
    let body;
    try { body = board.json(); } catch (_) {}
    const lot = body && body.lots && body.lots[config.lotIndex];
    if (!lot || body.roundId !== config.roundId || lot.status !== 'OPEN') {
      unexpected.add(1); bidOk.add(false); continue;
    }
    const payload = JSON.stringify({ roundId: body.roundId, lotId: lot.id,
      amount: lot.minimumBid, expectedVersion: lot.version });
    waitUntil(time);
    arrival.add(Date.now() - time);
    const response = http.post(config.base + '/auctions/bids', payload,
      { headers, tags: { name: 'bid' }, timeout: '30s' });
    durations.add(response.timings.duration);
    let code = '';
    try { code = response.json('code') || ''; } catch (_) {}
    const isConflict = response.status === 409 &&
      ['BID_CHANGED', 'BID_ALREADY_LEADING', 'BID_BLOCKED', 'AUCTION_CLOSED'].includes(code);
    accepted.add(response.status === 200 ? 1 : 0);
    conflicts.add(isConflict ? 1 : 0);
    unexpected.add(response.status !== 200 && !isConflict ? 1 : 0);
    bidOk.add(response.status === 200 || isConflict);
    if (response.status !== 200) console.log('RESULT ' + response.status + ' ' + code);
  }
}
export function handleSummary(data) {
  return { [__ENV.AUCTION_SUMMARY]: JSON.stringify(data, null, 2) };
}
