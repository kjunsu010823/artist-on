import { useQuery } from '@tanstack/react-query'
import { ArrowLeft, ArrowRight, Plus, X } from 'lucide-react'
import { useMemo, useRef, useState } from 'react'
import { useSearchParams } from 'react-router'
import { get } from '../lib/api'
import { dec, num, percent } from '../lib/format'
import { findings, seconds } from '../lib/insights'
import type { FlowPath, Flows as Data, FunnelStep, RoomId } from '../lib/types'
import { Figure, flow, heat, OTHER, SERIES } from '../ui/charts'
import { Measure } from '../ui/gauges'
import { Load, Module, Note, Page, Segmented, Stat, Stats, Table, Tag } from '../ui/kit'

/** A color per part of the building, the same everywhere on this page. */
const ROOM: Record<RoomId, [string, string]> = {
  STUDIO: ['녹음실', SERIES[1]!],
  OFFICE: ['기획실', SERIES[0]!],
  LOUNGE: ['대기실', SERIES[2]!],
  PRACTICE: ['연습실', SERIES[3]!],
  HUB: ['사옥', SERIES[6]!],
  OUTSIDE: ['바깥', SERIES[4]!],
}

export default function Flows() {
  const [params, setParams] = useSearchParams()
  const set = (key: string, value: string) => {
    const next = new URLSearchParams(params)
    value ? next.set(key, value) : next.delete(key)
    setParams(next, { replace: true })
  }
  const days = Number(params.get('days') ?? 7)
  const filter = new URLSearchParams({ days: String(days), platform: params.get('platform') ?? '', version: params.get('version') ?? '', who: params.get('who') ?? '' }).toString()
  const flows = useQuery({ queryKey: ['flows', filter], queryFn: () => get<Data>('/ops/flows?' + filter), placeholderData: (old) => old, staleTime: 60_000 })
  const data = flows.data
  return (
    <Page title="화면 흐름" about="유저가 어느 화면에서 어디로 가고, 어디서 멈추고, 어디서 게임을 끄는지 봅니다.">
      <div className="filters">
        <Segmented
          label="기간"
          value={days}
          options={[
            [1, '오늘'],
            [7, '7일'],
            [14, '14일'],
            [30, '30일'],
          ]}
          onChange={(d) => set('days', String(d))}
        />
        <Segmented
          label="유저"
          value={params.get('who') ?? ''}
          options={[
            ['', '모두'],
            ['NEW', '가입 첫날'],
            ['RETURNING', '다시 온 유저'],
          ]}
          onChange={(w) => set('who', w)}
        />
        <select aria-label="플랫폼" value={params.get('platform') ?? ''} onChange={(e) => set('platform', e.target.value)}>
          <option value="">모든 기기</option>
          {data?.platforms.map((p) => <option key={p}>{p}</option>)}
        </select>
        <select aria-label="앱 버전" value={params.get('version') ?? ''} onChange={(e) => set('version', e.target.value)}>
          <option value="">모든 버전</option>
          {data?.versions.map((v) => <option key={v}>{v}</option>)}
        </select>
        {flows.isFetching && <span className="small muted">계산하는 중…</span>}
      </div>
      <Load query={flows}>{(f) => (f.sessions ? <Body f={f} filter={filter} /> : <Note>이 조건에 맞는 세션이 없습니다. 기간을 늘리거나 필터를 풀어 보세요.</Note>)}</Load>
    </Page>
  )
}

function Body({ f, filter }: { f: Data; filter: string }) {
  const [start, setStart] = useState('')
  const [forward, setForward] = useState(true)
  const path = useRef<HTMLDivElement>(null)
  const label = (id: string) => f.names.find((n) => n.id === id)?.label ?? id
  const look = (screen: string, ahead: boolean) => {
    setStart(screen)
    setForward(ahead)
    path.current?.scrollIntoView({ behavior: 'smooth', block: 'start' })
  }
  const visits = f.screens.reduce((s, x) => s + x.visits, 0)
  const bounces = f.screens.reduce((s, x) => s + x.bounces, 0)
  const longest = [...f.screens].filter((s) => s.sessions > f.sessions * 0.05).sort((a, b) => b.dwell - a.dwell)[0]
  const exit = [...f.screens].sort((a, b) => b.exits - a.exits)[0]
  const found = useMemo(() => findings(f), [f])
  return (
    <>
      <Stats>
        <Stat label="세션" value={num(f.allSessions)} unit="번" note={f.allSessions > f.sessions ? `최근 ${num(f.sessions)}번으로 계산` : '모두 계산에 넣음'} />
        <Stat label="세션마다 화면" value={dec(visits / f.sessions)} unit="개" note={`서로 다른 화면 ${num(f.screens.length)}개`} />
        <Stat label="가장 오래 머무는 화면" value={longest ? seconds(longest.dwell) : '—'} note={longest?.label} />
        <Stat label="가장 많이 끄는 화면" value={exit ? percent(exit.exits, f.sessions) : '—'} note={exit?.label} />
        <Stat label="바로 되돌아감" value={percent(bounces, visits)} note="3초 안에 앞 화면으로" />
        <Stat label="연달아 누름" value={num(f.buttons.reduce((s, b) => s + b.rage, 0))} unit="번" note="반응이 없다고 느낀 버튼" />
      </Stats>
      <div className="grid">
        <div className="c12" ref={path}>
          <PathView f={f} filter={filter} start={start} forward={forward} onStart={setStart} onForward={setForward} />
        </div>
        <Module span="c5" title="눈에 띄는 점" about="평소와 다른 화면부터" flush>
          {found.length ? (
            <ul className="findings">
              {found.slice(0, 6).map((x) => (
                <li key={x.title}>
                  <b>{x.title}</b>
                  <p>{x.why}</p>
                  <button className="btn tiny" onClick={() => look(x.screen, false)}>
                    오는 길 보기
                  </button>
                </li>
              ))}
            </ul>
          ) : (
            <div className="empty">다른 화면보다 유난히 나쁜 곳이 없습니다.</div>
          )}
        </Module>
        <Moves f={f} label={label} />
        <Funnel f={f} filter={filter} />
        <Module span="c12" title="화면별 기록" about="줄을 누르면 그 화면에서 어디로 가는지 봅니다" flush>
          <Table
            rows={f.screens}
            rowKey={(s) => s.id}
            onPick={(s) => look(s.id, true)}
            columns={[
              { head: '화면', cell: (s) => <span className="nowrap"><i className="dot" style={{ background: ROOM[s.room][1] }} />{s.label}</span> },
              { head: '방문', num: true, cell: (s) => <Measure share={s.visits / Math.max(...f.screens.map((x) => x.visits))}>{num(s.visits)}</Measure> },
              { head: '들른 세션', num: true, cell: (s) => percent(s.sessions, f.sessions) },
              { head: '머문 시간', num: true, cell: (s) => seconds(s.dwell) },
              { head: '오래 머문 10%', num: true, cell: (s) => seconds(s.dwell90) + '+' },
              { head: '여기서 끔', num: true, cell: (s) => percent(s.exits, s.visits) },
              { head: '바로 되돌아감', num: true, cell: (s) => <span className={s.bounces / s.visits > 0.06 ? 'down' : undefined}>{percent(s.bounces, s.visits)}</span> },
              { head: '누른 수/방문', num: true, cell: (s) => dec(s.taps / s.visits) },
              { head: '요청 실패', num: true, cell: (s) => num(s.apiErrors) },
              { head: '예외', num: true, cell: (s) => <span className={s.exceptions ? 'down' : undefined}>{num(s.exceptions)}</span> },
              { head: 'fps', num: true, cell: (s) => <span className={s.fps !== undefined && s.fps < 40 ? 'down' : undefined}>{dec(s.fps)}</span> },
            ]}
          />
        </Module>
        <Buttons f={f} label={label} />
      </div>
    </>
  )
}

const nodeKey = (step: number, id: string) => step + '|' + id

/** Where sessions go from one screen, step by step; or, turned around, where they came from. */
function PathView({ f, filter, start, forward, onStart, onForward }: { f: Data; filter: string; start: string; forward: boolean; onStart: (s: string) => void; onForward: (f: boolean) => void }) {
  const [steps, setSteps] = useState(4)
  const path = useQuery({
    queryKey: ['path', filter, start, forward, steps],
    queryFn: () => get<FlowPath>(`/ops/flows/path?${filter}&start=${encodeURIComponent(start)}&forward=${forward}&steps=${steps}`),
    placeholderData: (old) => old,
    staleTime: 60_000,
  })
  const p = path.data
  const rooms = new Map(f.names.map((n) => [n.id, n.room]))
  const color = (id: string) => (id.startsWith('(') ? OTHER : ROOM[rooms.get(id) ?? 'OUTSIDE'][1])
  const option = useMemo(() => {
    if (!p) return {}
    const first = Math.min(...p.nodes.map((n) => n.step))
    return flow(
      p.nodes.map((n) => ({ name: nodeKey(n.step, n.id), label: n.label, color: color(n.id), depth: n.step - first })),
      p.links.map((l) =>
        // Backwards the server walks from the screen to what came before; on the page time still runs left to right.
        p.forward
          ? { from: nodeKey(l.step, l.from), to: nodeKey(l.step + 1, l.to), value: l.count }
          : { from: nodeKey(l.step - 1, l.to), to: nodeKey(l.step, l.from), value: l.count },
      ),
      (v) => num(v) + '세션',
      { measure: '세션', right: 130 },
    )
  }, [p])
  const name = f.names.find((n) => n.id === start)?.label
  const used = [...new Set(p?.nodes.map((n) => rooms.get(n.id)).filter(Boolean) as RoomId[])]
  return (
    <Figure
      title={start ? (forward ? `「${name ?? start}」 다음에 가는 곳` : `「${name ?? start}」에 오는 길`) : '게임을 켠 뒤 가는 길'}
      about={p ? `${num(p.sessions)}세션 · 화면을 누르면 거기서 다시 시작합니다` : undefined}
      height={430}
      empty={path.isError ? '경로를 불러오지 못했습니다.' : p && !p.sessions && '이 화면에 들른 세션이 없습니다.'}
      legend={[...used.map((r) => ({ name: ROOM[r][0], color: ROOM[r][1], box: true })), { name: '종료·기타', color: OTHER, box: true }]}
      onPick={(pick) => {
        const id = pick.name.split('|')[1]
        if (id && !id.startsWith('(') && !pick.name.includes('>')) onStart(id)
      }}
      tools={
        <>
          <select aria-label="시작 화면" value={start} style={{ width: 'auto', padding: '2px 8px' }} onChange={(e) => onStart(e.target.value)}>
            <option value="">앱을 켠 때</option>
            {f.screens.map((s) => (
              <option key={s.id} value={s.id}>
                {s.label}
              </option>
            ))}
          </select>
          <button className="btn tiny" disabled={!start} title={start ? undefined : '먼저 화면을 고르세요'} onClick={() => onForward(!forward)}>
            {forward ? <ArrowRight /> : <ArrowLeft />}
            {forward ? '다음' : '이전'}
          </button>
          <Segmented label="단계" value={steps} options={[[3, '3단계'], [4, '4단계'], [6, '6단계']]} onChange={setSteps} />
        </>
      }
      option={option}
      table={() => ({
        heads: ['단계', '어디서', '어디로', '세션'],
        rows: [...(p?.links ?? [])].sort((a, b) => Math.abs(a.step) - Math.abs(b.step) || b.count - a.count).map((l) => {
          const label = (id: string) => p!.nodes.find((n) => n.id === id)?.label ?? id
          return [Math.abs(l.step) + 1, label(forward ? l.from : l.to), label(forward ? l.to : l.from), num(l.count)]
        }),
      })}
    />
  )
}

/** Every move between two screens at once. A row adds up to 100%: where people go from there. */
function Moves({ f, label }: { f: Data; label: (id: string) => string }) {
  const screens = f.screens.slice(0, 13).map((s) => s.id)
  const out = new Map(screens.map((s) => [s, f.moves.filter((m) => m.from === s).reduce((n, m) => n + m.count, 0)]))
  const cells = screens.flatMap((from, y) => screens.map((to, x): [number, number, number] => [x, y, Math.round((100 * (f.moves.find((m) => m.from === from && m.to === to)?.count ?? 0)) / Math.max(1, out.get(from)!))]))
  return (
    <Figure
      span="c7"
      title="화면에서 화면으로"
      about="왼쪽 화면을 떠난 사람이 위쪽 화면으로 간 비율"
      height={410}
      option={heat(screens.map(label), screens.map(label), cells, (v) => (v ? v + '%' : ''), { labels: true, curve: true, top: true })}
      table={() => ({ heads: ['어디서', '어디로', '번'], rows: f.moves.slice(0, 80).map((m) => [label(m.from), label(m.to), num(m.count)]) })}
    />
  )
}

/** From opening the studio to a released song: the loop the whole game turns on. */
const DEFAULT_FUNNEL = ['SCREEN:Hub', 'SCREEN:Room.Studio', 'SCREEN:Production', 'TAP:제작', 'TAP:발매']

/** The operator picks the steps; the server says how many sessions did them in that order. */
function Funnel({ f, filter }: { f: Data; filter: string }) {
  const [steps, setSteps] = useState(DEFAULT_FUNNEL)
  const query = steps.map((s) => 'step=' + encodeURIComponent(s)).join('&')
  const funnel = useQuery({ queryKey: ['funnel', filter, query], queryFn: () => get<FunnelStep[]>(`/ops/flows/funnel?${filter}&${query}`), placeholderData: (old) => old, staleTime: 60_000 })
  const taps = [...new Map(f.buttons.map((b) => [b.name, b])).values()].slice(0, 60)
  const change = (i: number, value: string) => setSteps(steps.map((s, k) => (k === i ? value : s)))
  const rows = funnel.data ?? []
  const first = Math.max(1, rows[0]?.sessions ?? 1)
  return (
    <Module
      span="c12"
      title="단계 이탈"
      about="한 세션 안에서 이 순서대로 했는지 봅니다. 중간에 다른 일을 해도 됩니다."
      flush
      tools={
        <button className="btn tiny" disabled={steps.length >= 8} onClick={() => setSteps([...steps, 'SCREEN:Hub'])}>
          <Plus /> 단계 추가
        </button>
      }
    >
      <ol className="funnel">
        {steps.map((s, i) => {
          const row = rows[i]?.key === s ? rows[i] : undefined
          const before = rows[i - 1]
          const lost = row && before ? before.sessions - row.sessions : 0
          return (
            <li key={i}>
              <span className="pickstep">
                <select aria-label={`${i + 1}단계`} value={s} onChange={(e) => change(i, e.target.value)}>
                  <optgroup label="화면을 엶">
                    {f.names.map((n) => (
                      <option key={n.id} value={'SCREEN:' + n.id}>
                        {n.label}
                      </option>
                    ))}
                  </optgroup>
                  <optgroup label="버튼을 누름">
                    {!taps.some((b) => 'TAP:' + b.name === s) && s.startsWith('TAP:') && <option value={s}>{s.slice(4)} 버튼</option>}
                    {taps.map((b) => (
                      <option key={b.name} value={'TAP:' + b.name}>
                        {b.caption} 버튼
                      </option>
                    ))}
                  </optgroup>
                </select>
                {steps.length > 2 && (
                  <button className="btn quiet tiny" aria-label={`${i + 1}단계 빼기`} onClick={() => setSteps(steps.filter((_, k) => k !== i))}>
                    <X />
                  </button>
                )}
              </span>
              <div className="track">
                <i style={{ width: row ? (100 * row.sessions) / first + '%' : 0 }} />
              </div>
              <span className="num">
                {row ? num(row.sessions) : '—'} <span className="small muted">{row && percent(row.sessions, first)}</span>
              </span>
              {row && before && (
                <span className="between">
                  앞 단계에서 {num(lost)}세션({percent(lost, before.sessions)})이 오지 않음
                  {row.medianSeconds !== undefined && ` · 넘어온 세션은 보통 ${seconds(row.medianSeconds)} 걸림`}
                  {before.lostAt.length > 0 && ` · 오지 않은 세션이 끝난 곳: ${before.lostAt.slice(0, 3).map((m) => `${m.to || '알 수 없음'} ${num(m.count)}`).join(', ')}`}
                </span>
              )}
            </li>
          )
        })}
      </ol>
      {funnel.isError && <div className="empty">단계를 계산하지 못했습니다. 다른 단계를 골라 보세요.</div>}
    </Module>
  )
}

function Buttons({ f, label }: { f: Data; label: (id: string) => string }) {
  const [screen, setScreen] = useState('')
  const rows = f.buttons.filter((b) => !screen || b.screen === screen).slice(0, 40)
  const top = Math.max(1, ...rows.map((b) => b.taps))
  return (
    <Module
      span="c12"
      title="버튼"
      about="무엇을 얼마나 누르고, 어디서 답답해하는지"
      flush
      tools={
        <select aria-label="화면" value={screen} style={{ width: 'auto', padding: '2px 8px' }} onChange={(e) => setScreen(e.target.value)}>
          <option value="">모든 화면</option>
          {[...new Set(f.buttons.map((b) => b.screen))].map((id) => (
            <option key={id} value={id}>
              {label(id)}
            </option>
          ))}
        </select>
      }
    >
      <Table
        tall
        rows={rows}
        rowKey={(b) => b.screen + b.name}
        columns={[
          { head: '버튼', cell: (b) => <>{b.caption} {b.caption !== b.name.replace(/\s+/g, ' ') && <span className="small muted mono">{b.name}</span>}</> },
          { head: '화면', cell: (b) => label(b.screen) },
          { head: '누른 수', num: true, cell: (b) => <Measure share={b.taps / top}>{num(b.taps)}</Measure> },
          { head: '누른 세션', num: true, cell: (b) => percent(b.sessions, f.sessions) },
          { head: '연달아 누름', num: true, cell: (b) => (b.rage / b.taps > 0.02 ? <Tag tone="warn">{num(b.rage)}</Tag> : num(b.rage)) },
        ]}
      />
    </Module>
  )
}
