// Shared pieces: modules, stats, tables, tags, forms, dialogs, toasts.
import type { UseQueryResult } from '@tanstack/react-query'
import { AlertTriangle, CheckCircle2, CircleAlert, Info, X } from 'lucide-react'
import { createContext, useContext, useEffect, useId, useRef, useState, useSyncExternalStore, type ReactNode } from 'react'
import { messageOf } from '../lib/api'
import type { Role, Session } from '../lib/types'

export const SessionContext = createContext<Session | null>(null)
export function useSession(): Session {
  const session = useContext(SessionContext)
  if (!session) throw new Error('no session')
  return session
}
const ORDER: Role[] = ['VIEWER', 'OPERATOR', 'ADMIN']
export const useCan = (role: Role) => ORDER.indexOf(useSession().role) >= ORDER.indexOf(role)

export function Page({ title, about, tools, children }: { title: ReactNode; about?: ReactNode; tools?: ReactNode; children: ReactNode }) {
  return (
    <>
      <div className="page-head">
        <div>
          <h1>{title}</h1>
          {about && <p>{about}</p>}
        </div>
        {tools && <div className="tools">{tools}</div>}
      </div>
      {children}
    </>
  )
}

export function Module({
  title,
  about,
  tools,
  span = 'c12',
  flush,
  lit,
  children,
}: {
  title?: ReactNode
  about?: ReactNode
  tools?: ReactNode
  span?: string
  flush?: boolean
  lit?: boolean
  children: ReactNode
}) {
  return (
    <section className={`module ${span} ${lit ? 'lit' : ''}`}>
      {title && (
        <header>
          <h2>{title}</h2>
          {about && <p>{about}</p>}
          {tools && <div className="tools">{tools}</div>}
        </header>
      )}
      <div className={flush ? 'flush' : 'body'}>{children}</div>
    </section>
  )
}

export function Stats({ children }: { children: ReactNode }) {
  return <dl className="stats">{children}</dl>
}

export function Stat({ label, value, unit, note, trend }: { label: string; value: ReactNode; unit?: string; note?: ReactNode; trend?: number[] }) {
  return (
    <div className="stat">
      <dt>{label}</dt>
      <dd>
        {value}
        {unit && <small>{unit}</small>}
      </dd>
      {note && <p>{note}</p>}
      {trend && <Spark values={trend} />}
    </div>
  )
}

export function Spark({ values }: { values: number[] }) {
  const max = Math.max(...values, 0.0001)
  const n = Math.max(values.length - 1, 1)
  const points = values.map((v, i) => `${((i / n) * 100).toFixed(2)},${(20 - (v / max) * 18).toFixed(2)}`).join(' ')
  return (
    <svg className="spark" viewBox="0 0 100 22" preserveAspectRatio="none" aria-hidden>
      <polyline points={points} fill="none" stroke="#8a979c" strokeWidth="1.5" vectorEffect="non-scaling-stroke" />
    </svg>
  )
}

/** Shows a query's data, or why there is none. Old data stays visible while new data loads. */
export function Load<T>({ query, children }: { query: UseQueryResult<T>; children: (data: T) => ReactNode }) {
  if (query.data !== undefined)
    return (
      <>
        {query.isError && <Note tone="warn">새로 불러오지 못해 이전 값을 보여 줍니다. {messageOf(query.error)}</Note>}
        {children(query.data)}
      </>
    )
  if (query.isError)
    return (
      <div className="empty">
        <p>{messageOf(query.error)}</p>
        <button className="btn" style={{ marginTop: 10 }} onClick={() => void query.refetch()}>
          다시 불러오기
        </button>
      </div>
    )
  return <div className="loading">불러오는 중…</div>
}

export interface Column<T> {
  head: string
  cell: (row: T) => ReactNode
  num?: boolean
  width?: number | string
}

export function Table<T>({
  rows,
  columns,
  rowKey,
  onPick,
  picked,
  empty = '아직 기록이 없습니다.',
  tall,
}: {
  rows: T[]
  columns: Column<T>[]
  rowKey: (row: T, index: number) => string | number
  onPick?: (row: T) => void
  picked?: (row: T) => boolean
  empty?: ReactNode
  tall?: boolean
}) {
  if (!rows.length) return <div className="empty">{empty}</div>
  return (
    <div className={tall ? 'tall' : undefined}>
      <table>
        <thead>
          <tr>
            {columns.map((c) => (
              <th key={c.head} className={c.num ? 'num' : undefined} style={{ width: c.width }}>
                {c.head}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {rows.map((row, i) => (
            <tr
              key={rowKey(row, i)}
              className={[onPick && 'go', picked?.(row) && 'on'].filter(Boolean).join(' ') || undefined}
              tabIndex={onPick ? 0 : undefined}
              onClick={onPick && (() => onPick(row))}
              onKeyDown={onPick && ((e) => e.key === 'Enter' && e.target === e.currentTarget && onPick(row))}
            >
              {columns.map((c) => (
                <td key={c.head} className={c.num ? 'num' : undefined}>
                  {c.cell(row)}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

export type Tone = 'plain' | 'good' | 'warn' | 'crit' | 'lit'
const TONE_ICON = { good: CheckCircle2, warn: AlertTriangle, crit: CircleAlert }

export function Tag({ tone = 'plain', children }: { tone?: Tone; children: ReactNode }) {
  const Icon = tone === 'plain' || tone === 'lit' ? null : TONE_ICON[tone]
  return (
    <span className={'tag ' + tone}>
      {Icon && <Icon aria-hidden />}
      {children}
    </span>
  )
}

export function Note({ tone = 'plain', children }: { tone?: 'plain' | 'good' | 'warn' | 'crit'; children: ReactNode }) {
  const Icon = tone === 'plain' ? Info : TONE_ICON[tone]
  return (
    <div className={'note ' + tone} role={tone === 'crit' ? 'alert' : undefined}>
      <Icon aria-hidden />
      <div>{children}</div>
    </div>
  )
}

export function Segmented<T extends string | number>({ label, value, options, onChange }: { label: string; value: T; options: [T, string][]; onChange: (value: T) => void }) {
  return (
    <div className="seg" role="group" aria-label={label}>
      {options.map(([id, text]) => (
        <button key={id} type="button" aria-pressed={id === value} onClick={() => onChange(id)}>
          {text}
        </button>
      ))}
    </div>
  )
}

export function Tabs<T extends string>({ value, options, onChange }: { value: T; options: [T, string][]; onChange: (value: T) => void }) {
  return (
    <div className="tabs" role="tablist">
      {options.map(([id, text]) => (
        <button key={id} role="tab" aria-selected={id === value} onClick={() => onChange(id)}>
          {text}
        </button>
      ))}
    </div>
  )
}

export function Field({ label, hint, children }: { label: string; hint?: ReactNode; children: ReactNode }) {
  return (
    <label className="field">
      <span>{label}</span>
      {children}
      {hint && <em>{hint}</em>}
    </label>
  )
}

export function Dialog({ title, wide, onClose, children }: { title: string; wide?: boolean; onClose: () => void; children: ReactNode }) {
  const id = useId()
  const box = useRef<HTMLDivElement>(null)
  useEffect(() => {
    const before = document.activeElement as HTMLElement | null
    const first = box.current?.querySelector<HTMLElement>('input, textarea, select') ?? box.current?.querySelector<HTMLElement>('button')
    first?.focus()
    return () => before?.focus()
  }, [])
  return (
    <div className="veil" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <div
        ref={box}
        className={'dialog' + (wide ? ' wide' : '')}
        role="dialog"
        aria-modal
        aria-labelledby={id}
        onKeyDown={(e) => {
          if (e.key === 'Escape') onClose()
          if (e.key === 'Tab') keepInside(e, box.current!)
        }}
      >
        <header>
          <h2 id={id}>{title}</h2>
          <button className="btn quiet" onClick={onClose} aria-label="닫기">
            <X />
          </button>
        </header>
        <div className="body">{children}</div>
      </div>
    </div>
  )
}

function keepInside(e: React.KeyboardEvent, box: HTMLElement) {
  const all = [...box.querySelectorAll<HTMLElement>('button, input, select, textarea, a[href]')].filter((x) => !x.hasAttribute('disabled'))
  const last = all[all.length - 1]
  if (!last) return
  if (e.shiftKey && document.activeElement === all[0]) {
    e.preventDefault()
    last.focus()
  } else if (!e.shiftKey && document.activeElement === last) {
    e.preventDefault()
    all[0]!.focus()
  }
}

/** A dialog that runs one action. The button says what happens; the dialog stays open with the reason when it fails. */
export function ActionDialog({
  title,
  action,
  danger,
  disabled,
  wide,
  run,
  onClose,
  children,
}: {
  title: string
  action: string
  danger?: boolean
  disabled?: boolean
  wide?: boolean
  run: () => Promise<unknown>
  onClose: () => void
  children?: ReactNode
}) {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  return (
    <Dialog title={title} wide={wide} onClose={onClose}>
      <form
        className="form"
        onSubmit={async (e) => {
          e.preventDefault()
          setBusy(true)
          setError('')
          try {
            await run()
            onClose()
          } catch (err) {
            setError(messageOf(err))
            setBusy(false)
          }
        }}
      >
        {children}
        {error && <Note tone="crit">{error}</Note>}
        <div className="row end">
          <button type="button" className="btn" onClick={onClose}>
            닫기
          </button>
          <button className={'btn main' + (danger ? ' danger' : '')} disabled={busy || disabled}>
            {busy ? '처리 중…' : action}
          </button>
        </div>
      </form>
    </Dialog>
  )
}

// ---- toasts ----
interface Toast {
  id: number
  tone: 'good' | 'warn' | 'crit'
  text: ReactNode
}
let toasts: Toast[] = []
let nextToast = 1
const watchers = new Set<() => void>()
const changeToasts = (next: Toast[]) => {
  toasts = next
  watchers.forEach((w) => w())
}

export function toast(text: ReactNode, tone: Toast['tone'] = 'good') {
  const id = nextToast++
  changeToasts([...toasts, { id, tone, text }].slice(-4))
  setTimeout(() => changeToasts(toasts.filter((t) => t.id !== id)), tone === 'good' ? 4000 : 9000)
}

export function Toasts() {
  const list = useSyncExternalStore(
    (w) => {
      watchers.add(w)
      return () => watchers.delete(w)
    },
    () => toasts,
  )
  return (
    <div className="toasts" role="status">
      {list.map((t) => {
        const Icon = TONE_ICON[t.tone]
        return (
          <div key={t.id} className={'toast ' + t.tone}>
            <Icon aria-hidden />
            <div>{t.text}</div>
            <button className="btn quiet tiny" aria-label="알림 닫기" onClick={() => changeToasts(toasts.filter((x) => x.id !== t.id))}>
              <X />
            </button>
          </div>
        )
      })}
    </div>
  )
}

/** Re-renders every `ms` so clocks and countdowns move. */
export function useNow(ms = 1000) {
  const [now, setNow] = useState(Date.now())
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), ms)
    return () => clearInterval(timer)
  }, [ms])
  return now
}
