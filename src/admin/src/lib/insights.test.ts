import { describe, expect, it } from 'vitest'
import { findings } from './insights'
import type { Flows, ScreenStat } from './types'

const screen = (id: string, more: Partial<ScreenStat> = {}): ScreenStat => ({ id, label: id, room: 'HUB', visits: 1000, sessions: 500, dwell: 10, dwell90: 30, exits: 50, bounces: 10, taps: 900, apiErrors: 0, exceptions: 0, fps: 58, ...more })
const flows = (screens: ScreenStat[], more: Partial<Flows> = {}): Flows => ({ sessions: 500, allSessions: 500, names: [], screens, moves: [], buttons: [], platforms: [], versions: [], ...more })

describe('findings', () => {
  it('says nothing when every screen is ordinary', () => {
    expect(findings(flows([screen('Hub'), screen('Mail')]))).toEqual([])
  })

  it('names the screen people quit from, but not the home', () => {
    const list = findings(flows([screen('Hub', { exits: 400 }), screen('Auction', { exits: 300 }), ...['A', 'B', 'C', 'D'].map((id) => screen(id, { exits: 10 }))]))
    expect(list.map((f) => f.screen)).toEqual(['Auction'])
  })

  it('leaves out screens with too few visits to judge', () => {
    expect(findings(flows([screen('Hub'), screen('Ending', { visits: 4, exits: 4, exceptions: 2 })]))).toEqual([])
  })

  it('notices buttons that are hit again and again, and slow screens', () => {
    const list = findings(flows([screen('Gig', { fps: 24 })], { buttons: [{ screen: 'Gig', name: 'Assign', caption: '배정', taps: 500, sessions: 200, rage: 40 }] }))
    expect(list).toHaveLength(2)
    expect(list.some((f) => f.title.includes('배정'))).toBe(true)
  })
})
