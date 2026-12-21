import { describe, expect, it } from 'vitest'
import { readParams } from './engine'
import { CONFIRMED } from './fixture'
import { forecast, plans } from './forecast'
import { live } from './player'

const params = readParams(CONFIRMED)

describe('engine', () => {
  it('repeats the two ledgers of economy.md to the coin', () => {
    expect(plans(params)).toEqual([
      { name: '영입 먼저', minutes: 59, low: 40, end: 964 },
      { name: '훈련 먼저', minutes: 81, low: 10, end: 1044 },
    ])
  })

  it('reads a patched value instead of the stored one', () => {
    expect(readParams(CONFIRMED, { 'config:training.cost': '70' }).trainCost).toBe(70)
    expect(readParams(CONFIRMED, { 'song:1:required_score': '70' }).songs[0]![0]!.score).toBe(70)
    expect(readParams(CONFIRMED, { 'gig:1:pay': '90' }).gigs.part[0]!.pay).toBe(90)
  })
})

describe('virtual players', () => {
  it('are the same person for the same seed', () => {
    expect(live(params, 7, 180)).toEqual(live(params, 7, 180))
  })

  it('never owe money', () => {
    for (let seed = 0; seed < 60; seed++) expect(live(params, seed, 480).low).toBeGreaterThanOrEqual(0)
  })

  it('reach the first song near the 60 to 90 minutes the design aims for', () => {
    const f = forecast(params, params, { players: 200, hours: 8 })
    console.log(JSON.stringify({ ...f.before, balance: f.before.balance.p50 }))
    expect(f.before.songs[0]!).toBeGreaterThan(50)
    expect(f.before.songs[0]!).toBeLessThan(110)
    expect(f.before.unlockedShare).toBeGreaterThan(0.95)
    // Nothing was changed, so nobody may move.
    expect(f.after).toEqual(f.before)
    expect(f.faster + f.slower).toBe(0)
  })

  it('get there later when unlocking asks for more, and sooner with more start money', () => {
    const run = (changes: Record<string, string>) =>
      forecast(params, readParams(CONFIRMED, changes), { players: 150, hours: 5 })
    const harder = run({ 'song:1:required_score': '72', 'song:4:required_score': '72' })
    expect(harder.after.songs[0]!).toBeGreaterThan(harder.before.songs[0]!)
    const richer = run({ 'config:agency.start.currency': '1500' })
    expect(richer.after.songs[0]!).toBeLessThan(richer.before.songs[0]!)
    expect(richer.faster).toBeGreaterThan(richer.slower)
  })

  it('do not look faster just because the slow ones never get there', () => {
    const f = forecast(params, readParams(CONFIRMED, { 'song:1:required_score': '95', 'song:4:required_score': '95' }), { players: 150, hours: 3 })
    expect(f.after.unlockedShare).toBeLessThan(0.5)
    expect(f.after.songs[0]).toBeNull()
  })
})
