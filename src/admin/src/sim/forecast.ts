// Runs the same players under the current and the patched balance and compares what happens to them.
import { PLANS, World, type Params, type Source } from './engine'
import { live, STEP, type Life } from './player'

export interface Spread {
  p10: number
  p50: number
  p90: number
}

export interface Side {
  /** share of players who unlocked the first song within the simulated time */
  unlockedShare: number
  /** median minutes to each of the six songs over all players; null when fewer than half got there */
  songs: (number | null)[]
  endingShare: number
  /** histogram of the first unlock, BIN minutes each, the last bin is "later or never" */
  histogram: number[]
  balance: { p10: number[]; p50: number[]; p90: number[] }
  brokeShare: number
  releases: number
  flow: Record<Source, number>
  plans: { name: string; minutes: number | null; low: number }[]
}

export interface Forecast {
  version: 1
  players: number
  hours: number
  step: number
  before: Side
  after: Side
  /** share of players whose first unlock came earlier / later by more than five minutes */
  faster: number
  slower: number
}

export const BIN = 10
export const BINS = 19

const at = (sorted: number[], q: number) => {
  const i = (sorted.length - 1) * q
  const low = sorted[Math.floor(i)]!
  return low + (sorted[Math.ceil(i)]! - low) * (i % 1)
}

const spread = (values: number[]): Spread => {
  const sorted = [...values].sort((a, b) => a - b)
  return { p10: Math.round(at(sorted, 0.1)), p50: Math.round(at(sorted, 0.5)), p90: Math.round(at(sorted, 0.9)) }
}

export function plans(params: Params) {
  return Object.entries(PLANS).map(([name, play]) => {
    const w = new World(params)
    try {
      play(w)
    } catch {
      w.finish() // the plan cannot be followed under this balance
    }
    return { name, minutes: w.unlockedAt.length ? Math.floor(w.unlockedAt[0]!) : null, low: w.low, end: w.money }
  })
}

function side(params: Params, lives: Life[]): Side {
  const n = lives.length
  const firsts = lives.map((l) => l.unlockedAt[0]).filter((t) => t !== undefined)
  const histogram = Array<number>(BINS).fill(0)
  lives.forEach((l) => histogram[Math.min(BINS - 1, Math.floor((l.unlockedAt[0] ?? Infinity) / BIN))]!++)
  const fan = lives[0]!.balance.map((_, i) => spread(lives.map((l) => l.balance[i]!)))
  const songCount = params.songs.reduce((sum, s) => sum + s.length, 0)
  const flow = { release: 0, gig: 0, production: 0, training: 0, facility: 0, recruit: 0 }
  for (const key of Object.keys(flow) as Source[]) flow[key] = Math.round(lives.reduce((sum, l) => sum + l.flow[key], 0) / n)
  return {
    unlockedShare: firsts.length / n,
    songs: Array.from({ length: songCount }, (_, i) => {
      const times = lives.map((l) => l.unlockedAt[i] ?? Infinity).sort((a, b) => a - b)
      const middle = (times[Math.floor((n - 1) / 2)]! + times[Math.floor(n / 2)]!) / 2
      return middle === Infinity ? null : Math.round(middle)
    }),
    endingShare: lives.filter((l) => l.unlockedAt.length >= songCount).length / n,
    histogram,
    balance: { p10: fan.map((f) => f.p10), p50: fan.map((f) => f.p50), p90: fan.map((f) => f.p90) },
    brokeShare: lives.reduce((sum, l) => sum + l.broke, 0) / n,
    releases: Math.round(lives.reduce((sum, l) => sum + l.releases, 0) / n),
    flow,
    plans: plans(params).map(({ name, minutes, low }) => ({ name, minutes, low })),
  }
}

export function forecast(
  before: Params,
  after: Params,
  { players = 400, hours = 8 }: { players?: number; hours?: number } = {},
  progress: (done: number) => void = () => {},
): Forecast {
  const a: Life[] = []
  const b: Life[] = []
  let faster = 0
  let slower = 0
  for (let i = 0; i < players; i++) {
    // The same seed on both sides: the same person, dice included, so the difference comes from the balance.
    a.push(live(before, 1000 + i, hours * 60))
    b.push(live(after, 1000 + i, hours * 60))
    const change = (b[i]!.unlockedAt[0] ?? 1e6) - (a[i]!.unlockedAt[0] ?? 1e6)
    if (change < -5) faster++
    if (change > 5) slower++
    if (i % 10 === 9) progress((i + 1) / players)
  }
  return {
    version: 1,
    players,
    hours,
    step: STEP,
    before: side(before, a),
    after: side(after, b),
    faster: faster / players,
    slower: slower / players,
  }
}
