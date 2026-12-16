import type { GameEvent, Role } from './types'

const whole = new Intl.NumberFormat('ko-KR', { maximumFractionDigits: 0 })
const fine = new Intl.NumberFormat('ko-KR', { maximumFractionDigits: 1 })

export const num = (n?: number | null) => (n === undefined || n === null ? '—' : whole.format(n))
export const dec = (n?: number | null) => (n === undefined || n === null ? '—' : fine.format(n))
export const signed = (n: number) => (n > 0 ? '+' : '') + whole.format(n)

/** 12,345 → 1.2만. For tiles and axes where the exact number is in the tooltip or table. */
export function short(n: number): string {
  const a = Math.abs(n)
  if (a >= 1e8) return fine.format(n / 1e8) + '억'
  if (a >= 1e4) return fine.format(n / 1e4) + '만'
  return whole.format(n)
}

export const ms = (n: number) => (n >= 1000 ? fine.format(n / 1000) + '초' : (n < 10 ? fine.format(n) : whole.format(n)) + 'ms')
/** 1536 → 1.5KB */
export function bytes(n: number): string {
  const units = ['B', 'KB', 'MB', 'GB', 'TB']
  const i = n < 1 ? 0 : Math.min(units.length - 1, Math.floor(Math.log(n) / Math.log(1024)))
  return fine.format(n / 1024 ** i) + units[i]
}
/** How much bigger or smaller than before, in percent; null when there was nothing to compare. */
export const change = (now: number, before: number) => (before > 0 ? (100 * (now - before)) / before : null)
export const percent = (part: number, all: number) => (all === 0 ? '—' : fine.format((100 * part) / all) + '%')

const KST = 'Asia/Seoul'
const clockFormat = new Intl.DateTimeFormat('ko-KR', { timeZone: KST, hour: '2-digit', minute: '2-digit', second: '2-digit', hourCycle: 'h23' })
const minuteFormat = new Intl.DateTimeFormat('ko-KR', { timeZone: KST, hour: '2-digit', minute: '2-digit', hourCycle: 'h23' })
const fullFormat = new Intl.DateTimeFormat('ko-KR', {
  timeZone: KST,
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
  hourCycle: 'h23',
})
const dayFormat = new Intl.DateTimeFormat('ko-KR', { timeZone: KST, month: 'numeric', day: 'numeric' })

export const clock = (t: string | number | Date) => clockFormat.format(new Date(t))
export const hhmm = (t: string | number | Date) => minuteFormat.format(new Date(t))
export const dateTime = (t?: string) => (t ? fullFormat.format(new Date(t)) : '—')
export const day = (t: string | number | Date) => dayFormat.format(new Date(t))

export function ago(t?: string): string {
  if (!t) return '—'
  const s = Math.max(0, Math.round((Date.now() - new Date(t).getTime()) / 1000))
  if (s < 5) return '방금'
  if (s < 60) return s + '초 전'
  if (s < 3600) return Math.floor(s / 60) + '분 전'
  if (s < 86400) return Math.floor(s / 3600) + '시간 전'
  return Math.floor(s / 86400) + '일 전'
}

export function span(seconds: number): string {
  const s = Math.max(0, Math.round(seconds))
  if (s < 60) return s + '초'
  if (s < 3600) return Math.floor(s / 60) + '분' + (s % 60 ? ' ' + (s % 60) + '초' : '')
  if (s < 86400) return Math.floor(s / 3600) + '시간 ' + Math.floor((s % 3600) / 60) + '분'
  return Math.floor(s / 86400) + '일 ' + Math.floor((s % 86400) / 3600) + '시간'
}

export const countdown = (until: string, now: number) => {
  const s = Math.max(0, Math.round((new Date(until).getTime() - now) / 1000))
  const pad = (n: number) => String(n).padStart(2, '0')
  return s >= 3600 ? `${Math.floor(s / 3600)}:${pad(Math.floor((s % 3600) / 60))}:${pad(s % 60)}` : `${pad(Math.floor(s / 60))}:${pad(s % 60)}`
}

/** <input type="datetime-local"> works in the browser's zone; the server wants an instant. */
export const toInstant = (local: string) => (local ? new Date(local).toISOString() : undefined)

export const can = {
  operate: (role: Role) => role !== 'VIEWER',
  admin: (role: Role) => role === 'ADMIN',
}

const label = (map: Record<string, string>) => (key?: string) => (key ? (map[key] ?? key) : '—')

export const REASON: Record<string, string> = {
  START_FUNDS: '시작 자금',
  RELEASE_REVENUE: '발매 수익',
  GIG_PAY: '일감 보수',
  MAIL_CLAIM: '우편 수령',
  PRODUCTION_REFUND: '제작 취소 환급',
  PRODUCTION_COST: '제작비',
  TRAINING_COST: '훈련비',
  FACILITY_UPGRADE: '시설 개선',
  RECRUIT_COST: '영입 계약금',
  RECRUIT_REFRESH: '영입 후보 교체',
  BID_HOLD: '경매 입찰',
  ADMIN_REVOKE: '운영자 회수',
}
export const reason = label(REASON)
export const roleName = label({ VIEWER: '조회', OPERATOR: '운영', ADMIN: '관리자' })
export const accountStatus = label({ ACTIVE: '정상', SUSPENDED: '기간 정지', BANNED: '영구 정지' })
export const provider = label({ GUEST: '게스트', GOOGLE: 'Google' })
export const sanctionKind = label({ WARNING: '경고', SUSPEND: '기간 정지', BAN: '영구 정지', LIFT: '해제' })
export const room = label({ OFFICE: '기획실', STUDIO: '녹음실', PRACTICE: '연습실' })
export const gigKind = label({ PART_TIME: '알바', EVENT: '행사 대타', DELIVERY: '파트 납품' })
export const artistStatus = label({ IDLE: '대기', TRAINING: '훈련 중', PRODUCING: '녹음 중', ON_GIG: '일감 중', DISCARDED: '계약 종료' })
export const severity = label({ INFO: '참고', WARN: '주의', CRIT: '긴급' })
export const incidentStatus = label({ OPEN: '발생', ACK: '확인함', RESOLVED: '종료' })
export const patchStatus = label({
  DRAFT: '초안',
  REVIEW: '검토 중',
  REJECTED: '반려',
  SCHEDULED: '적용 대기',
  APPLIED: '적용됨',
  ROLLED_BACK: '롤백됨',
  FAILED: '적용 실패',
  CANCELLED: '취소',
})
export const campaignStatus = label({ SCHEDULED: '예약', SENDING: '발송 중', DONE: '완료', CANCELLED: '취소' })
export const RANKS = ['입문', '실무', '숙련', '전문']

/** What the risk detector measured, stored as a small JSON object: [name, readable value]. */
export const evidence = (text: string): [string, string][] =>
  Object.entries(JSON.parse(text) as Record<string, number | string>).map(([name, value]) => [name, typeof value === 'number' && !name.includes('번호') ? num(value) : String(value)])

/** One line for the live feed: [what happened, detail]. */
export function describe(e: GameEvent): [string, string] {
  switch (e.kind) {
    case 'SIGN_UP':
      return ['가입', `유저 ${e.userId} · ${provider(e.text)}`]
    case 'AGENCY':
      return ['기획사 설립', e.agency ?? '']
    case 'RELEASE':
      return ['발매', `${e.text} · 평점 ${e.score}`]
    case 'UNLOCK':
      return ['곡 해금', `「${e.text}」`]
    case 'BID':
      return ['입찰', `${e.text}`]
    case 'SANCTION':
      return ['제재', sanctionKind(e.text)]
    default:
      return [reason(e.text), '']
  }
}
