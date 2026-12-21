import fs from 'node:fs';
import path from 'node:path';

// Repeatable weighted actions for the offline test cohort. No names, keys or account numbers in the output.
export function allocateActions(guests, eligible) {
  const actions = guests.map((g, i) =>
    ['training','training','gig','resume','resume','return','idle','idle','idle','idle'][i % 10]);
  for (let i = 0; i < actions.length; i++) {
    if (!['training','gig'].includes(actions[i]) || eligible.has(guests[i].agencyId)) continue;
    const start = Math.floor(i / 500) * 500;
    const j = actions.findIndex((v, n) =>
      n >= start && n < start + 500 && v === 'idle' && eligible.has(guests[n].agencyId));
    if (j < 0) throw Error('Insufficient free, trainable artists in block ' + start);
    [actions[i], actions[j]] = [actions[j], actions[i]];
  }
  return actions;
}

export function play({arm, vus, folder, guests, output, compose}) {
  // TS-054 fixture thresholds are 0,120,480,1200 and the training price is 50.
  const mysql = (text, log) => compose(['exec','-T','db','sh','-c',
    'MYSQL_PWD="$MYSQL_PASSWORD" mysql --batch --skip-column-names -u tester music_tycoon'], log, text);
  const fromFile = name => fs.readFileSync(path.join(folder, name), 'utf8');
  const eligible = new Set(mysql(`SELECT DISTINCT a.id FROM agency a
      JOIN artist r ON r.owner_agency_id=a.id AND r.status='IDLE'
      JOIN artist_skill s ON s.artist_id=r.id WHERE a.currency>=50
      AND s.exp < CASE s.limit_rank WHEN 0 THEN 119 WHEN 1 THEN 479 WHEN 2 THEN 1199 ELSE 2147483647 END;`)
    .split(/\s+/).map(Number));
  const actions = allocateActions(JSON.parse(fs.readFileSync(guests, 'utf8')).slice(0, vus), eligible);
  fs.writeFileSync(path.join(output, 'actions.json'), JSON.stringify(actions));
  // Keep the real run script unchanged. Mount the private guest fixture only inside the generator.
  fs.writeFileSync(path.join(output, 'play.k6.js'), fromFile('play.k6.js').replace("open('./guests.json')", "open('/scripts/guests.json')"));
  const internal = compose(['exec','-T','api','hostname','-i']).split(/\s+/)[0];
  const run = (n,tag) => compose(['run','--rm','--no-deps','-T',
    '-e','RETRY_HUD='+(process.env.LOAD_RETRY_HUD==='1'?'1':'0'),
    '-e','VUS='+n,'-e','ARM='+arm,'-e','BASE_URL=http://'+internal+':8080',
    '-e','K6_WEB_DASHBOARD_EXPORT=/out/'+tag+'.html','k6','run','--no-usage-report','--no-color','--quiet',
    '--summary-export','/out/'+tag+'.json','/out/play.k6.js'],path.join(output,tag+'.txt'));
  run(50, 'warmup');
  if (arm === 'events') {
    if (mysql('SELECT COUNT(*) FROM settlement_history;') !== '0') throw Error('Need fresh settlement data');
    mysql(fromFile('idle-seed.sql'), path.join(output, 'seed.tsv'));
  }
  try {
    run(vus, arm+'-'+vus);
  } finally {
    const n = mysql(`SELECT COUNT(*) FROM agency a LEFT JOIN (
      SELECT agency_id, SUM(delta) AS net, MAX(id) AS last_id FROM currency_ledger GROUP BY agency_id
    ) r ON r.agency_id=a.id LEFT JOIN currency_ledger l ON l.id=r.last_id
    WHERE r.net IS NULL OR r.net <> a.currency OR l.balance_after <> a.currency;`, path.join(output,'mismatches.tsv'));
    if (n !== '0') throw Error('Ledger does not reconcile');
    if (arm === 'events') {
      const report = mysql(fromFile('idle-check.sql'), path.join(output, 'idle-check.tsv'));
      if (!/\r?\n0\r?\n0\r?\n0$/.test(report)) throw Error('Idle history does not reconcile');
    }
  }
}
