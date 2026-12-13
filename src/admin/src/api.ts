// Calls to /admin/api. Every error body is {"code", "message"}; message is Korean text the page can show.

export type Role = 'VIEWER' | 'OPERATOR' | 'ADMIN'

export interface Session {
  adminId: number
  loginId: string
  role: Role
  accessToken: string
  expiresAt: string
}

export interface UserRow {
  userId: number
  provider: 'GUEST' | 'GOOGLE'
  status: 'ACTIVE' | 'SUSPENDED' | 'BANNED'
  createdAt: string
  lastLoginAt?: string
  agencyId?: number
  agencyName?: string
  level?: number
  currency?: number
}

export interface Ledger {
  id: number
  delta: number
  balanceAfter: number
  reason: string
  refType?: string
  refId?: number
  at: string
}

export interface Sanction {
  id: number
  kind: 'WARNING' | 'SUSPEND' | 'BAN' | 'LIFT'
  reason: string
  startsAt: string
  endsAt?: string
  adminLoginId: string
  createdAt: string
}

export interface Audit {
  id: number
  action: 'GRANT' | 'REVOKE'
  currencyDelta: number
  itemName?: string
  itemQty: number
  reason: string
  beforeValue: number
  afterValue: number
  adminLoginId: string
  createdAt: string
}

export interface Detail {
  user: UserRow
  artists: number
  releases: number
  unlockedSongs: number
  trueEndingAt?: string
  unclaimedMail: number
  ledger: Ledger[]
  sanctions: Sanction[]
  audits: Audit[]
  items: Holding[]
}

export interface Holding {
  itemId: number
  code: string
  name: string
  quantity: number
}

export interface Item {
  id: number
  code: string
  name: string
  type?: string
}

export interface Day {
  date: string
  dau: number
  newUsers: number
  releases: number
  currencyIssued: number
  currencySpent: number
  auctionsWon: number
  auctionAveragePrice: number
  auctionTopPrice: number
}

export interface Stats {
  totalUsers: number
  totalAgencies: number
  days: Day[]
}

export interface Operator {
  id: number
  loginId: string
  role: Role
  lastLoginAt?: string
  createdAt: string
}

export class ApiError extends Error {
  readonly status: number
  readonly code: string

  constructor(status: number, code: string, message: string) {
    super(message)
    this.status = status
    this.code = code
  }
}

const KEY = 'musictycoon.admin.session'

export function loadSession(): Session | null {
  const raw = sessionStorage.getItem(KEY)
  if (!raw) return null
  const session = JSON.parse(raw) as Session
  return new Date(session.expiresAt).getTime() > Date.now() ? session : null
}

export function saveSession(session: Session | null) {
  if (session) sessionStorage.setItem(KEY, JSON.stringify(session))
  else sessionStorage.removeItem(KEY)
}

let onExpired: () => void = () => {}
export function whenExpired(handler: () => void) {
  onExpired = handler
}

async function call<T>(method: string, path: string, body?: unknown): Promise<T> {
  const session = loadSession()
  const response = await fetch('/admin/api' + path, {
    method,
    headers: {
      Accept: 'application/json',
      ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
      ...(session ? { Authorization: 'Bearer ' + session.accessToken } : {}),
    },
    body: body === undefined ? undefined : JSON.stringify(body),
  })
  if (response.status === 401 && path !== '/auth/login') {
    saveSession(null)
    onExpired()
    throw new ApiError(401, 'UNAUTHORIZED', '다시 로그인해 주세요.')
  }
  const text = await response.text()
  const data = text ? JSON.parse(text) : null
  if (!response.ok) {
    if (response.status === 403) throw new ApiError(403, 'FORBIDDEN', '이 작업을 할 권한이 없습니다.')
    throw new ApiError(response.status, data?.code ?? 'ERROR', data?.message ?? '요청을 처리하지 못했습니다.')
  }
  return data as T
}

export const api = {
  login: (loginId: string, password: string) => call<Session>('POST', '/auth/login', { loginId, password }),
  searchUsers: (query: string) => call<UserRow[]>('GET', '/users?query=' + encodeURIComponent(query)),
  user: (userId: number) => call<Detail>('GET', `/users/${userId}`),
  grant: (userId: number, amount: number, reason: string) =>
    call<Audit>('POST', `/users/${userId}/grant`, { amount, reason }),
  revoke: (userId: number, amount: number, reason: string) =>
    call<Audit>('POST', `/users/${userId}/revoke`, { amount, reason }),
  grantItem: (userId: number, itemId: number, quantity: number, reason: string) =>
    call<Audit>('POST', `/users/${userId}/grant-item`, { itemId, quantity, reason }),
  revokeItem: (userId: number, itemId: number, quantity: number, reason: string) =>
    call<Audit>('POST', `/users/${userId}/revoke-item`, { itemId, quantity, reason }),
  items: () => call<Item[]>('GET', '/items'),
  createItem: (code: string, name: string, type: string) => call<Item>('POST', '/items', { code, name, type }),
  sanction: (userId: number, kind: Sanction['kind'], reason: string, days?: number) =>
    call<Sanction>('POST', `/users/${userId}/sanctions`, { kind, reason, days }),
  stats: (days: number) => call<Stats>('GET', `/stats?days=${days}`),
  operators: () => call<Operator[]>('GET', '/admins'),
  createOperator: (loginId: string, password: string, role: Role) =>
    call<Operator>('POST', '/admins', { loginId, password, role }),
  changeRole: (id: number, role: Role) => call<Operator>('PUT', `/admins/${id}/role`, { role }),
}

export const can = {
  operate: (role: Role) => role === 'OPERATOR' || role === 'ADMIN',
  manageOperators: (role: Role) => role === 'ADMIN',
}

export const fmt = {
  number: (n?: number) => (n === undefined || n === null ? '—' : n.toLocaleString('ko-KR')),
  time: (iso?: string) => (iso ? new Date(iso).toLocaleString('ko-KR', { hour12: false }) : '—'),
}

export const label = {
  status: { ACTIVE: '정상', SUSPENDED: '기간 정지', BANNED: '영구 정지' } as Record<string, string>,
  provider: { GUEST: '게스트', GOOGLE: 'Google' } as Record<string, string>,
  sanction: { WARNING: '경고', SUSPEND: '기간 정지', BAN: '영구 정지', LIFT: '해제' } as Record<string, string>,
  role: { VIEWER: '조회 전용', OPERATOR: '지급 · 회수 · 제재', ADMIN: '관리자' } as Record<string, string>,
}
