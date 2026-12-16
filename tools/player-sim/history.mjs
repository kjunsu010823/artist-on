// Fills a LOCAL test database with a month of made-up play: sign-ups, releases, gigs, auctions, money.
// Money always goes through the ledger, so every balance matches its last ledger row like in the real game.
// The app's own reports (sessions, screens, taps, errors, frame rates) and the server's traffic are made to match.
//   node history.mjs --container opsqa-db-1 [--days 30] [--users 420] [--trouble]
// --trouble plants a few suspicious accounts and one broken balance, to see the detectors and alerts work.
import { spawnSync } from 'node:child_process'
import { parseArgs } from 'node:util'
import { PHONES, versionAt, walk, weigh } from './app.mjs'

const { values: opt } = parseArgs({
  options: {
    container: { type: 'string' },
    days: { type: 'string', default: '30' },
    users: { type: 'string', default: '420' },
    seed: { type: 'string', default: '7' },
    trouble: { type: 'boolean', default: false },
  },
})
if (!opt.container) throw new Error('--container <name of a local MySQL container> is required')
const DAYS = Number(opt.days)
const USERS = Number(opt.users)
const password = process.env.MUSIC_TYCOON_DB_PASSWORD ?? 'music_tycoon_local'

function mysql(sql) {
  const run = spawnSync('docker', ['exec', '-i', '-e', 'MYSQL_PWD=' + password, opt.container, 'mysql', '-umusic_tycoon', '--default-character-set=utf8mb4', '-N', '-B', 'music_tycoon'], {
    input: "SET time_zone = '+00:00';\n" + sql,
    encoding: 'utf8',
    maxBuffer: 1 << 28,
  })
  if (run.status !== 0) throw new Error(run.stderr || 'mysql failed')
  return run.stdout.trim().split('\n').filter(Boolean).map((l) => l.split('\t'))
}

const [[agencies]] = mysql('SELECT COUNT(*) FROM agency')
if (Number(agencies) > 50) throw new Error(`This database already has ${agencies} agencies. Use an empty test database.`)

// ---- dice ----
let a = Number(opt.seed) >>> 0
const rnd = () => {
  a = (a + 0x6d2b79f5) | 0
  let t = Math.imul(a ^ (a >>> 15), 1 | a)
  t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296
}
const int = (from, to) => from + Math.floor(rnd() * (to - from + 1))
const pick = (list) => list[Math.floor(rnd() * list.length)]
const weighted = (weights) => {
  let x = rnd() * weights.reduce((s, w) => s + w, 0)
  return weights.findIndex((w) => (x -= w) < 0)
}

// ---- the game's own rows ----
const sessions = mysql('SELECT id, code, name FROM session ORDER BY id').map(([id, code, name]) => ({ id: Number(id), code, name }))
const genres = mysql('SELECT id, code FROM genre WHERE released ORDER BY sort_order').map(([id, code]) => ({
  id: Number(id),
  code,
  slots: mysql(`SELECT session_id FROM genre_session WHERE genre_id = ${id} ORDER BY slot_order`).map(([s]) => Number(s)),
  songs: mysql(`SELECT id, required_score, required_revenue FROM song WHERE genre_id = ${id} ORDER BY unlock_order`).map((r) => r.map(Number)),
}))
const gigs = mysql('SELECT id, kind, COALESCE(session_id, 0), required_rank, minutes, pay, exp_gain FROM gig').map(([id, kind, ...n]) => {
  const [session, rank, minutes, pay, exp] = n.map(Number)
  return { id: Number(id), kind, session, rank, minutes, pay, exp }
})
const config = Object.fromEntries(mysql('SELECT `key`, `value` FROM game_config'))
const list = (key) => config[key].split(',').map(Number)
const C = {
  cost: list('production.cost'), minutes: list('production.minutes'), base: list('score.base')[0], bonus: list('score.rank.bonus'),
  point: list('revenue.per.point')[0], step: list('agency.revenue.step')[0], ranks: list('artist.rank.exp'), levels: list('agency.level.exp'),
  recruitC: list('artist.recruit.c.cost'), recruitB: list('artist.recruit.b.cost'), capacity: list('facility.office.capacity'),
  trainCost: list('training.cost')[0], trainExp: list('training.exp')[0], trainMs: list('training.seconds')[0] * 1000, start: list('agency.start.currency')[0],
  rooms: { OFFICE: 'facility.office', PRACTICE: 'facility.practice', STUDIO: 'facility.studio' },
}
const rankOf = (exp) => C.ranks.filter((need) => exp >= need).length - 1

// ---- time: everything is UTC milliseconds, days are Korean days ----
const MIN = 60_000
const DAY = 86_400_000
const KST = 9 * 3_600_000
const now = Date.now()
const today = Math.floor((now + KST) / DAY) * DAY - KST
const stamp = (ms) => new Date(ms).toISOString().slice(0, 19).replace('T', ' ')
const kday = (ms) => new Date(ms + KST).toISOString().slice(0, 10)
const HOURS = [5, 3, 2, 1, 1, 1, 2, 4, 6, 6, 6, 7, 10, 9, 7, 7, 8, 9, 12, 15, 17, 18, 16, 10]

// ---- tables ----
const rows = {}
const ids = {}
const add = (table, row) => {
  ids[table] = (ids[table] ?? 100_000) + 1
  ;(rows[table] ??= []).push({ id: ids[table], ...row })
  return ids[table]
}
const ledger = []

const FRONT = ['별빛', '새벽', '파랑', '달밤', '바람', '노을', '푸른', '작은', '하얀', '초록', '여름', '겨울', '첫눈', '구름', '은하', '골목', '옥상', '지하', '네온', '레몬', '고래', '여우', '사월', '안개', '종이', '유리']
const BACK = ['기획', '사운드', '뮤직', '레코드', '스튜디오', '엔터', '음반', '컴퍼니', '하우스', '랩', '공방', '웨이브']
const PEOPLE = ['세이지', '플럼', '네이비', '루미', '모리', '라온', '소율', '하진', '유리', '다온', '주원', '겨울', '이솔', '여름', '은재', '지안', '수현', '연우']
const taken = new Set()
const agencyName = () => {
  for (;;) {
    const name = pick(FRONT) + pick(BACK) + (taken.size > 200 && rnd() < 0.5 ? int(2, 99) : '')
    if (!taken.has(name)) return taken.add(name), name
  }
}

// ---- one player ----
function money(p, at, delta, reason, type, ref) {
  if (p.balance + delta < 0) return false
  p.balance += delta
  ledger.push({ agency: p.agency, at, delta, after: p.balance, reason, type, ref })
  return true
}
const level = (p) => C.levels.filter((need) => p.exp >= need).length

function hire(p, at, name, grade, main, exp, limit, origin = 'RECRUIT') {
  const id = add('artist', { owner_agency_id: p.agency, name, origin, potential_grade: grade, status: 'IDLE', created_at: at })
  const skills = Object.fromEntries(sessions.map((s) => [s.id, { exp: s.id === main ? exp : int(0, 30), limit: s.id === main ? limit : int(1, 2) }]))
  const artist = { id, main, skills, free: at }
  p.artists.push(artist)
  return artist
}

function born(at) {
  const google = rnd() < 0.28
  const user = add('user_account', { provider: google ? 'GOOGLE' : 'GUEST', provider_uid: 'history-' + (ids.user_account ?? 100_000), status: 'ACTIVE', last_login_at: at, created_at: at })
  const p = { user, at, clock: at, balance: 0, exp: 0, artists: [], rooms: { OFFICE: 1, PRACTICE: 1, STUDIO: 1 }, unlocked: genres.map(() => 0), recent: [], love: rnd() ** 1.6, phone: weigh(PHONES, rnd), patience: rnd(), agency: 0, logins: new Set() }
  if (rnd() < 0.07) {
    session(p, at, 0.3 + rnd() * 1.5, true, true)
    return p // left before making an agency
  }
  p.agency = add('agency', { user_id: user, name: agencyName(), game_started_at: at + MIN, created_at: at + MIN })
  p.row = rows.agency.at(-1)
  for (const type of Object.keys(C.rooms)) add('facility', { agency_id: p.agency, type, level: 1, created_at: at + MIN })
  money(p, at + MIN, C.start, 'START_FUNDS', 'agency', p.agency)
  p.clock = at + 2 * MIN
  if (rnd() < 0.94) hire(p, p.clock, '하람', 'A', sessions[0].id, C.ranks[1], 3)
  return p
}

/** What the app reported during one visit. Single events only for the last two weeks: they are many. */
function session(p, start, minutes, first, stuckAtLogin) {
  const daysAgo = (now - start) / DAY
  const version = versionAt(daysAgo, p.patience)
  const made = walk({ random: rnd, phone: p.phone, version, minutes: Math.min(minutes, (now - MIN - start) / MIN), first, stuckAtLogin })
  const count = (kind) => made.events.filter((e) => e.kind === kind).length
  const id = add('play_session', {
    client_key: Array.from({ length: 32 }, () => Math.floor(rnd() * 16).toString(16)).join(''), user_id: p.user,
    platform: p.phone[2].startsWith('iOS') ? 'ios' : 'android', app_version: version, device: p.phone[1], os: p.phone[2],
    started_at: start, last_at: start + made.playMs, play_ms: made.playMs, foreground: 0, screen: made.screen, last_seq: made.events.length,
    screens: count('SCREEN'), taps: count('TAP'), api_errors: count('API_ERROR'), exceptions: count('EXCEPTION'), crashed: made.crashed ? 1 : 0, start_ms: made.start,
  })
  if (daysAgo < 14) for (const e of made.events) (rows.play_event ??= []).push({ session_id: id, ...e, at: start + e.at })
}

function play(p, start, minutes) {
  const first = !p.logins.size
  p.clock = Math.max(p.clock, start)
  if (p.agency) session(p, first ? p.at : p.clock, minutes, first)
  const day = kday(p.clock)
  if (!p.logins.has(day)) {
    p.logins.add(day)
    add('login_history', { user_id: p.user, login_date: day, first_login_at: p.clock })
  }
  const account = rows.user_account[p.user - 100_001]
  account.last_login_at = p.clock
  const end = Math.min(p.clock + minutes * MIN, now - MIN)
  while (p.agency && p.artists.length && p.clock < end) {
    const t = p.clock
    const size = p.artists.length
    const lv = level(p)
    if (size < C.capacity[p.rooms.OFFICE - 1] && rnd() < 0.5) {
      const b = lv >= 2 && rnd() < 0.35
      const cost = (b ? C.recruitB : C.recruitC)[size - 1]
      if (cost && money(p, t, -cost, 'RECRUIT_COST', 'recruit_candidate', 0)) {
        const want = genres[rnd() < 0.7 ? 0 : 1].slots
        hire(p, t, PEOPLE[(p.user + size) % PEOPLE.length], b ? 'B' : 'C', want.find((s) => !p.artists.some((x) => x.main === s)) ?? pick(want), b ? 120 : 60, b ? 3 : 2)
        p.clock += MIN
        continue
      }
    }
    const room = pick(['OFFICE', 'OFFICE', 'PRACTICE', 'STUDIO'])
    const next = p.rooms[room]
    const price = next < 3 && lv >= list(C.rooms[room] + '.requiredLevel')[next] ? list(C.rooms[room] + '.cost')[next] : 0
    if (price && p.balance > price * 1.1 && rnd() < 0.5) {
      const facility = rows.facility.find((f) => f.agency_id === p.agency && f.type === room)
      money(p, t, -price, 'FACILITY_UPGRADE', 'facility', facility.id)
      facility.level = ++p.rooms[room]
      p.clock += MIN
      continue
    }
    for (const artist of p.artists.filter((x) => x.free <= t)) {
      const skill = artist.skills[artist.main]
      if (rnd() < 0.16 && rankOf(skill.exp) < skill.limit && money(p, t, -C.trainCost, 'TRAINING_COST', 'training', 0)) {
        const after = skill.exp + C.trainExp
        add('training', { artist_id: artist.id, session_id: artist.main, before_exp: skill.exp, exp_gain: C.trainExp, after_exp: after, cost: C.trainCost, started_at: t, ends_at: t + C.trainMs, status: 'COMPLETED' })
        skill.exp = after
        artist.free = t + C.trainMs
      } else if (rnd() < (p.balance < 400 ? 0.4 : 0.1)) {
        const gig = pick(gigs.filter((g) => (!g.session || g.session === artist.main) && rankOf(skill.exp) >= g.rank))
        const done = t + gig.minutes * MIN
        if (done < end) {
          const id = add('gig_assignment', { agency_id: p.agency, artist_id: artist.id, gig_id: gig.id, pay: gig.pay, started_at: t, ends_at: done, status: 'DONE', paid_at: done, exp_gain: gig.exp, agency_exp: 10, awarded_exp: gig.exp })
          p.later = [...(p.later ?? []), { at: done, pay: gig.pay, id, artist, gig }]
          artist.free = done
        }
      }
    }
    release(p, end)
    // Gigs that ended meanwhile pay before anything later is bought.
    p.later = (p.later ?? []).sort((x, y) => x.at - y.at)
    while (p.later.length && p.later[0].at <= p.clock) settle(p, p.later.shift())
  }
  for (const gig of (p.later ?? []).sort((x, y) => x.at - y.at)) {
    p.clock = Math.max(p.clock, gig.at)
    settle(p, gig)
  }
  p.later = []
}

function settle(p, { pay, id, artist, gig }) {
  money(p, p.clock, pay, 'GIG_PAY', 'gig_assignment', id)
  if (gig.session) artist.skills[gig.session].exp += gig.exp
  p.exp += 10
}

const size = (p) => p.artists.length

function release(p, end) {
  const g = rnd() < (p.user % 4 ? 0.68 : 0.35) ? 0 : 1
  const genre = genres[g]
  const free = p.artists.filter((x) => x.free <= p.clock)
  const cast = []
  for (const slot of genre.slots) {
    const best = free.filter((x) => !cast.some((c) => c.artist === x)).sort((x, y) => y.skills[slot].exp - x.skills[slot].exp)[0]
    if (best) cast.push({ slot, artist: best, rank: Math.min(rankOf(best.skills[slot].exp), best.skills[slot].limit) })
  }
  const parts = cast.length
  const first = !p.releases
  const cost = first ? 0 : C.cost[parts - 1]
  const at = p.clock
  const done = at + (first ? 10_000 : C.minutes[parts - 1] * MIN * [1, 0.8, 0.6][p.rooms.STUDIO - 1])
  const patient = !first && parts < 4 && size(p) >= 4 && p.balance > 350 && rnd() < 0.85
  if (!parts || patient || done > end || (cost && !money(p, at, -cost, 'PRODUCTION_COST', 'production', (ids.production ?? 100_000) + 1))) {
    p.clock += int(3, 9) * MIN
    return
  }
  const song = genre.songs[Math.min(p.unlocked[g], genre.songs.length - 1)]
  const cancelled = !first && rnd() < 0.03
  const production = add('production', { agency_id: p.agency, genre_id: genre.id, target_song_id: song[0], status: cancelled ? 'CANCELLED' : 'RELEASED', cost, started_at: at, ends_at: done })
  cast.forEach((c) => (rows.production_slot ??= []).push({ production_id: production, session_id: c.slot, artist_id: c.artist.id, rank_snapshot: c.rank }))
  if (cancelled) {
    p.clock = at + MIN
    money(p, p.clock, Math.floor(cost / 2), 'PRODUCTION_REFUND', 'production', production)
    return
  }
  const when = done + int(5, 90) * 1000
  p.recent = p.recent.filter((r) => when - r.at < 20 * MIN)
  const score = cast.reduce((s, c) => s + C.base + C.bonus[c.rank], 0)
  const penalty = Math.min(0.3, 0.1 * p.recent.filter((r) => r.g === g).length)
  const revenue = Math.floor(score * C.point * (1 + C.step * (level(p) - 1)) * (1 - penalty) + 1e-6)
  const passed = p.unlocked[g] < genre.songs.length && parts === 4 && score >= song[1] && revenue >= song[2]
  const id = add('release', { production_id: production, agency_id: p.agency, genre_id: genre.id, cover_key: `covers/${genre.code.toLowerCase()}/${int(1, 5)}`, filled_sessions: parts, score, revenue, unlock_passed: passed ? 1 : 0, released_at: when })
  money(p, when, revenue, 'RELEASE_REVENUE', 'release', id)
  p.releases = (p.releases ?? 0) + 1
  p.recent.push({ at: when, g })
  p.exp += score
  cast.forEach((c) => (c.artist.skills[c.slot].exp += 20))
  if (passed) {
    p.unlocked[g]++
    ;(rows.unlocked_song ??= []).push({ agency_id: p.agency, song_id: song[0], release_id: id, unlocked_at: when })
    if (p.unlocked.every((n, i) => n >= genres[i].songs.length)) p.row.true_ending_at = when
  }
  if (first) p.row.tutorial_done_at = when
  p.clock = when + int(10, 120) * 1000
}

// ---- an auction round: three lots, every agency leads at most one, losers get their money back by mail ----
function auction(opens, players) {
  const bidders = players.filter((p) => p.agency && p.balance > 700 && p.clock < opens && opens - p.clock < 3 * DAY && rnd() < 0.55).slice(0, 14)
  const late = bidders.length > 4 ? int(0, 3) : 0
  const round = add('auction_round', { opens_at: opens, closes_at: opens + (600 + 30 * late) * 1000, status: 'CLOSED', extend_count: late })
  const mains = [...sessions].sort(() => rnd() - 0.5)
  const lots = [0, 1, 2].map((i) => {
    const grade = 'SAB'[weighted([20, 50, 30])]
    const start = Number(config['auction.start.' + grade])
    const artist = add('artist', { owner_agency_id: null, name: pick(['윤', '서', '남', '신', '진', '류', '백', '오']) + pick(['도윤', '정우', '유나', '하린', '시우', '가람', '해솔', '민서']), origin: 'AUCTION', potential_grade: grade, status: 'DISCARDED', created_at: opens })
    const lot = add('auction_lot', { round_id: round, artist_id: artist, main_session_id: mains[i].id, start_price: start, current_price: start, status: 'UNSOLD', version: 0 })
    return { lot, grade, price: start, top: null, row: rows.auction_lot.at(-1), artist: rows.artist.at(-1), main: mains[i].id }
  })
  let t = opens + int(5, 40) * 1000
  for (let turn = 0; turn < bidders.length * 3 && t < opens + 590_000; turn++) {
    const p = pick(bidders)
    const target = pick(lots)
    if (target.top?.p === p || lots.some((l) => l.top?.p === p)) continue
    const amount = target.top ? target.price + Math.max(50, Math.ceil(target.price * 0.05)) + (rnd() < 0.3 ? 100 : 0) : target.price
    if (amount > p.balance * 0.75) continue
    const bid = add('bid', { lot_id: target.lot, round_id: round, agency_id: p.agency, amount, status: 'TOP', created_at: t })
    money(p, t, -amount, 'BID_HOLD', 'bid', bid)
    p.clock = t
    if (target.top) {
      target.top.row.status = 'OUTBID'
      target.top.row.outbid_at = t
      const back = t + int(20, 600) * 1000
      const mail = add('mail', { agency_id: target.top.p.agency, type: 'AUCTION_REFUND', title: '경매 입찰금 반환', currency_amount: target.top.amount, source_type: 'BID', source_id: target.top.row.id, claimed_at: back, created_at: t })
      target.top.p.refunds = [...(target.top.p.refunds ?? []), { back, amount: target.top.amount, mail }]
    }
    target.top = { p, amount, row: rows.bid.at(-1) }
    target.price = amount
    target.row.current_price = amount
    target.row.version++
    t += int(6, 70) * 1000
  }
  for (const p of bidders) {
    for (const r of (p.refunds ?? []).sort((x, y) => x.back - y.back)) {
      p.clock = Math.max(p.clock, r.back)
      money(p, p.clock, r.amount, 'MAIL_CLAIM', 'mail', r.mail)
    }
    p.refunds = []
  }
  for (const l of lots) {
    if (!l.top) continue
    const { p } = l.top
    l.top.row.status = 'WON'
    Object.assign(l.row, { status: 'SOLD', winner_agency_id: p.agency, top_bid_id: l.top.row.id })
    Object.assign(l.artist, { owner_agency_id: p.agency, status: 'IDLE' })
    const skills = Object.fromEntries(sessions.map((s) => [s.id, { exp: s.id === l.main ? (l.grade === 'S' ? 480 : 120) : int(0, 60), limit: s.id === l.main || l.grade !== 'B' ? int(2, 3) : int(1, 2) }]))
    p.artists.push({ id: l.artist.id, main: l.main, skills, free: opens })
  }
}

// ---- the month, in order ----
const players = []
const queue = []
const first = today - (DAYS - 1) * DAY
for (let d = 0; d < DAYS; d++) {
  const day = first + d * DAY
  const weekend = [0, 6].includes(new Date(day + KST).getUTCDay())
  const launch = d < 3 ? 2.2 : d > DAYS - 8 && d < DAYS - 4 ? 1.8 : 1 // opening days and one later push
  const births = Math.round((USERS / DAYS) * 0.82 * launch * (weekend ? 1.35 : 0.9) * (0.75 + rnd() * 0.5))
  for (let i = 0; i < births; i++) queue.push({ at: day + weighted(HOURS) * 60 * MIN + int(0, 59) * MIN, born: true })
  for (const hour of list('auction.hours')) if (d < DAYS - 1) queue.push({ at: day + hour * 60 * MIN, auction: true })
}
queue.sort((x, y) => x.at - y.at)
while (queue.length) {
  const e = queue.shift()
  if (e.at > now - 10 * MIN) continue
  if (e.auction) auction(e.at, players)
  else if (e.born) {
    const p = born(e.at)
    players.push(p)
    play(p, e.at, 15 + 90 * p.love * rnd())
    for (let n = 1; e.at + n * DAY < now; n++) {
      const come = Math.min(0.96, (0.3 + 1.05 * p.love) * n ** -(0.62 - 0.5 * p.love))
      if (rnd() > come) continue
      const day = today + (Math.floor((e.at - today) / DAY) + n) * DAY
      const visit = { at: day + weighted(HOURS) * 60 * MIN + int(0, 59) * MIN, p }
      if (visit.at > e.at + 4 * 60 * MIN) {
        const i = queue.findIndex((x) => x.at > visit.at)
        queue.splice(i < 0 ? queue.length : i, 0, visit)
      }
    }
  } else if (e.p.clock < e.at) play(e.p, e.at, 8 + 55 * e.p.love * rnd() + 12 * rnd())
}

// ---- final state ----
for (const p of players)
  if (p.agency) {
    Object.assign(p.row, { level: level(p), exp: p.exp, currency: p.balance })
    for (const artist of p.artists)
      for (const s of sessions) (rows.artist_skill ??= []).push({ artist_id: artist.id, session_id: s.id, exp: artist.skills[s.id].exp, limit_rank: artist.skills[s.id].limit })
  }

// ---- server history: one row a minute, and the same requests split up, five minutes a row ----
const from = Math.floor((now - DAYS * DAY) / MIN)
const open = new Float64Array(Math.floor(now / MIN) - from + 2)
for (const s of rows.play_session)
  for (let m = Math.max(0, Math.floor(s.started_at / MIN) - from); m <= Math.floor(s.last_at / MIN) - from + 4; m++) if (m < open.length) open[m]++
const share = (daysAgo) => {
  const list = new Map()
  for (let i = 0; i < 40; i++) {
    const name = (i % 4 ? 'android ' : 'ios ') + versionAt(daysAgo, (i + 0.5) / 40)
    list.set(name, (list.get(name) ?? 0) + 1 / 40)
  }
  return [...list]
}
/** [share of requests, kilobytes per answer] */
const CHANNELS = { HUB: [0.36, 0.6], STUDIO: [0.21, 2.4], TRAINING: [0.1, 2.9], GIG: [0.09, 6.2], RECRUIT: [0.07, 1.8], AUCTION: [0.06, 1.9], MAIL: [0.06, 0.9], FACILITY: [0.03, 0.6], ACCOUNT: [0.02, 0.3] }
const auctions = list('auction.hours')
rows.ops_traffic = []
let sum = { requests: 0, refused: 0, broken: 0, p95: 0 }
rows.ops_minute = []
let heap = 180
for (let t = from * MIN; t < now - 5 * MIN; t += MIN) {
  const online = open[t / MIN - from]
  const requests = Math.round(online * (9 + rnd() * 5) + rnd() * 8)
  const spike = rnd() < 0.002 ? 5 : 1
  heap = heap > 380 ? 170 : heap + rnd() * 3
  const p50 = 4 + rnd() * 2 + online / 12
  rows.ops_minute.push({ minute_at: t, instance: 'history', requests, client_errors: Math.round(requests * 0.018 * rnd()), server_errors: spike > 1 ? int(1, 4) : 0, p50_ms: p50, p95_ms: (p50 * 4.2 + rnd() * 14) * spike, p99_ms: (p50 * 8 + rnd() * 40) * spike, sql_count: requests * 6, online, heap_mb: Math.round(heap), cpu: Math.min(0.9, 0.03 + requests / 4000 + rnd() * 0.02), db_active: Math.min(10, Math.round(requests / 400)) })
  const minute = rows.ops_minute.at(-1)
  sum = { requests: sum.requests + requests, refused: sum.refused + minute.client_errors, broken: sum.broken + minute.server_errors, p95: Math.max(sum.p95, minute.p95_ms) }
  if ((t / MIN) % 5 || !sum.requests) continue
  const split = (dim, name, part, kilobytes, refused, broken) => {
    const n = Math.round(sum.requests * part)
    if (n) rows.ops_traffic.push({ minute_at: t, instance: 'history', dim, name, requests: n, client_errors: refused, server_errors: broken, p95_ms: sum.p95 * (0.8 + rnd() * 0.3), bytes_in: n * 90, bytes_out: Math.round(n * kilobytes * 1024) })
  }
  const hour = new Date(t + KST).getUTCHours()
  const worst = pick(Object.keys(CHANNELS))
  for (const [name, [part, kilobytes]] of Object.entries(CHANNELS))
    split('CHANNEL', name, name === 'AUCTION' && auctions.includes(hour) ? part * 3 : part * (0.85 + rnd() * 0.3), kilobytes, Math.round(sum.refused * part), name === worst ? sum.broken : 0)
  for (const [name, part] of share((now - t) / DAY)) split('CLIENT', name, part, 2, Math.round(sum.refused * part), name.endsWith('0.9') ? sum.broken : 0)
  split('STATUS', '200', 0.957, 2, 0, 0)
  split('STATUS', '201', 0.025, 0.3, 0, 0)
  for (const [name, n] of [['409', sum.refused * 0.6], ['401', sum.refused * 0.25], ['404', sum.refused * 0.15]]) split('STATUS', name, n / sum.requests, 0.1, Math.round(n), 0)
  split('STATUS', '500', sum.broken / sum.requests, 0.1, 0, sum.broken)
  sum = { requests: 0, refused: 0, broken: 0, p95: 0 }
}

// ---- trouble ----
const after = []
if (opt.trouble) {
  const rich = players.filter((p) => p.agency && p.releases > 8)
  const [cheat, spike, broken] = [rich[3], rich[9], rich[14]]
  const t = now - 4 * MIN
  const production = add('production', { agency_id: cheat.agency, genre_id: genres[0].id, target_song_id: genres[0].songs[0][0], status: 'RELEASED', cost: 320, started_at: t - 6 * MIN, ends_at: t })
  const id = add('release', { production_id: production, agency_id: cheat.agency, genre_id: genres[0].id, cover_key: 'covers/ballad/1', filled_sessions: 4, score: 71, revenue: 48_000, unlock_passed: 0, released_at: t })
  money(cheat, t, 48_000, 'RELEASE_REVENUE', 'release', id)
  cheat.row.currency = cheat.balance
  for (let i = 0; i < 70; i++) money(spike, now - (40 - i * 0.5) * MIN, 480, 'GIG_PAY', 'gig_assignment', 0)
  spike.row.currency = spike.balance
  after.push(`UPDATE agency SET currency = currency + 5000 WHERE id = ${broken.agency};`)
}

ledger.sort((x, y) => x.at - y.at)
rows.currency_ledger = ledger.map((l, i) => ({ id: 100_001 + i, agency_id: l.agency, delta: l.delta, balance_after: l.after, reason: l.reason, ref_type: l.type, ref_id: l.ref, created_at: l.at }))

// ---- write ----
const TIME = /(_at|^at)$/
const precise = (ms) => new Date(ms).toISOString().slice(0, 23).replace('T', ' ')
const quote = (key, v) => (v === null || v === undefined ? 'NULL' : TIME.test(key) ? `'${v % 1000 ? precise(v) : stamp(v)}'` : typeof v === 'number' ? String(v) : `'${String(v).replace(/'/g, "''")}'`)
const ORDER = ['user_account', 'agency', 'facility', 'login_history', 'artist', 'artist_skill', 'training', 'gig_assignment', 'production', 'production_slot', 'release', 'unlocked_song', 'auction_round', 'auction_lot', 'bid', 'mail', 'currency_ledger', 'ops_minute', 'ops_traffic', 'play_session', 'play_event']
let sql = 'SET foreign_key_checks = 0; SET autocommit = 0;\n'
for (const table of ORDER) {
  const all = rows[table] ?? []
  const keys = [...new Set(all.flatMap((r) => Object.keys(r)))]
  for (let i = 0; i < all.length; i += 500)
    sql += `INSERT INTO \`${table}\` (${keys.map((k) => '`' + k + '`').join(', ')}) VALUES\n${all.slice(i, i + 500).map((r) => `(${keys.map((k) => quote(k, r[k])).join(', ')})`).join(',\n')};\n`
  console.log(table.padEnd(18), all.length)
}
mysql(sql + after.join('\n') + '\nCOMMIT;')
console.log('done:', players.length, 'users over', DAYS, 'days')
