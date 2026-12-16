// Virtual players that use the real player API, so the console has live traffic to show.
//   node play.mjs [--api http://127.0.0.1:18080] [--players 40] [--minutes 10] [--pace 1] [--flood]
// --flood adds one player that hammers the API, to see the request-rate detector work.
// Accounts and records it makes are real rows: run it against a test server only.
import { parseArgs } from 'node:util'
import { LiveApp, secondsOn } from './app.mjs'

const { values: opt } = parseArgs({
  options: {
    api: { type: 'string', default: 'http://127.0.0.1:18080' },
    players: { type: 'string', default: '40' },
    minutes: { type: 'string', default: '10' },
    pace: { type: 'string', default: '1' },
    flood: { type: 'boolean', default: false },
    'allow-remote': { type: 'boolean', default: false },
  },
})
const host = new URL(opt.api).hostname
if (!['127.0.0.1', 'localhost', '[::1]'].includes(host) && !opt['allow-remote'])
  throw new Error(`${host} is not this computer. Add --allow-remote only for a test server you own.`)

const END = Date.now() + Number(opt.minutes) * 60_000
const PACE = Number(opt.pace)
const sleep = (ms) => new Promise((r) => setTimeout(r, ms / PACE))
const rnd = (n) => Math.floor(Math.random() * n)
const pick = (list) => list[rnd(list.length)]
const alive = () => Date.now() < END

const tally = { requests: 0, refused: 0, broken: 0, signups: 0, releases: 0, unlocks: 0, hires: 0, trainings: 0, gigs: 0, upgrades: 0, bids: 0 }
const problems = new Map()

class Player {
  constructor(n) {
    this.n = n
    this.eager = 0.3 + Math.random() * 0.7
    this.app = new LiveApp(async (report) => !!(this.token && (await this.call('POST', '/telemetry', report, true))))
  }

  /** Opens screens one after another, like a finger would. */
  async visit(...screens) {
    for (const screen of screens) {
      this.app.open(screen)
      await sleep(secondsOn(screen) * (60 + rnd(140)))
      if (Math.random() < 0.7) this.app.tap()
    }
  }

  async call(method, path, body, quiet) {
    if (!quiet) tally.requests++
    const sent = performance.now()
    try {
      const res = await fetch(opt.api + '/api/v1' + path, {
        method,
        headers: { 'Content-Type': 'application/json', 'X-App': this.app.header, ...(this.token ? { Authorization: 'Bearer ' + this.token } : {}) },
        body: body ? JSON.stringify(body) : undefined,
      })
      const text = await res.text()
      const data = text ? JSON.parse(text) : {}
      if (!quiet) this.app.answered(method, path, res.status, performance.now() - sent, data.code ?? '')
      if (res.ok) return data
      res.status >= 500 ? tally.broken++ : tally.refused++
      const key = `${res.status} ${method} ${path.replace(/\d+/g, '{id}')} ${data.code ?? ''}`
      problems.set(key, (problems.get(key) ?? 0) + 1)
      if (res.status === 401) this.token = null
    } catch (e) {
      tally.broken++
      problems.set(e.message, (problems.get(e.message) ?? 0) + 1)
      await sleep(3000)
    }
    return null
  }

  async signUp() {
    this.app.open('Login')
    const session = this.key ? await this.call('POST', '/auth/guest/session', { guestKey: this.key }) : await this.call('POST', '/auth/guest')
    if (!session) return false
    this.token = session.accessToken
    if (session.guestKey) this.key = session.guestKey
    if (session.hasAgency) return true
    tally.signups++
    await sleep(800 + rnd(2500))
    const name = pick(['가상', '연습', '시험', '모의']) + pick(['밴드', '기획', '음반', '공방']) + rnd(9999)
    if (!(await this.call('POST', '/agency', { name }))) return false
    await this.visit('Hub', 'Room.Office', 'Recruit')
    await this.call('POST', '/artists/first-recruit/open')
    await sleep(1500)
    if (Math.random() < 0.4) await this.call('POST', '/artists/first-recruit/reroll', { expectedRollCount: 1 })
    return !!(await this.call('POST', '/artists/first-recruit/confirm', { rollNumber: 1 }))
  }

  async run() {
    await sleep(rnd(20_000))
    const reports = setInterval(() => this.away || this.app.report(), 15_000 / PACE)
    while (alive()) {
      if (Date.now() > this.until) {
        // Puts the phone away for a while and comes back as a new session.
        this.away = true
        await this.app.leave()
        await sleep(20_000 + rnd(100_000))
        this.app.begin()
        this.away = false
        this.token = null
        this.until = 0
      }
      this.until ||= Date.now() + ((2 + rnd(16)) * 60_000) / PACE
      if (!this.token && !(await this.signUp())) {
        await sleep(5000)
        continue
      }
      if (this.app.screen === 'Login') this.app.open('Hub')
      await this.call('GET', '/summary')
      const turn = [() => this.produce(), () => this.produce(), () => this.gig(), () => this.train(), () => this.hire(), () => this.upgrade(), () => this.bid(), () => this.look()]
      await pick(turn)()
      if (Math.random() < 0.7) await this.visit('Hub')
      await sleep((1200 + rnd(5000)) / this.eager)
    }
    clearInterval(reports)
    await this.app.leave()
  }

  async look() {
    const [screen, path] = pick([['Showcase', '/songs'], ['Mail', '/mail'], ['Notification', '/notifications'], ['Facilities', '/facilities'], ['Auction', '/auctions'], ['Settings', '/settings'], ['Artist', '/trainings']])
    await this.visit(...(screen === 'Artist' ? ['Room.Lounge'] : []), screen)
    await this.call('GET', path)
    const mail = await this.call('GET', '/mail')
    if (mail?.unclaimedCount) await this.call('POST', '/mail/claim-all')
  }

  async produce() {
    await this.visit('Room.Studio', 'Production')
    const board = await this.call('GET', '/productions/board')
    if (!board) return
    if (board.hasCurrent) {
      const current = await this.call('GET', '/productions/current')
      if (!current || current.secondsLeft > 0) return
      const result = await this.call('POST', `/productions/${current.id}/release`)
      if (result) tally.releases++
      if (result?.unlockPassed) tally.unlocks++
      return
    }
    const genre = Math.random() < 0.7 ? board.genres[0] : pick(board.genres)
    const free = board.artists.filter((a) => a.status === 'IDLE')
    const slots = []
    for (const s of genre.sessions) {
      const best = free.filter((a) => !slots.some((x) => x.artistId === a.id)).sort((a, b) => rankIn(b, s.id) - rankIn(a, s.id))[0]
      if (best) slots.push({ sessionId: s.id, artistId: best.id })
    }
    if (slots.length) await this.call('POST', '/productions', { genreId: genre.id, slots })
  }

  async gig() {
    await this.visit('Room.Office', 'Gig')
    const board = await this.call('GET', '/gigs')
    const people = (await this.call('GET', '/trainings'))?.artists.filter((a) => a.status === 'IDLE')
    if (!board || !people?.length) return
    const artist = pick(people)
    const open = board.gigs.filter((g) => (!g.usesBooth || board.occupiedBooths < board.boothCapacity) && (!g.sessionId || artist.skills.find((s) => s.id === g.sessionId)?.rank >= g.requiredRank))
    const g = open.length && pick(open)
    if (g && (await this.call('POST', '/gigs', { artistId: artist.id, gigId: g.id, expectedPay: g.pay, expectedMinutes: g.minutes }))) tally.gigs++
  }

  async train() {
    await this.visit('Room.Practice', 'Training')
    const room = await this.call('GET', '/trainings')
    if (!room || room.active.length >= room.seatCapacity || room.balance < room.cost + 100) return
    const artist = pick(room.artists.filter((a) => a.status === 'IDLE' && a.skills.some((s) => !s.capped)) ?? [])
    const skill = artist?.skills.filter((s) => !s.capped).sort((a, b) => b.exp - a.exp)[0]
    if (skill && (await this.call('POST', '/trainings', { artistId: artist.id, sessionId: skill.id, expectedCost: room.cost }))) tally.trainings++
  }

  async hire() {
    await this.visit('Room.Office', 'PaidRecruit')
    const board = await this.call('POST', '/artists/recruit/open')
    if (!board || board.ownedCount + board.reserved >= board.capacity) return
    const c = board.items.find((i) => !i.recruited && i.requiredLevel <= board.agencyLevel && i.cost <= board.balance)
    if (c && (await this.call('POST', '/artists/recruit/confirm', { candidateId: c.id, expectedCost: c.cost }))) tally.hires++
  }

  async upgrade() {
    await this.visit('Facilities')
    const all = await this.call('GET', '/facilities')
    const f = all?.facilities.find((x) => x.next && x.requiredLevel <= all.agencyLevel && x.cost <= all.balance && !x.trainingBlocked)
    if (f && (await this.call('POST', '/facilities/upgrade', { type: f.type, expectedLevel: f.level, expectedCost: f.cost }))) tally.upgrades++
  }

  async bid() {
    await this.visit('Auction')
    const house = await this.call('GET', '/auctions')
    if (house?.status !== 'OPEN' || house.lots.some((l) => l.mine)) return
    const lot = pick(house.lots.filter((l) => !l.blockedReason && l.minimumBid > 0 && l.minimumBid <= house.currency))
    if (lot && (await this.call('POST', '/auctions/bids', { roundId: house.roundId, lotId: lot.id, expectedVersion: lot.version, amount: lot.minimumBid }))) tally.bids++
  }

  async flood() {
    while (alive() && !this.token) (await this.signUp()) || (await sleep(2000))
    while (alive()) {
      await Promise.all([1, 2, 3].map(() => this.call('GET', '/summary')))
      await sleep(150)
    }
  }
}

const rankIn = (artist, session) => artist.skills.find((s) => s.sessionId === session)?.rank ?? 0

const everyone = Array.from({ length: Number(opt.players) }, (_, n) => new Player(n))
const line = setInterval(() => console.log(new Date().toLocaleTimeString('ko-KR'), JSON.stringify(tally)), 30_000)
await Promise.all([...everyone.map((p) => p.run()), ...(opt.flood ? [new Player(-1).flood()] : [])])
clearInterval(line)
console.log(JSON.stringify(tally))
for (const [what, n] of [...problems].sort((x, y) => y[1] - x[1]).slice(0, 15)) console.log(String(n).padStart(6), what)
