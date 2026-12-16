import { describe, expect, it } from 'vitest'
import { build, stamp, stateAt } from './replay'
import type { PlayEvent, PlaySession, Replay } from './types'

const START = Date.UTC(2026, 11, 16, 3)
const at = (seconds: number) => new Date(START + seconds * 1000).toISOString()
const event = (seq: number, seconds: number, kind: PlayEvent['kind'], more: Partial<PlayEvent> = {}): PlayEvent => ({ seq, at: at(seconds), kind, name: '', label: more.name ?? '', prev: '', ...more })
const replay = (events: PlayEvent[], lastSeconds: number, money: Replay['money'] = []): Replay => ({ session: { startedAt: at(0), lastAt: at(lastSeconds) } as PlaySession, events, money, cut: false })

describe('build', () => {
  const reel = build(
    replay(
      [
        event(1, 0, 'START', { ms: 2000 }),
        event(2, 0, 'SCREEN', { name: 'Hub' }),
        event(3, 10, 'SCREEN', { name: 'Auction', prev: 'Hub', ms: 10_000 }),
        event(4, 12, 'TAP', { name: 'Bid', detail: '입찰' }),
        event(5, 20, 'PAUSE'),
        event(6, 3620, 'RESUME', { ms: 3_600_000 }),
        event(7, 3625, 'EXCEPTION', { name: 'NullReferenceException', detail: 'at X' }),
      ],
      3630,
      [{ at: at(12), delta: -300, balance: 300, reason: 'BID_HOLD' }],
    ),
  )

  it('cuts an hour away from the app down to a few seconds', () => {
    expect(reel.length).toBe(20_000 + 8_000 + 5_000 + 5_000)
    expect(reel.away).toEqual([{ from: 20_000, to: 28_000 }])
  })

  it('gives every screen a lane with its time', () => {
    expect(reel.lanes.map((l) => [l.screen, l.total])).toEqual([['Hub', 10_000], ['Auction', 28_000]])
  })

  it('knows what the phone showed at a moment', () => {
    expect(stateAt(reel, 5_000)).toMatchObject({ visit: { screen: 'Hub' }, away: false, balance: undefined })
    expect(stateAt(reel, 24_000)).toMatchObject({ visit: { screen: 'Auction' }, away: true, balance: 300 })
    expect(stateAt(reel, 33_000).recent[0]).toMatchObject({ tone: 'crit', stack: 'at X' })
  })

  it('works without events', () => {
    const empty = build(replay([], 0))
    expect(empty.lanes).toEqual([])
    expect(stateAt(empty, 0).visit).toBeUndefined()
  })
})

it('writes times like a player does', () => {
  expect([0, 83_000, 3_723_000].map(stamp)).toEqual(['0:00', '1:23', '1:02:03'])
})
