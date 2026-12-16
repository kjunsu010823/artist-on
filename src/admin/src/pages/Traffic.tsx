import { useQuery } from '@tanstack/react-query'
import { useMemo, useState } from 'react'
import { Link } from 'react-router'
import { get } from '../lib/api'
import { ago, bytes, change, day, dec, hhmm, ms, num, percent, short } from '../lib/format'
import { useLive } from '../lib/live'
import type { Incident, RouteStat, Traffic as Data, TrafficPart, TrafficWeek } from '../lib/types'
import { CRIT, Figure, heat, OTHER, scatter, SERIES, timeLines, WARN, zonesOf } from '../ui/charts'
import { Measure } from '../ui/gauges'
import { Load, Module, Page, Segmented, Stat, Stats, Table } from '../ui/kit'

const WEEK = ['월', '화', '수', '목', '금', '토', '일']
const RANGES: [number, string][] = [
  [1, '1시간'],
  [6, '6시간'],
  [24, '24시간'],
  [168, '7일'],
  [720, '30일'],
]
const MEANING: Record<string, string> = {
  200: '정상',
  201: '새로 만듦',
  204: '정상, 본문 없음',
  400: '잘못된 요청',
  401: '로그인 필요·만료',
  403: '권한 없음',
  404: '없는 대상',
  409: '규칙에 막힘',
  413: '너무 큰 요청',
  429: '너무 잦은 요청',
  500: '서버 오류',
  503: '점검·잠금',
}

export default function Traffic() {
  const [hours, setHours] = useState(24)
  const [back, setBack] = useState(24)
  const backHours = hours >= 720 ? 720 : hours >= 168 ? 168 : back
  const traffic = useQuery({
    queryKey: ['traffic', hours, backHours],
    queryFn: () => get<Data>(`/ops/traffic?hours=${hours}&backHours=${backHours}`),
    refetchInterval: hours <= 24 ? 30_000 : 120_000,
    placeholderData: (old) => old,
  })
  const before = backHours === 24 ? '어제 같은 시각' : backHours === 168 ? '지난주 같은 요일' : '지난 30일'
  return (
    <Page
      title="트래픽"
      about="게임이 서버에 보내는 요청의 양과 모양입니다. 앱이 스스로 보내는 사용 기록은 여기에 넣지 않습니다."
      tools={
        <>
          {hours <= 24 && (
            <Segmented
              label="비교 대상"
              value={back}
              options={[
                [24, '어제와'],
                [168, '지난주와'],
              ]}
              onChange={setBack}
            />
          )}
          <Segmented label="기간" value={hours} options={RANGES} onChange={setHours} />
        </>
      }
    >
      <Load query={traffic}>{(t) => <Body t={t} before={before} />}</Load>
    </Page>
  )
}

/** "12% more than yesterday". Colored only when more is clearly worse. */
function Delta({ now, before, worse }: { now: number; before: number; worse?: boolean }) {
  const d = change(now, before)
  if (d === null) return <>비교할 기록 없음</>
  const text = `${d > 0 ? '+' : ''}${num(d)}%`
  return <span className={'delta ' + (worse && d > 20 ? 'down' : '')}>{text}</span>
}

function Body({ t, before }: { t: Data; before: string }) {
  const snapshot = useLive().snapshot
  const incidents = useQuery({ queryKey: ['incidents'], queryFn: () => get<Incident[]>('/ops/incidents') })
  const zones = useMemo(() => zonesOf(t.at, incidents.data), [t, incidents.data])
  const when = (at?: string) => (at ? (t.hours > 24 ? day(at) + ' ' : '') + hhmm(at) : '')
  const compareLegend = (name: string) => [
    { name, color: SERIES[0]! },
    { name: before, color: OTHER },
  ]
  const lines = (now: (number | null)[], then: (number | null)[], name: string, format: (v: number) => string) =>
    timeLines(
      t.at,
      [
        { name: before, color: OTHER, values: then, dashed: true },
        { name, color: SERIES[0]!, values: now, area: true },
      ],
      { format, exact: format, zones },
    )
  const compareTable = (now: (number | null)[], then: (number | null)[], name: string) => () => ({
    heads: ['시각', name, before],
    rows: t.at.map((a, i) => [when(a), now[i] ?? '—', then[i] ?? '—']).reverse(),
  })
  return (
    <>
      <Stats>
        <Stat label="지금 초당 요청" value={dec(snapshot?.http.rps)} unit="/s" note={`접속 중 ${num(snapshot?.online5m)}명`} />
        <Stat label="요청" value={short(t.now.requests)} unit="건" note={<>{before}보다 <Delta now={t.now.requests} before={t.before.requests} /></>} />
        <Stat label="가장 바쁜 1분" value={dec(t.now.rps?.value)} unit="/s" note={when(t.now.rps?.at) || '기록 없음'} />
        <Stat label="최고 동시 접속" value={num(t.now.online?.value)} unit="명" note={<>{when(t.now.online?.at)} · <Delta now={t.now.online?.value ?? 0} before={t.before.online?.value ?? 0} /></>} />
        <Stat label="보낸 데이터" value={bytes(t.now.bytesOut)} note={`받은 데이터 ${bytes(t.now.bytesIn)} · 압축 전`} />
        <Stat label="응답 시간 p95" value={ms(t.now.p95)} note={<>{before}보다 <Delta now={t.now.p95} before={t.before.p95} worse /></>} />
        <Stat label="서버 오류율" value={dec(t.now.errorRate)} unit="%" note={t.before.requests ? `비교 기간 ${dec(t.before.errorRate)}%` : undefined} />
      </Stats>
      <div className="grid">
        <Figure
          span="c8"
          title="요청량"
          about={'초당 평균 · 점선은 ' + before + (zones.length ? ' · 붉은 구간은 인시던트' : '')}
          group="load"
          height={276}
          legend={compareLegend('요청/s')}
          option={useMemo(() => lines(t.line.rps, t.compared.rps, '요청/s', dec), [t, zones])}
          table={compareTable(t.line.rps, t.compared.rps, '요청/s')}
        />
        <Figure
          span="c4"
          title="동시 접속"
          about="그 구간에서 가장 많았던 순간"
          group="load"
          height={276}
          legend={compareLegend('접속')}
          option={useMemo(() => lines(t.line.online, t.compared.online, '접속', num), [t, zones])}
          table={compareTable(t.line.online, t.compared.online, '접속')}
        />
        <Split title="어떤 기능이 요청을 만드나" t={t} parts={t.channels} span="c8" keep={6} />
        <Answers parts={t.statuses} />
        <Week />
        <Capacity t={t} />
        <Split title="앱 버전" t={t} parts={t.clients} span="c6" keep={5} />
        <Weight />
        <Module span="c6" title="요청이 많은 유저" about="최근 5분 · 사람은 보통 분당 60번을 넘지 않습니다" flush>
          <Table
            rows={t.talkers}
            rowKey={(r) => r.userId}
            empty="최근 5분에 요청한 유저가 없습니다."
            columns={[
              { head: '유저', cell: (r) => <Link to={'/users/' + r.userId}>{r.userId}</Link> },
              { head: '5분 요청', num: true, cell: (r) => <Measure share={r.requests / Math.max(1, t.talkers[0]?.requests ?? 1)}>{num(r.requests)}</Measure> },
              { head: '가장 잦은 1분', num: true, cell: (r) => <span className={r.peakPerMinute > 120 ? 'down' : undefined}>{num(r.peakPerMinute)}</span> },
              { head: '거절', num: true, cell: (r) => num(r.refused) },
              { head: '마지막', num: true, cell: (r) => ago(r.lastSeenAt) },
            ]}
          />
        </Module>
      </div>
    </>
  )
}

/** The same requests split by something. The biggest parts keep a color, the rest is one gray part. */
function Split({ title, t, parts, span, keep }: { title: string; t: Data; parts: TrafficPart[]; span: string; keep: number }) {
  const [view, setView] = useState<'amount' | 'share'>('amount')
  const shown = parts.slice(0, keep)
  const rest = parts.slice(keep)
  const totals = t.at.map((_, i) => parts.reduce((s, p) => s + p.requests[i]!, 0))
  const value = (n: number, i: number) => (view === 'share' ? (totals[i] ? (100 * n) / totals[i]! : 0) : n / t.stepSeconds)
  const series = [
    ...shown.map((p, i) => ({ name: p.label, color: SERIES[i]!, values: p.requests.map(value) })),
    ...(rest.length ? [{ name: `나머지 ${rest.length}개`, color: OTHER, values: t.at.map((_, i) => value(rest.reduce((s, p) => s + p.requests[i]!, 0), i)) }] : []),
  ]
  const exact = (v: number) => (view === 'share' ? dec(v) + '%' : dec(v) + '/s')
  return (
    <Figure
      span={span}
      title={title}
      height={250}
      empty={!parts.length && '아직 나눠서 기록한 요청이 없습니다. 1분 뒤에 나타납니다.'}
      legend={series.map((s) => ({ name: s.name, color: s.color, box: true }))}
      tools={<Segmented label="보기" value={view} options={[['amount', '양'], ['share', '비율']]} onChange={setView} />}
      option={timeLines(t.at, series.map((s) => ({ ...s, area: true })), { stacked: true, format: view === 'share' ? (v) => v + '%' : dec, exact, max: view === 'share' ? 100 : undefined })}
      table={() => ({
        heads: ['이름', '요청', '비율', 'p95', '서버 오류'],
        rows: parts.map((p) => [p.label, num(p.total), percent(p.total, parts.reduce((s, x) => s + x.total, 0)), ms(p.p95), dec(p.errorRate) + '%']),
      })}
    />
  )
}

function Answers({ parts }: { parts: TrafficPart[] }) {
  const all = Math.max(1, parts.reduce((s, p) => s + p.total, 0))
  const good = parts.filter((p) => p.name < '400').reduce((s, p) => s + p.total, 0)
  const others = parts.filter((p) => p.name >= '400')
  const top = Math.max(1, ...others.map((p) => p.total))
  return (
    <Module span="c4" title="서버의 대답" about="응답 코드">
      <p style={{ font: '600 30px/1.2 var(--mono)', letterSpacing: '-0.03em' }}>{dec((100 * good) / all)}%</p>
      <p className="small muted" style={{ marginBottom: 14 }}>
        {num(good)}건에 정상으로 답했습니다
      </p>
      {others.length ? (
        <ul style={{ display: 'grid', gap: 10 }}>
          {others.slice(0, 7).map((p) => (
            <li key={p.name} style={{ display: 'grid', gridTemplateColumns: '34px 1fr 62px', gap: 10, alignItems: 'center' }}>
              <span className="mono">{p.name}</span>
              <div>
                <span className="small soft">{MEANING[p.name] ?? '그 밖의 응답'}</span>
                <div className="bar">
                  <i style={{ width: (100 * p.total) / top + '%', background: p.name >= '500' ? CRIT : OTHER }} />
                </div>
              </div>
              <span className="num">{num(p.total)}</span>
            </li>
          ))}
        </ul>
      ) : (
        <p className="soft">거절하거나 실패한 요청이 없습니다.</p>
      )}
    </Module>
  )
}

/** The rhythm of the week, and the calmest time to take the game down. */
function Week() {
  const week = useQuery({ queryKey: ['trafficWeek'], queryFn: () => get<TrafficWeek>('/ops/traffic/week'), staleTime: 600_000 })
  const [view, setView] = useState<'rps' | 'online'>('rps')
  const w = week.data
  const q = w?.quiet
  const exact = (v: number) => (view === 'rps' ? dec(v) + '/s' : dec(v) + '명')
  const end = q ? (q.hour + q.hours) % 24 : 0
  return (
    <>
      <Figure
        span="c8"
        title="요일과 시간대"
        about={w && w.weeks > 0 ? `최근 ${w.weeks}주 평균` : '쌓인 기록의 평균'}
        height={250}
        empty={week.isError ? '불러오지 못했습니다.' : w && !w.cells.length && '아직 쌓인 기록이 없습니다.'}
        tools={<Segmented label="지표" value={view} options={[['rps', '요청'], ['online', '접속']]} onChange={setView} />}
        option={useMemo(
          () => heat(Array.from({ length: 24 }, (_, i) => i + '시'), WEEK, w?.cells.map((c): [number, number, number] => [c.hour, c.weekday, c[view]]) ?? [], exact),
          [w, view],
        )}
        table={() => ({
          heads: ['요일', ...Array.from({ length: 24 }, (_, i) => i + '시')],
          rows: WEEK.map((name, y) => [name, ...Array.from({ length: 24 }, (_, x) => dec(w?.cells.find((c) => c.weekday === y && c.hour === x)?.[view]))]),
        })}
      />
      <Module span="c4" title="점검하기 좋은 때">
        {q ? (
          <>
            <p style={{ font: '600 30px/1.25 var(--sans)', letterSpacing: '-0.02em' }}>
              {WEEK[q.weekday]}요일 {q.hour}시
            </p>
            <p className="soft" style={{ marginBottom: 12 }}>
              {end}시까지 {q.hours}시간이 한 주에서 가장 조용합니다.
            </p>
            <dl className="defs" style={{ marginBottom: 16 }}>
              <dt>그때 접속</dt>
              <dd>평균 {dec(q.online)}명</dd>
              <dt>그때 요청</dt>
              <dd>
                {dec(q.rps)}/s, 가장 바쁜 시간의 {dec(q.shareOfPeak)}%
              </dd>
            </dl>
            <Link className="btn" to="/switches">
              점검 예약하기
            </Link>
          </>
        ) : (
          <p className="muted">이어진 두 시간의 기록이 쌓이면 알려 드립니다.</p>
        )}
      </Module>
    </>
  )
}

/** Does the server get slower when it gets busier? Each dot is a minute. */
function Capacity({ t }: { t: Data }) {
  const calm = t.load[0]
  const busy = t.load[t.load.length - 1]
  const verdict = calm && busy ? (busy.p95 > calm.p95 * 2 && busy.p95 > 50 ? `바쁠 때 ${dec(busy.p95 / Math.max(calm.p95, 0.1))}배 느려집니다` : '바쁠 때도 빠르기가 비슷합니다') : ''
  return (
    <Figure
      span="c6"
      title="바쁠 때 느려지나"
      about={verdict || '점 하나가 1분'}
      height={280}
      empty={!t.minutes.length && '이 기간에 요청이 없습니다.'}
      legend={[
        { name: '1분', color: OTHER },
        { name: '비슷하게 바쁜 때의 중앙값', color: SERIES[0]! },
      ]}
      option={useMemo(
        () =>
          scatter(
            [
              { name: '1분', color: OTHER, dots: t.minutes.map(([rps, p95]) => ({ name: '1분', x: Math.max(rps, 0.01), y: Math.max(p95, 0.5), size: 5, rows: [['요청', dec(rps) + '/s'], ['p95', ms(p95)]] })) },
              {
                name: '중앙값',
                color: SERIES[0]!,
                dots: t.load.map((l) => ({ name: `${dec(l.rpsFrom)}~${dec(l.rpsTo)}/s일 때`, x: Math.max(0.01, (l.rpsFrom + l.rpsTo) / 2), y: Math.max(l.p95, 0.5), size: 13, rows: [['p95 중앙값', ms(l.p95)], ['느린 쪽 5%', ms(l.worst)]] })),
              },
            ],
            { name: '초당 요청', format: dec },
            { name: 'p95', format: ms },
            { limit: { y: 800, text: '경보 기준 800ms' } },
          ),
        [t],
      )}
      table={() => ({ heads: ['초당 요청', 'p95 중앙값', '느린 쪽 5%'], rows: t.load.map((l) => [`${dec(l.rpsFrom)} ~ ${dec(l.rpsTo)}`, ms(l.p95), ms(l.worst)]) })}
    />
  )
}

/** Which answers weigh the most: many small ones and a few big ones cost the same. */
function Weight() {
  const apm = useQuery({ queryKey: ['apm', 60], queryFn: () => get<{ routes: RouteStat[] }>('/ops/apm?minutes=60'), refetchInterval: 30_000 })
  const rows = [...(apm.data?.routes ?? [])].sort((a, b) => b.bytesOut - a.bytesOut).slice(0, 12)
  const all = Math.max(1, (apm.data?.routes ?? []).reduce((s, r) => s + r.bytesOut, 0))
  return (
    <Module span="c6" title="데이터를 많이 쓰는 주소" about="최근 1시간" flush>
      <Table
        rows={rows}
        rowKey={(r) => r.method + r.route}
        empty="최근 1시간에 요청이 없습니다."
        columns={[
          { head: '주소', cell: (r) => <span className="mono">{r.method} {r.route.replace('/api/v1', '')}</span> },
          { head: '보낸 양', num: true, cell: (r) => <Measure share={r.bytesOut / all}>{bytes(r.bytesOut)}</Measure> },
          { head: '한 번에', num: true, cell: (r) => <span style={{ color: r.bytesOut / r.count > 30_000 ? WARN : undefined }}>{bytes(r.bytesOut / r.count)}</span> },
          { head: '요청', num: true, cell: (r) => num(r.count) },
        ]}
      />
    </Module>
  )
}
