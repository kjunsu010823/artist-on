// Calls to /admin/api. Every error body is {"code", "message"}; message is Korean text the page can show.
import type { Session } from './types'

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

export function expire() {
  saveSession(null)
  onExpired()
}

async function call<T>(method: string, path: string, body?: unknown): Promise<T> {
  const session = loadSession()
  let response: Response
  try {
    response = await fetch('/admin/api' + path, {
      method,
      headers: {
        Accept: 'application/json',
        ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
        ...(session ? { Authorization: 'Bearer ' + session.accessToken } : {}),
      },
      body: body === undefined ? undefined : JSON.stringify(body),
    })
  } catch {
    throw new ApiError(0, 'NETWORK', '서버에 연결할 수 없습니다.')
  }
  if (response.status === 401 && path !== '/auth/login') {
    expire()
    throw new ApiError(401, 'UNAUTHORIZED', '다시 로그인해 주세요.')
  }
  const text = await response.text()
  let data: { code?: string; message?: string } | null = null
  try {
    data = text ? JSON.parse(text) : null
  } catch {
    throw new ApiError(response.status, 'BAD_RESPONSE', '서버에 연결할 수 없습니다.')
  }
  if (!response.ok) {
    if (response.status === 403) throw new ApiError(403, 'FORBIDDEN', '이 작업을 할 권한이 없습니다.')
    throw new ApiError(response.status, data?.code ?? 'ERROR', data?.message ?? '요청을 처리하지 못했습니다.')
  }
  return data as T
}

export const get = <T>(path: string) => call<T>('GET', path)
export const post = <T>(path: string, body?: unknown) => call<T>('POST', path, body ?? {})
export const put = <T>(path: string, body: unknown) => call<T>('PUT', path, body)

export const messageOf = (error: unknown) =>
  error instanceof ApiError ? error.message : '화면에서 문제가 생겼습니다. 새로고침해 주세요.'
