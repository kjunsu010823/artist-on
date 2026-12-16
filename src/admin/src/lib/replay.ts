// Turns the events of one session into what the replay page draws: stays per screen, marks, and a readable line each.
import { dec, ms, num, reason, signed, span } from './format'
import type { PlayEvent, Replay } from './types'

/** Time away from the app is drawn this long at most, so a lunch break does not push the play into a corner. */
const AWAY = 8_000

export interface Visit {
  screen: string
  label: string
  from: number
  to: number
}
export interface Moment {
  /** milliseconds on the reel, with long breaks cut short */
  t: number
  at: string
  tone: 'plain' | 'warn' | 'crit'
  kind: string
  what: string
  more?: string
  screen: string
  /** taps and problems get a mark on the lane of their screen */
  mark?: boolean
  stack?: string
}
export interface Reel {
  length: number
  visits: Visit[]
  moments: Moment[]
  /** screens in the order of their first visit */
  lanes: { screen: string; label: string; total: number }[]
  away: { from: number; to: number }[]
  money: { t: number; balance: number }[]
}

const time = (at: string) => new Date(at).getTime()

/** What the line says: [kind, what happened, more, tone]; null for events that only matter when something is wrong. */
function read(e: PlayEvent): [string, string, string?, Moment['tone']?] | null {
  switch (e.kind) {
    case 'START':
      return ['시작', '게임을 켬', e.ms ? `첫 화면까지 ${ms(e.ms)}` : undefined]
    case 'SCREEN':
      return ['화면', e.label, e.prev && e.ms ? `앞 화면에 ${span(e.ms / 1000)}` : undefined]
    case 'TAP':
      return ['누름', e.label]
    case 'API_ERROR':
      return ['요청 실패', e.name, e.value ? `${e.value} ${e.detail ?? ''}` : `연결 안 됨${e.ms ? ` · ${ms(e.ms)} 기다림` : ''}`, 'warn']
    case 'EXCEPTION':
      return ['예외', e.name, undefined, 'crit']
    case 'CRASH':
      return ['강제 종료', '이 앞의 플레이가 갑자기 꺼졌음', undefined, 'crit']
    case 'GUIDE':
      return ['튜토리얼', `${e.name}단계`, e.prev && e.ms ? `앞 단계에 ${span(e.ms / 1000)}` : undefined]
    case 'PAUSE':
      return ['나감', '다른 앱으로 감']
    case 'RESUME':
      return ['돌아옴', '게임으로 돌아옴', e.ms ? `${span(e.ms / 1000)} 만에` : undefined]
    case 'END':
      return ['종료', '게임을 끔']
    case 'PERF':
      return (e.value ?? 60) < 30 || (e.ms ?? 0) >= 700 ? ['끊김', `초당 ${dec(e.value)}장`, `가장 긴 프레임 ${ms(e.ms ?? 0)}`, 'warn'] : null
    case 'NET':
      return (e.ms ?? 0) >= 1000 ? ['느린 응답', `평균 ${ms(e.ms ?? 0)}`, `요청 ${num(e.value)}건`, 'warn'] : null
  }
}

export function build({ session, events, money }: Replay): Reel {
  const reel: Reel = { length: 1, visits: [], moments: [], lanes: [], away: [], money: [] }
  // [real time, time on the reel]: straight stretches between them.
  const knots: [number, number][] = []
  let t = 0
  let last = time(events[0]?.at ?? session.startedAt)
  let paused = false
  let screen = ''
  knots.push([last, 0])
  for (const e of events) {
    const at = Math.max(last, time(e.at))
    const step = paused && e.kind === 'RESUME' ? Math.min(at - last, AWAY) : at - last
    if (paused && e.kind === 'RESUME') reel.away.push({ from: t, to: t + step })
    t += step
    last = at
    knots.push([at, t])
    if (e.kind === 'PAUSE') paused = true
    if (e.kind === 'RESUME') paused = false
    if (e.kind === 'SCREEN') {
      const open = reel.visits[reel.visits.length - 1]
      if (open) open.to = t
      reel.visits.push({ screen: e.name, label: e.label, from: t, to: t })
      screen = e.name
    }
    const line = read(e)
    if (line)
      reel.moments.push({
        t, at: e.at, kind: line[0], what: line[1], more: line[2], tone: line[3] ?? 'plain', screen,
        mark: e.kind === 'TAP' || !!line[3], stack: e.kind === 'EXCEPTION' ? e.detail : undefined,
      })
  }
  // The last screen stays open until the last report, unless the app was in the background by then.
  if (!paused) t += Math.max(0, Math.min(time(session.lastAt) - last, 60_000))
  knots.push([time(session.lastAt), t])
  const open = reel.visits[reel.visits.length - 1]
  if (open) open.to = t
  reel.length = Math.max(1, t)

  const place = (at: number) => {
    const i = knots.findIndex(([real]) => real >= at)
    if (i <= 0) return i < 0 ? reel.length : 0
    const [a, x] = knots[i - 1]!
    const [b, y] = knots[i]!
    return b === a ? y : x + ((at - a) / (b - a)) * (y - x)
  }
  for (const m of money) {
    const at = place(time(m.at))
    reel.money.push({ t: at, balance: m.balance })
    reel.moments.push({ t: at, at: m.at, kind: '재화', what: reason(m.reason), more: `${signed(m.delta)} → ${num(m.balance)}`, tone: 'plain', screen: visitAt(reel, at)?.screen ?? '' })
  }
  reel.moments.sort((a, b) => a.t - b.t)
  for (const v of reel.visits) {
    const lane = reel.lanes.find((l) => l.screen === v.screen)
    if (lane) lane.total += v.to - v.from
    else reel.lanes.push({ screen: v.screen, label: v.label, total: v.to - v.from })
  }
  return reel
}

const visitAt = (reel: Reel, t: number) => reel.visits.findLast((v) => v.from <= t)

/** What was on the phone at that moment. */
export function stateAt(reel: Reel, t: number) {
  const visit = visitAt(reel, t)
  return {
    visit,
    away: reel.away.some((a) => a.from <= t && t < a.to),
    balance: reel.money.findLast((m) => m.t <= t)?.balance,
    recent: reel.moments.filter((m) => m.t <= t && m.kind !== '화면').slice(-5).reverse(),
  }
}

/** 83000 → 1:23 */
export function stamp(t: number) {
  const s = Math.floor(t / 1000)
  const pad = (n: number) => String(n).padStart(2, '0')
  return s >= 3600 ? `${Math.floor(s / 3600)}:${pad(Math.floor((s % 3600) / 60))}:${pad(s % 60)}` : `${Math.floor(s / 60)}:${pad(s % 60)}`
}
