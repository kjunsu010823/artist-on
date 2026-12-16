import { describe, expect, it } from 'vitest'
import { problemOf, sameValue } from './balance'
import { parseSse } from './live'
import type { BalanceSpec } from './types'

const spec = (extra: Partial<BalanceSpec>): BalanceSpec => ({
  target: 'config:x', group: '', label: 'x', unit: '', size: 1, decimal: false, min: 0, max: 100, increasing: false, labels: [], ...extra,
})

describe('balance values', () => {
  it('refuses what the game could not read', () => {
    expect(problemOf(spec({}), '50')).toBeNull()
    expect(problemOf(spec({}), '')).toContain('정수')
    expect(problemOf(spec({}), '1.5')).toContain('정수')
    expect(problemOf(spec({}), '101')).toContain('사이')
    expect(problemOf(spec({ size: 3 }), '1,2')).toContain('3개')
    expect(problemOf(spec({ size: 3, increasing: true }), '1,3,2')).toContain('작아질')
    expect(problemOf(spec({ size: 3, target: 'config:auction.grade.weights' }), '20,50,20')).toContain('100')
    expect(problemOf(spec({ decimal: true }), '0.10')).toBeNull()
  })

  it('compares numbers, not text', () => {
    expect(sameValue('0.10', '0.1')).toBe(true)
    expect(sameValue('1,2', '1,3')).toBe(false)
  })
})

describe('event stream', () => {
  it('splits messages and keeps the unfinished tail', () => {
    const first = parseSse('event:hello\ndata:{"a":1}\n\nevent:snap')
    expect(first.messages).toEqual([{ event: 'hello', data: '{"a":1}' }])
    const second = parseSse(first.rest + 'shot\ndata: {"b":\ndata: 2}\n\n: comment\n\n')
    expect(second.messages).toEqual([{ event: 'snapshot', data: '{"b":\n2}' }])
    expect(second.rest).toBe('')
  })
})
