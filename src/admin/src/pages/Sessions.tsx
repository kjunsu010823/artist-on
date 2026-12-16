import { useQuery } from '@tanstack/react-query'
import { useDeferredValue, useState } from 'react'
import { useNavigate, useSearchParams } from 'react-router'
import { get } from '../lib/api'
import { ago, day, dateTime, dec, num, percent, span } from '../lib/format'
import type { PlaySession, SessionStats } from '../lib/types'
import { bars, Figure, ranking, SERIES, timeLines } from '../ui/charts'
import { useDays } from '../ui/Days'
import { Load, Module, Page, Stat, Stats, Table, Tabs, Tag } from '../ui/kit'

type Kind = 'all' | 'live' | 'trouble' | 'long'
const KINDS: [Kind, string][] = [
  ['all', '모두'],
  ['live', '지금 플레이 중'],
  ['trouble', '문제가 있던 세션'],
  ['long', '30분 넘게'],
]
const minutes = (v: number) => dec(v) + '분'

export default function Sessions() {
  const [days, control] = useDays()
  const stats = useQuery({ queryKey: ['sessionStats', days], queryFn: () => get<SessionStats>('/ops/sessions/summary?days=' + days), staleTime: 60_000 })
  return (
    <Page title="세션" about="게임을 한 번 켜서 끌 때까지가 세션 하나입니다. 줄을 누르면 그 플레이를 처음부터 다시 봅니다." tools={control}>
      <Load query={stats}>{(s) => <Body s={s} />}</Load>
      <div className="grid">
        <List />
      </div>
    </Page>
  )
}

function Body({ s }: { s: SessionStats }) {
  const ended = s.endings.reduce((n, e) => n + e.count, 0)
  return (
    <>
      <Stats>
        <Stat label="세션" value={num(s.sessions)} unit="번" trend={s.days.map((d) => d.sessions)} />
        <Stat label="플레이한 유저" value={num(s.users)} unit="명" note={`한 사람이 ${dec(s.sessions / Math.max(1, s.users))}번`} trend={s.days.map((d) => d.users)} />
        <Stat label="보통 길이" value={minutes(s.median)} note="중앙값" trend={s.days.map((d) => d.median)} />
        <Stat label="긴 세션" value={minutes(s.p90)} note="열에 하나는 이보다 길었음" />
        <Stat label="세션마다 화면" value={dec(s.screensPerSession)} unit="개" />
      </Stats>
      <div className="grid">
        <Figure
          span="c4"
          title="하루 세션"
          height={257}
          option={bars(s.days.map((d) => day(d.date)), [{ name: '세션', color: SERIES[0]!, values: s.days.map((d) => d.sessions) }], { format: num })}
          table={() => ({ heads: ['날짜', '세션', '유저', '한 사람이'], rows: s.days.map((d) => [day(d.date), d.sessions, d.users, d.perUser]).reverse() })}
        />
        <Figure
          span="c4"
          title="세션 길이"
          about="중앙값과 긴 쪽 10%"
          height={230}
          legend={[{ name: '중앙값', color: SERIES[0]! }, { name: '상위 10%', color: SERIES[1]! }]}
          option={timeLines(s.days.map((d) => d.date), [
            { name: '중앙값', color: SERIES[0]!, values: s.days.map((d) => (d.sessions ? d.median : null)) },
            { name: '상위 10%', color: SERIES[1]!, values: s.days.map((d) => (d.sessions ? d.p90 : null)) },
          ], { stamp: 'day', format: (v) => num(v) + '분', exact: minutes })}
          table={() => ({ heads: ['날짜', '중앙값(분)', '상위 10%(분)'], rows: s.days.map((d) => [day(d.date), d.median, d.p90]).reverse() })}
        />
        <Figure
          span="c4"
          title="마지막으로 본 화면"
          about="끝난 세션이 어디서 끝났는지"
          height={257}
          empty={!ended && '끝난 세션이 없습니다.'}
          option={ranking(s.endings.slice(0, 9).map((e) => e.label), s.endings.slice(0, 9).map((e) => e.count), { exact: (v) => percent(v, ended) })}
          table={() => ({ heads: ['화면', '세션', '비율'], rows: s.endings.map((e) => [e.label, num(e.count), percent(e.count, ended)]) })}
        />
        <Figure
          span="c12"
          title="얼마나 오래 하나"
          about="길이별 세션 수"
          height={190}
          option={bars(s.lengths.map((l) => l.label), [{ name: '세션', color: SERIES[0]!, values: s.lengths.map((l) => l.count) }], { labels: true, format: num })}
          table={() => ({ heads: ['길이', '세션', '비율'], rows: s.lengths.map((l) => [l.label, num(l.count), percent(l.count, s.sessions)]) })}
        />
      </div>
    </>
  )
}

function List() {
  const [params, setParams] = useSearchParams()
  const kind = (params.get('kind') ?? 'all') as Kind
  const text = params.get('q') ?? ''
  const query = useDeferredValue(text)
  const [limit, setLimit] = useState(25)
  const set = (key: string, value: string) => {
    const next = new URLSearchParams(params)
    value && value !== 'all' ? next.set(key, value) : next.delete(key)
    setParams(next, { replace: true })
  }
  const list = useQuery({
    queryKey: ['sessions', kind, query, limit],
    queryFn: () => get<PlaySession[]>(`/ops/sessions?kind=${kind}&query=${encodeURIComponent(query)}&limit=${limit}`),
    refetchInterval: kind === 'live' ? 5_000 : 20_000,
  })
  return (
    <Module
      span="c12"
      title="세션 목록"
      about="새로 시작한 것부터"
      flush
      tools={<input type="search" placeholder="유저 번호, 기획사, 기기" aria-label="세션 찾기" value={text} style={{ width: 200, padding: '3px 10px' }} onChange={(e) => set('q', e.target.value)} />}
    >
      <div style={{ padding: '0 16px' }}>
        <Tabs<Kind> value={kind} options={KINDS} onChange={(k) => set('kind', k)} />
      </div>
      <Load query={list}>
        {(rows) => (
          <>
            <SessionTable rows={rows} empty={kind === 'live' ? '지금 게임을 켜 둔 유저가 없습니다.' : '조건에 맞는 세션이 없습니다.'} />
            {rows.length === limit && limit < 300 && (
              <div className="row" style={{ justifyContent: 'center', padding: 12 }}>
                <button className="btn" onClick={() => setLimit(Math.min(300, limit * 3))}>
                  더 보기
                </button>
              </div>
            )}
          </>
        )}
      </Load>
    </Module>
  )
}

export function SessionTable({ rows, empty, hideUser }: { rows: PlaySession[]; empty: string; hideUser?: boolean }) {
  const navigate = useNavigate()
  return (
    <Table
      rows={rows}
      rowKey={(s) => s.id}
      empty={empty}
      onPick={(s) => void navigate('/sessions/' + s.id)}
      columns={[
        { head: '시작', cell: (s) => <span className="nowrap" title={dateTime(s.startedAt)}>{ago(s.startedAt)}</span> },
        ...(hideUser ? [] : [{ head: '유저', cell: (s: PlaySession) => <>{s.agency ?? '기획사 없음'} <span className="small muted mono">{s.userId}</span></> }]),
        { head: '상태', cell: (s) => (s.live ? <Tag tone="lit">플레이 중</Tag> : s.crashed ? <Tag tone="crit">강제 종료</Tag> : s.exceptions ? <Tag tone="warn">예외 {num(s.exceptions)}</Tag> : <span className="muted">끝남</span>) },
        { head: '마지막 화면', cell: (s) => s.screen },
        { head: '길이', num: true, cell: (s) => span(s.playMs / 1000) },
        { head: '화면', num: true, cell: (s) => num(s.screens) },
        { head: '누름', num: true, cell: (s) => num(s.taps) },
        { head: '요청 실패', num: true, cell: (s) => <span className={s.apiErrors > 2 ? 'down' : undefined}>{num(s.apiErrors)}</span> },
        { head: '기기', cell: (s) => <span className="nowrap">{s.device} <span className="small muted">{s.platform} {s.version}</span></span> },
      ]}
    />
  )
}
