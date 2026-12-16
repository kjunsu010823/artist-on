// A virtual player: looks at the agency, picks what a sensible person would do next, and comes back a little later.
import { earliest, GENRES, SESSIONS, World, type Artist, type Cast, type GigKind, type Params } from './engine'

/** Small seeded generator (mulberry32), so the same player can be replayed under another balance. */
export function random(seed: number) {
  let a = seed >>> 0
  return () => {
    a = (a + 0x6d2b79f5) | 0
    let t = Math.imul(a ^ (a >>> 15), 1 | a)
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296
  }
}

interface Habit {
  /** average minutes before the player notices that something finished */
  delay: number
  /** 0 spends on members first, 1 trains first */
  trains: number
  /** money kept back before optional spending */
  cushion: number
  genre: number
  /** how often the player picks the second best job */
  careless: number
}

export interface Life {
  unlockedAt: number[]
  levelAt: number[]
  /** balance every STEP minutes */
  balance: number[]
  low: number
  releases: number
  flow: World['flow']
  /** share of the time in which the player could not pay for even a solo recording */
  broke: number
}

export const STEP = 10

// Session of each recruit in PaidRecruitPool: three fixed characters, then fifteen reserves.
const FEATURED = [1, 3, 2]
const RESERVES = [4, 5, 0, 1, 3, 2, 4, 5, 0, 1, 3, 2, 4, 5, 0]
const MAINS = [...FEATURED, ...RESERVES]

interface Board {
  names: number[]
  signed: boolean[]
  b: number
  until: number
}

export function live(params: Params, seed: number, horizon: number): Life {
  const rnd = random(seed)
  const shuffled = <T>(list: T[]) => {
    const copy = [...list]
    for (let i = copy.length - 1; i > 0; i--) {
      const j = Math.floor(rnd() * (i + 1))
      ;[copy[i], copy[j]] = [copy[j]!, copy[i]!]
    }
    return copy
  }
  const me: Habit = {
    delay: 0.4 + 2.6 * rnd() ** 2,
    trains: rnd(),
    cushion: 120 * rnd(),
    genre: rnd() < 0.75 ? 0 : 1,
    careless: 0.25 * rnd(),
  }
  const w = new World(params)

  const artist = (main: number, exp: number, limits: number[]): Artist => {
    const rest = shuffled(limits.slice(1))
    return {
      main,
      exp: SESSIONS.map((_, s) => (s === main ? exp : 0)),
      limit: SESSIONS.map((_, s) => (s === main ? limits[0]! : rest.pop()!)),
      free: 0,
    }
  }

  // The free first artist: 실무 in vocals, the other points thrown at random, best of the allowed throws.
  const points = Math.max(0, params.firstExp - params.rankExp[1]!)
  let first: Artist | null = null
  const base = artist(0, params.rankExp[1]!, [3, 3, 2, 2, 1, 1])
  for (let i = 0; i <= params.firstRerolls; i++) {
    const exp = [...base.exp]
    for (let left = points; left > 0; left -= 10) exp[1 + Math.floor(rnd() * 5)]! += Math.min(10, left)
    const worth = (a: number[]) => GENRES[me.genre]!.reduce((sum, s) => sum + a[s]!, 0)
    if (!first || worth(exp) > worth(first.exp)) first = { ...base, exp }
  }
  w.artists.push(first!)
  const names = [-1]

  let board: Board = { names: [], signed: [], b: -1, until: -1 }
  const deal = () => {
    const taken = new Set([...names, ...board.names])
    const reserves = shuffled(RESERVES.map((_, i) => i + FEATURED.length))
    const lineup = [0, 1, 2, ...reserves].filter((n) => !taken.has(n)).slice(0, 3)
    board = {
      names: lineup,
      signed: lineup.map(() => false),
      b: w.level >= params.bLevel ? Math.floor(rnd() * 3) : -1,
      until: w.t + params.boardMinutes,
    }
  }

  w.produce(me.genre, GENRES[me.genre]!.map((s) => (s === 0 ? 0 : -1)), true)
  deal()

  const balance: number[] = [w.money]
  let broke = 0

  while (w.t < horizon) {
    for (let i = 0; i < 12 && act(); i++);
    const next = Math.min(w.nextEvent, board.until > w.t ? board.until : Infinity, w.t + 5)
    const to = next - me.delay * Math.log(1 - rnd() * 0.95)
    if (w.money < params.cost[0]!) broke += Math.min(to, horizon) - w.t
    while (balance.length * STEP <= Math.min(to, horizon)) {
      w.settle(balance.length * STEP)
      balance.push(w.money)
    }
    w.t = to
    w.settle(to)
  }
  return {
    unlockedAt: w.unlockedAt,
    levelAt: w.levelAt,
    balance,
    low: w.low,
    releases: w.releases,
    flow: w.flow,
    broke: broke / horizon,
  }

  /** Does one thing. False when there is nothing left to start right now. */
  function act(): boolean {
    const genre = w.unlocked[me.genre]! < params.songs[me.genre]!.length ? me.genre : 1 - me.genre
    const need = params.songs[genre]![w.unlocked[genre]!] ?? null
    const everyone = w.artists.map((_, i) => i)
    const idle = everyone.filter((i) => w.artists[i]!.free <= w.t)
    const boothFree = w.booths[earliest(w.booths)]! <= w.t
    const rankNow = (a: number, s: number) => w.rank(w.artists[a]!, s)
    const plan = best(genre, everyone, rankNow)

    // 1. Everything for the next song is ready: gather the four and record.
    let gather: Cast | null = null
    if (need && plan.parts === 4 && plan.score >= need.score) {
      const now = best(genre, idle, rankNow)
      const money = w.money >= params.cost[3]!
      const enough = (score: number) => w.revenue(genre, score, w.t + w.length(4)) >= need.revenue
      if (now.parts === 4 && now.score >= need.score && enough(now.score) && boothFree && money) {
        w.produce(genre, now.cast)
        return true
      }
      const levelled = plan.score * params.perPoint * (1 + params.levelStep * (w.level - 1)) >= need.revenue
      if (levelled && money) gather = plan.cast
    }

    // 2. Members and rooms.
    const ceiling = best(genre, everyone, (a, s) => w.artists[a]!.limit[s]!)
    const short = need !== null && (ceiling.parts < 4 || ceiling.score < need.score)
    if (w.t >= board.until) deal()
    if (short && w.artists.length < w.capacity) {
      const pick = board.names
        .map((name, i) => ({ name, i, main: MAINS[name]!, b: i === board.b }))
        .filter((c) => !board.signed[c.i] && GENRES[genre]!.includes(c.main))
        .filter((c) => improves(genre, c.main, c.b ? 3 : 2, ceiling))
        .sort((x, y) => Number(y.b) - Number(x.b))
      const size = w.artists.length - 1
      const price = (b: boolean) => (b ? params.bCost : params.cCost)[Math.min(size, 4)]!
      const payable = pick.find((c) => w.money >= price(c.b) + me.cushion * 0.2)
      if (payable) {
        w.recruit(
          payable.b ? artist(payable.main, params.bExp, [3, 2, 2, 1, 1, 1]) : artist(payable.main, params.cExp, [2, 1, 1, 1, 1, 1]),
          price(payable.b),
        )
        names.push(payable.name)
        board.signed[payable.i] = true
        return true
      }
      if (!pick.length && w.money >= params.refreshCost + price(false) + me.cushion) {
        w.spend(params.refreshCost, 'recruit')
        deal()
        return true
      }
    }
    if (short && w.artists.length >= w.capacity && affordable('office', me.cushion * 0.2)) {
      w.upgrade('office')
      return true
    }
    if (w.unlockedAt.length > 0 && !short) {
      for (const room of ['practice', 'studio'] as const)
        if (affordable(room, 400 + me.cushion) && (room !== 'practice' || w.seats.every((s) => s <= w.t))) {
          w.upgrade(room)
          return true
        }
    }

    // 3. Training toward the rank the next song still needs.
    const seatFree = w.seats[earliest(w.seats)]! <= w.t
    const saving = short && w.artists.length >= w.capacity
    const eager = w.unlockedAt.length > 0 || !saving || rnd() < me.trains
    if (need && seatFree && plan.score < need.score && eager && w.money >= params.trainCost + me.cushion) {
      const targets = GENRES[genre]!.flatMap((s, i) => {
        const a = plan.cast[i]!
        if (a < 0 || !idle.includes(a)) return []
        const rank = rankNow(a, s)
        if (rank >= w.artists[a]!.limit[s]!) return []
        const bonus = params.rankBonus[rank + 1]! - params.rankBonus[rank]!
        return [{ a, s, left: (params.rankExp[rank + 1]! - w.artists[a]!.exp[s]!) / Math.max(bonus, 0.5) }]
      }).sort((x, y) => x.left - y.left)
      if (targets[0]) {
        w.train(targets[0].a, targets[0].s)
        return true
      }
    }

    // 4. Work for money with whoever is free. People gathered for the song only take jobs that end before the last one is back.
    const back = gather ? Math.max(...gather.map((a) => w.artists[a]!.free)) : Infinity
    const jobs: { worth: number; run: () => void }[] = []
    if (boothFree) {
      const cast = (g: number) => best(g, gather ? idle.filter((a) => !gather.includes(a)) : idle, rankNow)
      for (const g of [0, 1]) {
        // Releasing the same genre now would cut the revenue the next song needs.
        if (gather && g === genre) continue
        const c = cast(g)
        if (!c.parts || w.money < params.cost[c.parts - 1]!) continue
        const minutes = w.length(c.parts)
        const profit = w.revenue(g, c.score, w.t + minutes) - params.cost[c.parts - 1]!
        const levelWorth = w.level < params.levelExp.length ? c.score * 1.2 : 0
        if (profit > 0) jobs.push({ worth: (profit + levelWorth) / (minutes * c.parts), run: () => w.produce(g, c.cast) })
      }
    }
    for (const a of idle) {
      for (const kind of ['part', 'event', 'delivery', 'premium'] as GigKind[]) {
        const s = w.artists[a]!.main
        const gig = params.gigs[kind][s]
        if (!gig || rankNow(a, s) < gig.rank || (gig.booth && !boothFree)) continue
        if (gather?.includes(a) && w.t + gig.minutes > back) continue
        jobs.push({ worth: gig.pay / gig.minutes, run: () => w.gig(a, kind, s) })
      }
    }
    if (!jobs.length) return false
    jobs.sort((x, y) => y.worth - x.worth)
    jobs[jobs.length > 1 && rnd() < me.careless ? 1 : 0]!.run()
    return true
  }

  function affordable(room: 'office' | 'practice' | 'studio', spare: number) {
    const next = w.rooms[room]
    const cost = params[room].cost[next]
    return cost !== undefined && w.level >= params[room].level[next]! && w.money >= cost + spare
  }

  /** Would someone with this main session and limit raise the best possible score? */
  function improves(genre: number, main: number, limit: number, now: { parts: number; cast: Cast }) {
    const holder = now.cast[GENRES[genre]!.indexOf(main)]!
    if (holder < 0) return true
    return now.parts < 4 ? w.artists[holder]!.main !== main : w.artists[holder]!.limit[main]! < limit
  }

  /** The cast with the most points: every session gets a different member, empty parts only when members run out. */
  function best(genre: number, members: number[], rankOf: (a: number, s: number) => number) {
    const sessions = GENRES[genre]!
    const worth = members.map((a) => sessions.map((s) => params.scoreBase + params.rankBonus[rankOf(a, s)]!))
    let top = -1
    let cast: Cast = [-1, -1, -1, -1]
    const current: Cast = [-1, -1, -1, -1]
    const used = members.map(() => false)
    const empties = Math.max(0, 4 - members.length)
    const go = (i: number, sum: number, empty: number) => {
      if (i === 4) {
        if (sum > top) {
          top = sum
          cast = [...current]
        }
        return
      }
      if (empty < empties) {
        current[i] = -1
        go(i + 1, sum, empty + 1)
      }
      for (let m = 0; m < members.length; m++) {
        if (used[m]) continue
        used[m] = true
        current[i] = members[m]!
        go(i + 1, sum + worth[m]![i]!, empty)
        used[m] = false
      }
    }
    go(0, 0, 0)
    return { cast, score: Math.max(0, top), parts: Math.min(4, members.length) }
  }
}
