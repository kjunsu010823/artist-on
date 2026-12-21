// Run only a new, private Compose project. The sole writable host mount holds reports.
import { play } from './play.mjs';
import { createHash, randomBytes } from 'node:crypto';
import { spawnSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import { setTimeout as sleep } from 'node:timers/promises';
import { fileURLToPath } from 'node:url';

const [jar, snapshot, guests, output, ...sizes] = process.argv.slice(2);
if (!output || sizes.some(n => !['500', '1000', '1500', '2000', '3000'].includes(n))) {
  throw Error('node run.mjs <bootJar> <dummy.sql> <guests.json> <new-output-directory> [500|1000|1500|2000|3000 ...]');
}
const plan = sizes.length ? sizes : ['500', '500', '500', '1000', '1000'];
const required = Math.max(...plan.map(Number));
const arm = process.env.LOAD_PLAY_ARM;
if (arm && (!['events','poll'].includes(arm) || plan.length !== 1 || ![1500,2000,3000].includes(required)))
  throw Error('Use one clean snapshot per arm and concurrency level');
const mode = arm ? 'local' : process.env.LOAD_RULES_MODE ?? 'off';
if (!['off', 'local', 'redis', 'redis-only'].includes(mode)) {
  throw Error('LOAD_RULES_MODE must be off, local, redis or redis-only.');
}
const direct = mode === 'redis-only';
const shared = mode === 'redis' || direct;
const folder = fileURLToPath(new URL('.', import.meta.url));
const cacheSql = mode === 'off' ? null : fs.readFileSync(
  path.resolve(folder, '../../src/server/src/main/resources/db/optional/game-config-cache.sql'));
const file = name => {
  if (!fs.statSync(name).isFile()) throw Error('Expected a regular file');
  return fs.realpathSync(name);
};
const project = 'artist-on-load-' + randomBytes(8).toString('hex');
function integerSetting(name, fallback, min) {
  const text = process.env[name] || String(fallback);
  if (!/^(0|[1-9]\d*)$/.test(text) || Number(text) < min || Number(text) > 2147483647)
    throw Error(name + ' must be an integer >= ' + min);
  return text;
}
const env = {
  ...process.env,
  SPRING_DATASOURCE_HIKARI_MAXIMUM_POOL_SIZE: integerSetting('SPRING_DATASOURCE_HIKARI_MAXIMUM_POOL_SIZE', 10, 1),
  GAME_HUD_WORKERS: integerSetting('GAME_HUD_WORKERS', 0, 0),
  LOAD_HUD_GOALS: arm ? "true" : "false",
  LOAD_DB_PASSWORD: randomBytes(32).toString('hex'),
  LOAD_ROOT_PASSWORD: randomBytes(32).toString('hex'),
  LOAD_RULES_MODE: mode,
  LOAD_REDIS_PASSWORD: shared ? randomBytes(32).toString('hex') : '',
  LOAD_METRICS_TOKEN: cacheSql ? randomBytes(32).toString('hex') : '',
  LOAD_UID: String(process.getuid?.() ?? 12345),
  LOAD_JAR: file(jar),
  LOAD_SNAPSHOT: file(snapshot),
  LOAD_GUESTS: file(guests),
  LOAD_OUTPUT: path.resolve(output),
};
// Check the largest round first, so a missing guest cannot invalidate a later round.
function readRoster() {
  let rows;
  try { rows = JSON.parse(fs.readFileSync(env.LOAD_GUESTS, 'utf8')); }
  catch { throw Error('A valid local guests.json is required.'); }
  if (!Array.isArray(rows) || rows.length < required) {
    throw Error('This plan requires at least ' + required + ' local guests.');
  }
  const users = new Map(), agencies = new Set(), keys = new Set();
  for (const row of rows.slice(0, required)) {
    const { userId, agencyId, guestKey } = row ?? {};
    if (!Number.isSafeInteger(userId) || userId < 1 || users.has(userId) ||
        !Number.isSafeInteger(agencyId) || agencyId < 1 || agencies.has(agencyId) ||
        typeof guestKey !== 'string' || !/^[A-Za-z0-9_-]{43}$/.test(guestKey) || keys.has(guestKey)) {
      throw Error('Each VU requires a distinct, valid local guest and agency.');
    }
    users.set(userId, agencyId + '\t' + createHash('sha256').update(guestKey).digest('hex'));
    agencies.add(agencyId);
    keys.add(guestKey);
  }
  return users;
}
const roster = readRoster();
fs.mkdirSync(env.LOAD_OUTPUT);
fs.writeFileSync(path.join(env.LOAD_OUTPUT, 'pool-settings.json'), JSON.stringify({
  requestedPoolSize: Number(env.SPRING_DATASOURCE_HIKARI_MAXIMUM_POOL_SIZE),
  requestedHudWorkers: Number(env.GAME_HUD_WORKERS),
  scenario: arm || 'burst', concurrency: plan.map(Number)
}, null, 2) + '\n');
const secrets = [env.LOAD_ROOT_PASSWORD, env.LOAD_DB_PASSWORD, env.LOAD_REDIS_PASSWORD, env.LOAD_METRICS_TOKEN]
  .filter(Boolean);
const redact = text => secrets.reduce((safe, secret) => safe.replaceAll(secret, '[redacted]'), text);
const compose = (args, log, input) => {
  const profile = shared ? ['--profile', 'redis'] : [];
  const processResult = spawnSync('docker', ['compose', '-p', project, '-f', 'compose.yaml', ...profile, ...args], {
    cwd: folder, env, input, windowsHide: true, encoding: 'utf8',
  });
  if (processResult.error) throw processResult.error;
  if (log) fs.writeFileSync(log, redact(processResult.stdout + processResult.stderr));
  if (processResult.status !== 0) {
    throw Error('Compose ' + args[0] + ' failed. ' + (log || redact(processResult.stderr).slice(-500)));
  }
  return processResult.stdout.trim();
};

function tcpCounters() {
  const rows = compose(['exec', '-T', 'api', 'cat', '/proc/net/netstat']).split(/\r?\n/);
  const [names, values] = rows.filter(row => row.startsWith('TcpExt:')).map(row => row.split(/\s+/));
  return Object.fromEntries(['ListenOverflows', 'ListenDrops', 'TCPReqQFullDrop', 'TCPSynRetrans'].map(key => {
    const value = Number(values[names.indexOf(key)]);
    if (!Number.isSafeInteger(value)) throw Error('Missing TCP counter ' + key);
    return [key, value];
  }));
}

// Save only named counters. Redis runs in this project's private network with one API.
function ruleCounters() {
  const raw = compose(['exec', '-T', 'api', 'sh', '-c',
    'curl -fsS --max-time 5 -H "Authorization: Bearer $MUSIC_TYCOON_METRICS_TOKEN" http://127.0.0.1:8080/actuator/prometheus']);
  const counters = {};
  for (const line of raw.split(/\r?\n/)) {
    const fields = /^game_rules_(local_hit|local_miss|db_load|redis_hit|redis_miss|redis_write|redis_error)_total(?:\{[^}]*\})?\s+(\S+)/.exec(line);
    if (fields) counters[fields[1]] = Number(fields[2]);
  }
  if (direct) {
    const stats = compose(['exec', '-T', 'redis', 'sh', '-c',
      'REDISCLI_AUTH="$REDIS_PASSWORD" redis-cli --raw INFO stats']);
    for (const line of stats.split(/\r?\n/)) {
      const fields = /^(keyspace_hits|keyspace_misses):(\d+)$/.exec(line);
      if (fields) counters[fields[1]] = Number(fields[2]);
    }
  }
  return counters;
}

function recordRules(base, before) {
  const after = ruleCounters();
  const delta = Object.fromEntries(Object.keys(before).map(key => [key, after[key] - before[key]]));
  fs.writeFileSync(base + '-rules.json', JSON.stringify({ mode, before, after, delta }, null, 2));
  const valid = Object.values(delta).every(v => Number.isSafeInteger(v) && v >= 0);
  // An earlier payout can already own a request's rule snapshot. Only eligible HUDs use Redis.
  const hits = direct
    ? delta.local_hit === 0 && delta.local_miss === 0 && delta.redis_hit > 0 &&
      delta.redis_hit === delta.keyspace_hits && delta.redis_miss === delta.keyspace_misses
    : delta.local_hit > 0;
  if (!valid || !hits || (shared && after.redis_error !== 0)) {
    throw Error('Check ' + base + '-rules.json for unexpected cache counters or Redis errors.');
  }
  return after;
}

async function waitForRules() {
  for (let i = 0; i < 7; i++) {
    const state = ruleCounters();
    const warmed = shared ? state.redis_write > 0 || state.redis_hit > 0 : state.db_load > 0;
    if (warmed && Number.isFinite(state.local_hit)) return state;
    if (i < 6) await sleep(500);
  }
  throw Error('Rule cache did not warm. Check the JAR, the optional SQL and the cache configuration.');
}

compose(['--profile', 'load', 'config', '--quiet']);
try {
  compose(['up', '--wait', '--wait-timeout', '240', '-d', 'db', ...(shared ? ['redis'] : [])]);
  // Send only validated numeric IDs. Never include keys or the query result in reports.
  const accounts = compose(['exec', '-T', 'db', 'sh', '-c',
    'MYSQL_PWD="$MYSQL_PASSWORD" mysql --batch --skip-column-names -u tester music_tycoon'],
    null, `SELECT u.id, a.id, u.provider_uid FROM user_account u JOIN agency a ON a.user_id = u.id
           WHERE u.provider = 'GUEST' AND u.status = 'ACTIVE' AND u.id IN (${[...roster.keys()].join(',')});`);
  for (const line of accounts.split(/\r?\n/)) {
    const [id, agency, hash] = line.split('\t');
    if (roster.get(Number(id)) === agency + '\t' + hash) roster.delete(Number(id));
  }
  if (roster.size) {
    throw Error(roster.size + ' of ' + required + ' guest records missing or mismatched in SQL snapshot.');
  }
  if (arm) {
    compose(['exec', '-T', 'db', 'sh', '-c',
      'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql --batch -u root music_tycoon'], null,
      fs.readFileSync(path.resolve(folder, '../../src/server/src/main/resources/db/optional/hud-goal-cache.sql')));
  }
  if (cacheSql) {
    compose(['exec', '-T', 'db', 'sh', '-c',
      'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql --batch -u root music_tycoon'], null, cacheSql);
  }
  // A fresh restore can leave nonempty history tables with zero estimated rows.
  const analysis = compose(['exec', '-T', 'db', 'sh', '-c',
    'MYSQL_PWD="$MYSQL_PASSWORD" mysql --batch -u tester music_tycoon'],
    path.join(env.LOAD_OUTPUT, 'restore-stats.tsv'), fs.readFileSync(path.join(folder, 'restore-stats.sql')));
  if (!analysis.includes('music_tycoon.training\tanalyze\tstatus\tOK') ||
      analysis.split(/\r?\n/).slice(1).some(row => !row.endsWith('\tstatus\tOK'))) {
    throw Error('Review restore-stats.tsv before running the load test.');
  }
  compose(['up', '--wait', '--wait-timeout', '240', '-d', 'api']);
  if (arm) {
    play({arm, vus: required, folder, guests: env.LOAD_GUESTS, output: env.LOAD_OUTPUT, compose});
  } else {
    let rules = cacheSql ? await waitForRules() : null;
    const limit = Number(compose(['exec', '-T', 'api', 'cat', '/proc/sys/net/core/somaxconn']));
    const queue = Number(compose(['exec', '-T', 'api', 'printenv', 'MUSIC_TYCOON_ACCEPT_COUNT']));
    if (limit < queue) console.warn('Linux somaxconn limits the requested backlog', { limit, queue });
    for (const [index, n] of plan.entries()) {
      if (index) await sleep(5000);
      const tag = (index + 1) + '-' + n;
      const base = path.join(env.LOAD_OUTPUT, tag);
      const before = tcpCounters();
      try {
        compose(['run', '--rm', '--no-deps', '-T', '-e', 'VUS=' + n,
          '-e', 'K6_WEB_DASHBOARD_EXPORT=/out/' + tag + '.html', 'k6',
          'run', '--no-usage-report', '--no-color', '--quiet',
          '--summary-export', '/out/' + tag + '.json', '/scripts/burst.k6.js'], base + '.txt');
      } finally {
        const after = tcpCounters();
        const delta = Object.fromEntries(Object.keys(before).map(k => [k, after[k] - before[k]]));
        fs.writeFileSync(base + '-tcp.json', JSON.stringify({ limit, queue, before, after, delta }, null, 2));
        console.log(tag, delta);
      }
      const { metrics } = JSON.parse(fs.readFileSync(base + '.json'));
      if (rules) rules = recordRules(base, rules);
      if (metrics.http_reqs.count !== Number(n) * 13 || metrics.http_req_failed.passes ||
          metrics.tcp_refused.count || metrics.checks.fails) throw Error('Check ' + base + '.txt');
      console.log('Requests', metrics.http_reqs.count, 'TCP refusals', metrics.tcp_refused.count);
    }
  }
} finally {
  compose(['down', '--volumes']);
}
