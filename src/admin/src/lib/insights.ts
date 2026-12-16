import { dec, num, span } from './format'
import type { Flows } from './types'

export interface Finding {
  weight: number
  title: string
  why: string
  /** the screen to look at next */
  screen: string
}

/** Screens people leave the game from on purpose: the home, and the login screen has its own rule. */
const HOME = new Set(['Hub', 'Login'])

/** What an operator should look at first. Screens with few visits are left out: chance alone makes them extreme. */
export function findings(f: Flows): Finding[] {
  const enough = Math.max(20, f.sessions * 0.02)
  const label = (id: string) => f.names.find((n) => n.id === id)?.label ?? id
  const list: Finding[] = []
  const screens = f.screens.filter((s) => s.visits >= enough)
  const typical = screens.reduce((s, x) => s + x.exits, 0) / Math.max(1, screens.reduce((s, x) => s + x.visits, 0))
  for (const s of screens) {
    const exit = s.exits / s.visits
    if (!HOME.has(s.id) && exit > typical * 2 && exit > 0.05)
      list.push({ weight: exit * s.exits, title: `「${s.label}」에서 게임을 끄는 일이 잦습니다`, why: `방문 ${num(s.visits)}번 중 ${dec(100 * exit)}%가 마지막 화면이었습니다. 전체 평균은 ${dec(100 * typical)}%입니다.`, screen: s.id })
    const bounce = s.bounces / s.visits
    if (bounce > 0.06)
      list.push({ weight: bounce * s.bounces, title: `「${s.label}」에 들어왔다 바로 나갑니다`, why: `${dec(100 * bounce)}%가 3초 안에 앞 화면으로 돌아갔습니다. 버튼을 헷갈렸거나 찾던 것이 없었을 수 있습니다.`, screen: s.id })
    if (s.exceptions / s.visits > 0.01)
      list.push({ weight: s.exceptions * 3, title: `「${s.label}」에서 앱 예외가 납니다`, why: `방문 ${num(s.visits)}번에 예외 ${num(s.exceptions)}번입니다.`, screen: s.id })
    if (s.fps !== undefined && s.fps < 40)
      list.push({ weight: (45 - s.fps) * 4, title: `「${s.label}」 화면이 끊깁니다`, why: `평균 초당 ${dec(s.fps)}장을 그립니다. 60장이 목표입니다.`, screen: s.id })
  }
  for (const b of f.buttons.filter((x) => x.taps >= enough && x.rage / x.taps > 0.02))
    list.push({ weight: b.rage * 2, title: `「${label(b.screen)}」의 ${b.caption} 버튼을 연달아 누릅니다`, why: `1.5초 안에 세 번 넘게 누른 일이 ${num(b.rage)}번 있었습니다. 반응이 늦거나 눌린 표시가 없는지 보세요.`, screen: b.screen })
  return list.sort((a, b) => b.weight - a.weight)
}

export const seconds = (n: number) => (n < 10 ? dec(n) + '초' : span(n))
