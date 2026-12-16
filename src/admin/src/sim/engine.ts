// The game's economy rules as a fast simulation: a port of tools/balance/sim.py that reads its numbers from the live
// balance values. Time is minutes of play, money is 재화. sim.test.ts checks it against the ledgers in economy.md.
import type { BalanceValue } from '../lib/types'

export const SESSIONS = ['보컬', '피아노', '스트링', '드럼', '신스패드', '베이스']
/** Sessions of each genre, in the order the server lists genres. */
export const GENRES = [
  [0, 1, 2, 3],
  [0, 4, 5, 3],
]

export type GigKind = 'part' | 'event' | 'delivery' | 'premium'
interface Gig {
  minutes: number
  pay: number
  exp: number
  rank: number
  booth: boolean
}

export interface Params {
  startMoney: number
  tutorialMinutes: number
  cost: number[]
  minutes: number[]
  scoreBase: number
  rankBonus: number[]
  perPoint: number
  levelStep: number
  streakWindow: number
  streakStep: number
  streakMax: number
  releaseExp: number
  rankExp: number[]
  levelExp: number[]
  trainMinutes: number
  trainCost: number
  trainExp: number
  office: { capacity: number[]; cost: number[]; level: number[] }
  practice: { seats: number[]; efficiency: number[]; cost: number[]; level: number[] }
  studio: { booths: number[]; time: number[]; cost: number[]; level: number[] }
  firstExp: number
  firstRerolls: number
  boardMinutes: number
  refreshCost: number
  bLevel: number
  cExp: number
  bExp: number
  cCost: number[]
  bCost: number[]
  gigExp: number
  /** per kind, per session (part-time work is the same for every session) */
  gigs: Record<GigKind, Gig[]>
  /** [genre][order] */
  songs: { score: number; revenue: number }[][]
}

const GIG_NAMES: [string, GigKind, number, boolean][] = [
  ['행사 대타', 'event', 1, false],
  ['파트 납품', 'delivery', 0, true],
  ['상위 납품', 'premium', 2, true],
]

/** Builds the rules from the server's balance list, with some values replaced by a draft patch. */
export function readParams(values: BalanceValue[], changes: Record<string, string> = {}): Params {
  const of = new Map(values.map((v) => [v.spec.target, changes[v.spec.target] ?? v.value]))
  const list = (key: string) => {
    const value = of.get('config:' + key)
    if (value === undefined) throw new Error('밸런스 값이 없습니다: ' + key)
    return value.split(',').map(Number)
  }
  const one = (key: string) => list(key)[0]!

  const gigs: Params['gigs'] = { part: [], event: [], delivery: [], premium: [] }
  const songs: Params['songs'] = []
  const genreNames: string[] = []
  for (const { spec } of values) {
    const [type, id, column] = spec.target.split(':') as [string, string, string]
    const value = Number(of.get(spec.target))
    if (type === 'song') {
      const match = /^(.+?) (\d+) · /.exec(spec.label)
      if (!match) continue
      let g = genreNames.indexOf(match[1]!)
      if (g < 0) g = genreNames.push(match[1]!) - 1
      const song = ((songs[g] ??= [])[Number(match[2]) - 1] ??= { score: 0, revenue: 0 })
      if (column === 'required_score') song.score = value
      else song.revenue = value
    } else if (type === 'gig' && column === 'minutes') {
      const pay = Number(of.get(`gig:${id}:pay`))
      const exp = Number(of.get(`gig:${id}:exp_gain`) ?? 0)
      const kind = GIG_NAMES.find(([name]) => spec.label.includes(name))
      if (!kind) gigs.part = SESSIONS.map(() => ({ minutes: value, pay, exp: 0, rank: 0, booth: false }))
      else {
        const session = SESSIONS.findIndex((s) => spec.label.startsWith(s + ' '))
        gigs[kind[1]][session] = { minutes: value, pay, exp, rank: kind[2], booth: kind[3] }
      }
    }
  }

  return {
    startMoney: one('agency.start.currency'),
    tutorialMinutes: one('production.tutorial.seconds') / 60,
    cost: list('production.cost'),
    minutes: list('production.minutes'),
    scoreBase: one('score.base'),
    rankBonus: list('score.rank.bonus'),
    perPoint: one('revenue.per.point'),
    levelStep: one('agency.revenue.step'),
    streakWindow: one('streak.window.minutes'),
    streakStep: one('streak.step'),
    streakMax: one('streak.max'),
    releaseExp: one('release.artist.exp'),
    rankExp: list('artist.rank.exp'),
    levelExp: list('agency.level.exp'),
    trainMinutes: one('training.seconds') / 60,
    trainCost: one('training.cost'),
    trainExp: one('training.exp'),
    office: {
      capacity: list('facility.office.capacity'),
      cost: list('facility.office.cost'),
      level: list('facility.office.requiredLevel'),
    },
    practice: {
      seats: list('facility.practice.seats'),
      efficiency: list('facility.practice.efficiency'),
      cost: list('facility.practice.cost'),
      level: list('facility.practice.requiredLevel'),
    },
    studio: {
      booths: list('facility.studio.booths'),
      time: list('facility.studio.time'),
      cost: list('facility.studio.cost'),
      level: list('facility.studio.requiredLevel'),
    },
    firstExp: one('artist.first.exp'),
    firstRerolls: one('artist.first.rerolls'),
    boardMinutes: one('artist.recruit.minutes'),
    refreshCost: one('artist.recruit.refresh.cost'),
    bLevel: one('artist.recruit.b.level'),
    cExp: one('artist.recruit.c.exp'),
    bExp: one('artist.recruit.b.exp'),
    cCost: list('artist.recruit.c.cost'),
    bCost: list('artist.recruit.b.cost'),
    gigExp: one('gig.agency.exp'),
    gigs,
    songs,
  }
}

export interface Artist {
  main: number
  exp: number[]
  limit: number[]
  free: number
}

export type Source = 'release' | 'gig' | 'production' | 'training' | 'facility' | 'recruit'
export type Room = 'office' | 'practice' | 'studio'
/** artist index per session of the genre, -1 when the part is empty */
export type Cast = number[]

interface Pending {
  at: number
  run: () => void
}

/** Thrown when a scripted plan waits for something that can never come. */
export class Stuck extends Error {}

export class World {
  t = 0
  money: number
  low: number
  agencyExp = 0
  rooms: Record<Room, number> = { office: 1, practice: 1, studio: 1 }
  artists: Artist[] = []
  seats: number[]
  booths: number[]
  unlocked = [0, 0]
  unlockedAt: number[] = []
  releases = 0
  levelAt: number[] = [0]
  flow: Record<Source, number> = { release: 0, gig: 0, production: 0, training: 0, facility: 0, recruit: 0 }
  readonly p: Params
  private recent: { at: number; genre: number }[] = []
  private pending: Pending[] = []

  constructor(p: Params) {
    this.p = p
    this.money = this.low = p.startMoney
    this.seats = Array(p.practice.seats[0]!).fill(0)
    this.booths = Array(p.studio.booths[0]!).fill(0)
  }

  get level() {
    let level = 1
    this.p.levelExp.forEach((need, i) => {
      if (this.agencyExp >= need) level = i + 1
    })
    return level
  }

  rank(a: Artist, session: number) {
    let rank = 0
    const exp = a.exp[session]!
    this.p.rankExp.forEach((need, i) => {
      if (exp >= need) rank = i
    })
    return Math.min(rank, a.limit[session]!)
  }

  private gain(a: Artist, session: number, exp: number) {
    const next = this.p.rankExp[a.limit[session]! + 1]
    const cap = next === undefined ? Infinity : next - 1
    a.exp[session] = Math.min(a.exp[session]! + exp, cap)
  }

  private gainAgency(exp: number, at: number) {
    this.agencyExp += exp
    while (this.levelAt.length < this.level) this.levelAt.push(at)
  }

  // ---- time and money ----

  get nextEvent() {
    return this.pending[0]?.at ?? Infinity
  }

  private later(at: number, run: () => void) {
    let i = this.pending.length
    while (i > 0 && this.pending[i - 1]!.at > at) i--
    this.pending.splice(i, 0, { at, run })
  }

  settle(until: number) {
    while (this.pending.length && this.pending[0]!.at <= until) this.pending.shift()!.run()
  }

  private waitMoney(start: number, cost: number) {
    this.settle(start)
    while (this.money < cost) {
      if (!this.pending.length) throw new Stuck('잔액이 ' + cost + '에 닿지 못합니다')
      start = Math.max(start, this.pending[0]!.at)
      this.settle(start)
    }
    return start
  }

  spend(amount: number, source: Source) {
    this.money -= amount
    this.flow[source] += amount
    this.low = Math.min(this.low, this.money)
  }

  private earn(amount: number, source: Source) {
    this.money += amount
    this.flow[source] += amount
  }

  // ---- what the player does. Each one starts as soon as its room, artist and money are free. ----

  recruit(artist: Artist, cost: number) {
    if (this.artists.length >= this.capacity) throw new Stuck('기획실 정원이 찼습니다')
    this.t = this.waitMoney(this.t, cost)
    this.spend(cost, 'recruit')
    artist.free = this.t
    this.artists.push(artist)
  }

  get capacity() {
    return this.p.office.capacity[this.rooms.office - 1]!
  }

  upgrade(room: Room) {
    const next = this.rooms[room]
    const spec = this.p[room]
    let t = this.t
    while (this.level < spec.level[next]!) {
      if (!this.pending.length) throw new Stuck('기획사 레벨이 모자랍니다')
      t = Math.max(t, this.pending[0]!.at)
      this.settle(t)
    }
    this.t = this.waitMoney(t, spec.cost[next]!)
    this.spend(spec.cost[next]!, 'facility')
    this.rooms[room] = next + 1
    while (this.seats.length < this.p.practice.seats[this.rooms.practice - 1]!) this.seats.push(this.t)
    while (this.booths.length < this.p.studio.booths[this.rooms.studio - 1]!) this.booths.push(this.t)
  }

  train(artist: number, session: number) {
    const a = this.artists[artist]!
    const seat = earliest(this.seats)
    this.t = this.waitMoney(Math.max(this.t, a.free, this.seats[seat]!), this.p.trainCost)
    this.spend(this.p.trainCost, 'training')
    const end = this.t + this.p.trainMinutes
    a.free = this.seats[seat] = end
    const gain = Math.floor(this.p.trainExp * this.p.practice.efficiency[this.rooms.practice - 1]!)
    this.later(end, () => this.gain(a, session, gain))
  }

  gig(artist: number, kind: GigKind, session: number) {
    const a = this.artists[artist]!
    const g = this.p.gigs[kind][session]!
    const booth = g.booth ? earliest(this.booths) : -1
    this.t = Math.max(this.t, a.free, booth < 0 ? 0 : this.booths[booth]!)
    this.settle(this.t)
    if (this.rank(a, session) < g.rank) throw new Stuck('랭크가 모자랍니다')
    const end = this.t + g.minutes
    a.free = end
    if (booth >= 0) this.booths[booth] = end
    this.later(end, () => {
      this.earn(g.pay, 'gig')
      if (g.exp) this.gain(a, session, g.exp)
      this.gainAgency(this.p.gigExp, end)
    })
  }

  score(genre: number, cast: Cast) {
    return cast.reduce(
      (sum, a, i) => (a < 0 ? sum : sum + this.p.scoreBase + this.p.rankBonus[this.rank(this.artists[a]!, GENRES[genre]![i]!)]!),
      0,
    )
  }

  revenue(genre: number, score: number, at: number) {
    const recent = this.recent.filter((r) => r.genre === genre && at - r.at <= this.p.streakWindow).length
    const penalty = Math.min(this.p.streakMax, this.p.streakStep * recent)
    // The small addition keeps 0.1-style rounding from losing one coin against the server's decimal arithmetic.
    return Math.floor(score * this.p.perPoint * (1 + this.p.levelStep * (this.level - 1)) * (1 - penalty) + 1e-6)
  }

  length(parts: number) {
    return this.p.minutes[parts - 1]! * this.p.studio.time[this.rooms.studio - 1]!
  }

  produce(genre: number, cast: Cast, tutorial = false) {
    const members = cast.filter((a) => a >= 0)
    const parts = members.length
    const cost = tutorial ? 0 : this.p.cost[parts - 1]!
    const booth = earliest(this.booths)
    this.t = this.waitMoney(Math.max(this.t, this.booths[booth]!, ...members.map((m) => this.artists[m]!.free)), cost)
    this.spend(cost, 'production')
    const end = this.t + (tutorial ? this.p.tutorialMinutes : this.length(parts))
    this.booths[booth] = end
    for (const m of members) this.artists[m]!.free = end
    this.later(end, () => {
      const score = this.score(genre, cast)
      const revenue = this.revenue(genre, score, end)
      this.earn(revenue, 'release')
      this.recent.push({ at: end, genre })
      this.releases++
      cast.forEach((a, i) => a >= 0 && this.gain(this.artists[a]!, GENRES[genre]![i]!, this.p.releaseExp))
      this.gainAgency(score, end)
      const need = this.p.songs[genre]![this.unlocked[genre]!]
      if (need && parts === 4 && score >= need.score && revenue >= need.revenue) {
        this.unlocked[genre]!++
        this.unlockedAt.push(end)
      }
    })
  }

  finish() {
    this.settle(Infinity)
  }
}

export function earliest(times: number[]) {
  let best = 0
  for (let i = 1; i < times.length; i++) if (times[i]! < times[best]!) best = i
  return best
}

// ---- the two scripted plans of economy.md ----

const member = (p: Params, main: number): Artist => ({
  main,
  exp: SESSIONS.map((_, s) => (s === main ? p.cExp : 0)),
  limit: SESSIONS.map((_, s) => (s === main ? 2 : 1)),
  free: 0,
})

const starter = (): Artist => ({ main: 0, exp: [120, 40, 0, 30, 20, 0], limit: [3, 2, 1, 2, 3, 1], free: 0 })

const X = -1
export const PLANS: Record<string, (w: World) => void> = {
  '영입 먼저': (w) => {
    w.artists.push(starter())
    w.produce(0, [0, X, X, X], true)
    w.recruit(member(w.p, 1), w.p.cCost[0]!)
    w.produce(0, [0, 1, X, X])
    w.recruit(member(w.p, 3), w.p.cCost[1]!)
    w.produce(1, [0, X, X, 2])
    w.gig(1, 'delivery', 1)
    w.produce(0, [0, 1, X, 2])
    w.gig(0, 'event', 0)
    w.gig(1, 'part', 0)
    w.gig(2, 'delivery', 3)
    w.upgrade('office')
    w.recruit(member(w.p, 2), w.p.cCost[2]!)
    w.train(1, 1)
    w.gig(3, 'part', 0)
    w.gig(2, 'part', 0)
    w.produce(0, [0, 1, 3, 2])
    w.finish()
  },
  '훈련 먼저': (w) => {
    w.artists.push(starter())
    w.produce(0, [0, X, X, X], true)
    w.recruit(member(w.p, 1), w.p.cCost[0]!)
    w.gig(1, 'part', 0)
    w.train(0, 0)
    w.train(0, 0)
    w.train(1, 1)
    w.train(0, 0)
    w.train(0, 0)
    w.train(0, 0)
    w.gig(1, 'part', 0)
    w.gig(0, 'premium', 0)
    w.recruit(member(w.p, 3), w.p.cCost[1]!)
    w.gig(2, 'part', 0)
    w.gig(1, 'part', 0)
    w.produce(0, [0, 1, X, 2])
    w.gig(0, 'event', 0)
    w.gig(2, 'delivery', 3)
    w.upgrade('office')
    w.recruit(member(w.p, 2), w.p.cCost[2]!)
    w.gig(3, 'part', 0)
    w.gig(1, 'part', 0)
    w.produce(0, [0, 1, 3, 2])
    w.finish()
  },
}
