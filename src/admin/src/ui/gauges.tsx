// Small instruments drawn without a chart library: needle dials, limits and lanes over time.
import type { CSSProperties, ReactNode } from 'react'
import { hhmm, day } from '../lib/format'

const START = -120
const SWEEP = 240
const point = (angle: number, r: number) => {
  const a = ((angle - 90) * Math.PI) / 180
  return [50 + r * Math.cos(a), 50 + r * Math.sin(a)] as const
}
const arc = (from: number, to: number, r: number) => {
  const [x1, y1] = point(START + SWEEP * from, r)
  const [x2, y2] = point(START + SWEEP * to, r)
  return `M${x1.toFixed(2)} ${y1.toFixed(2)} A${r} ${r} 0 ${(to - from) * SWEEP > 180 ? 1 : 0} 1 ${x2.toFixed(2)} ${y2.toFixed(2)}`
}

/** A needle over a scale, like the meters on the desk. The amber and red stretches show where it gets serious. */
export function Dial({ label, share, text, note, warn = 0.7, crit = 0.9 }: { label: string; share: number; text: ReactNode; note?: ReactNode; warn?: number; crit?: number }) {
  const at = Math.max(0, Math.min(1, Number.isFinite(share) ? share : 0))
  const tone = at >= crit ? 'crit' : at >= warn ? 'warn' : 'good'
  return (
    <div className={'dial ' + tone}>
      <svg viewBox="0 0 100 78" aria-hidden>
        <path d={arc(0, warn, 42)} className="zone" />
        <path d={arc(warn, crit, 42)} className="zone warn" />
        <path d={arc(crit, 1, 42)} className="zone crit" />
        {Array.from({ length: 11 }, (_, i) => {
          const [x1, y1] = point(START + (SWEEP * i) / 10, 37)
          const [x2, y2] = point(START + (SWEEP * i) / 10, i % 5 ? 34.5 : 32)
          return <line key={i} x1={x1} y1={y1} x2={x2} y2={y2} className="tick" />
        })}
        <g className="needle" style={{ transform: `rotate(${START + SWEEP * at}deg)` }}>
          <path d="M49 50 L50 12 L51 50 Z" />
        </g>
        <circle cx="50" cy="50" r="4" className="hub" />
      </svg>
      <b>{text}</b>
      <span>{label}</span>
      {note && <small>{note}</small>}
    </div>
  )
}

/** One value against the limit of its rule. The mark stands at two thirds, so values past it still fit. */
export function Limit({ value, threshold, above, tone }: { value?: number; threshold: number; above: boolean; tone: 'good' | 'warn' | 'crit' | 'plain' }) {
  const mark = 66
  const at = value === undefined ? 0 : threshold === 0 ? (value === 0 ? 0 : 100) : Math.max(0, Math.min(100, (value / threshold) * mark))
  const line = threshold === 0 ? 0 : mark
  return (
    <div className={'limit ' + tone} aria-hidden>
      <i className="bad" style={above ? { left: line + '%', right: 0 } : { left: 0, right: 100 - line + '%' }} />
      <i className="now" style={{ width: at + '%' }} />
      <i className="mark" style={{ left: line + '%' }} />
    </div>
  )
}

/** A number with a bar under it, for comparing down a column. */
export function Measure({ share, tone, children }: { share: number; tone?: 'warn' | 'crit'; children: ReactNode }) {
  return (
    <span className={'measure ' + (tone ?? '')}>
      {children}
      <i style={{ width: Math.max(0, Math.min(1, share || 0)) * 100 + '%' }} />
    </span>
  )
}

export interface Stay {
  id: number
  lane: string
  from: number
  to: number
  tone: 'info' | 'warn' | 'crit'
  open?: boolean
  text: string
}

/** Things that lasted a while, one lane per kind, on one time axis that ends now. */
export function Lanes({ stays, from, to, onPick }: { stays: Stay[]; from: number; to: number; onPick: (id: number) => void }) {
  const lanes = [...new Set(stays.map((s) => s.lane))]
  const left = (t: number) => Math.max(0, Math.min(100, (100 * (t - from)) / (to - from)))
  const long = to - from > 36 * 3_600_000
  const ticks = Array.from({ length: 7 }, (_, i) => from + ((to - from) * i) / 6)
  return (
    <div className="lanes">
      {lanes.map((lane) => (
        <div key={lane} className="lane-row">
          <span title={lane}>{lane}</span>
          <div className="track">
            {stays
              .filter((s) => s.lane === lane)
              .map((s) => (
                <button
                  key={s.id}
                  className={s.tone + (s.open ? ' open' : '')}
                  style={{ left: `min(${left(s.from)}%, calc(100% - 7px))`, width: `max(7px, ${left(s.to) - left(s.from)}%)` } as CSSProperties}
                  title={s.text}
                  aria-label={s.text}
                  onClick={() => onPick(s.id)}
                />
              ))}
          </div>
        </div>
      ))}
      <div className="lane-row axis" aria-hidden>
        <span />
        <div className="track">
          {ticks.map((t, i) => (
            <time key={i} style={{ left: (100 * i) / 6 + '%' }}>
              {i === 6 ? '지금' : long ? day(t) : hhmm(t)}
            </time>
          ))}
        </div>
      </div>
    </div>
  )
}

/** How serious something is, from 0 to 100. */
export function Score({ value, tone }: { value: number; tone: 'plain' | 'warn' | 'crit' }) {
  return (
    <div className={'score ' + tone} role="img" aria-label={`위험도 ${value}`}>
      <svg viewBox="0 0 44 44" aria-hidden>
        <circle cx="22" cy="22" r="18" />
        <circle cx="22" cy="22" r="18" pathLength={100} strokeDasharray={`${value} 100`} className="part" />
      </svg>
      <b>{value}</b>
    </div>
  )
}

/** The steps of one setting, such as the cost of each size of song. */
export function Steps({ values }: { values: number[] }) {
  const top = Math.max(...values.map(Math.abs), 0.0001)
  return (
    <span className="mini" aria-hidden>
      {values.map((v, i) => (
        <i key={i} style={{ height: Math.max(6, (100 * Math.abs(v)) / top) + '%' }} />
      ))}
    </span>
  )
}
