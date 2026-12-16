import { useQuery } from '@tanstack/react-query'
import { useMemo, useState } from 'react'
import { useSearchParams } from 'react-router'
import { get } from '../lib/api'
import { ago, clock, dateTime, dec, hhmm, ms, num, percent, span } from '../lib/format'
import { useLive } from '../lib/live'
import type { Apm, Database, HistoryPoint, Incident, Jobs, RouteStat, SqlStat, Timeline, Trace } from '../lib/types'
import { areas, bars, Figure, heat, scatter, SERIES, timeLines, zonesOf, type Dot } from '../ui/charts'
import { Dial, Measure } from '../ui/gauges'
import { Load, Module, Page, Segmented, Stat, Stats, Table, Tabs, Tag } from '../ui/kit'

type Tab = 'routes' | 'traces' | 'sql' | 'jobs' | 'history'

export default function Server() {
  const [params, setParams] = useSearchParams()
  const tab = (params.get('tab') as Tab) ?? 'routes'
  return (
    <Page title="서버 성능" about="이 서버가 켜진 뒤의 기록입니다. 요청마다 걸린 시간과 실행한 SQL을 따라갈 수 있습니다.">
      <Tabs<Tab>
        value={tab}
        options={[
          ['routes', '경로'],
          ['traces', '요청 추적'],
          ['sql', 'SQL'],
          ['jobs', '작업·DB'],
          ['history', '기간별 기록'],
        ]}
        onChange={(t) => setParams({ tab: t })}
      />
      {tab === 'routes' && <Routes domain={params.get('domain') ?? ''} onDomain={(d) => setParams(d ? { tab, domain: d } : { tab })} />}
      {tab === 'traces' && <Traces route={params.get('route') ?? ''} onRoute={(r) => setParams(r ? { tab, route: r } : { tab })} />}
      {tab === 'sql' && <Sql />}
      {tab === 'jobs' && <JobsAndDatabase />}
      {tab === 'history' && <History />}
    </Page>
  )
}

function Routes({ domain, onDomain }: { domain: string; onDomain: (d: string) => void }) {
  const [minutes, setMinutes] = useState(15)
  const [order, setOrder] = useState<'perMinute' | 'p95' | 'sqlPerRequest' | 'serverErrorRate'>('p95')
  const [, setParams] = useSearchParams()
  const channels = useLive().snapshot?.channels ?? []
  const apm = useQuery({ queryKey: ['apm', minutes], queryFn: () => get<Apm>('/ops/apm?minutes=' + minutes), refetchInterval: 5_000 })
  return (
    <>
      <div className="row" style={{ marginBottom: 14 }}>
        <Segmented label="기간" value={minutes} options={[[5, '5분'], [15, '15분'], [60, '1시간']]} onChange={setMinutes} />
        <select value={domain} onChange={(e) => onDomain(e.target.value)} aria-label="채널" style={{ width: 'auto' }}>
          <option value="">모든 채널</option>
          {channels.map((c) => (
            <option key={c.id} value={c.id}>
              {c.label}
            </option>
          ))}
        </select>
        <Segmented
          label="정렬"
          value={order}
          options={[['p95', '느린 순'], ['perMinute', '요청 많은 순'], ['sqlPerRequest', 'SQL 많은 순'], ['serverErrorRate', '오류 순']]}
          onChange={setOrder}
        />
      </div>
      <Load query={apm}>
        {(a) => {
          const rows = a.routes.filter((r) => !domain || r.domain === domain).sort((x, y) => y[order] - x[order])
          const most = (pick: (r: RouteStat) => number) => Math.max(...rows.map(pick), 0.001)
          const slowest = most((r) => r.p95)
          const busiest = most((r) => r.perMinute)
          const chattiest = most((r) => r.sqlPerRequest)
          const open = (r?: RouteStat) => r && setParams({ tab: 'traces', route: r.route })
          const sv = a.server
          return (
            <div className="grid">
              <Module span="c5" title="서버 자원" about={`${sv.instance} · ${span(sv.uptimeSeconds)}째 가동`}>
                <div className="dials">
                  <Dial label="CPU" share={sv.cpu} text={dec(sv.cpu * 100) + '%'} />
                  <Dial label="힙 메모리" share={sv.heapUsedMb / sv.heapMaxMb} text={dec((100 * sv.heapUsedMb) / sv.heapMaxMb) + '%'} note={`${num(sv.heapUsedMb)} / ${num(sv.heapMaxMb)}MB`} />
                  <Dial label="DB 연결" share={sv.dbActive / sv.dbMax} text={`${sv.dbActive}/${sv.dbMax}`} note={sv.dbWaiting ? `${sv.dbWaiting}개가 기다림` : '기다리는 요청 없음'} />
                </div>
                <dl className="defs" style={{ marginTop: 16 }}>
                  <dt>스레드</dt>
                  <dd className="mono">{num(sv.threads)}개</dd>
                  <dt>메모리 정리(GC) 누적</dt>
                  <dd className="mono">{ms(sv.gcMs)}</dd>
                </dl>
              </Module>
              <RouteMap rows={rows} onPick={open} />
              <LatencyOverTime />
              <Latency apm={a} />
              <Module span="c12" title="경로별 응답" about="줄을 누르면 그 경로의 요청 추적으로 갑니다" flush>
                <Table<RouteStat>
                  rows={rows}
                  rowKey={(r) => r.method + r.route}
                  empty="이 기간에 들어온 요청이 없습니다."
                  onPick={open}
                  columns={[
                    { head: '경로', cell: (r) => <><span className="muted mono">{r.method}</span> <span className="mono">{r.route}</span></> },
                    { head: '채널', cell: (r) => channels.find((c) => c.id === r.domain)?.label ?? '기타' },
                    { head: '분당', num: true, width: 92, cell: (r) => <Measure share={r.perMinute / busiest}>{dec(r.perMinute)}</Measure> },
                    { head: 'p50', num: true, cell: (r) => ms(r.p50) },
                    { head: 'p95', num: true, width: 100, cell: (r) => <Measure share={r.p95 / slowest} tone={r.p95 >= 1000 ? 'crit' : r.p95 >= SLOW ? 'warn' : undefined}>{ms(r.p95)}</Measure> },
                    { head: 'p99', num: true, cell: (r) => ms(r.p99) },
                    { head: '요청당 SQL', num: true, width: 104, cell: (r) => <Measure share={r.sqlPerRequest / chattiest} tone={r.sqlPerRequest >= 20 ? 'warn' : undefined}>{dec(r.sqlPerRequest)}번</Measure> },
                    { head: 'SQL 시간', num: true, cell: (r) => ms(r.sqlMs) },
                    { head: '거절', num: true, cell: (r) => dec(r.clientErrorRate) + '%' },
                    { head: '오류', num: true, cell: (r) => (r.serverErrorRate ? <Tag tone="crit">{dec(r.serverErrorRate)}%</Tag> : '0%') },
                  ]}
                />
              </Module>
            </div>
          )
        }}
      </Load>
    </>
  )
}

/** The same line the server uses to keep a trace. */
const SLOW = 300

function RouteMap({ rows, onPick }: { rows: RouteStat[]; onPick: (r?: RouteStat) => void }) {
  const seen = rows.filter((r) => r.p95 > 0)
  const most = Math.max(...seen.map((r) => r.sqlPerRequest), 1)
  const dots: Dot[] = seen.map((r) => ({
    name: `${r.method} ${r.route.replace('/api/v1', '')}`,
    x: Math.max(r.perMinute, 0.01),
    y: Math.max(r.p95, 0.1),
    size: 8 + 26 * Math.sqrt(r.sqlPerRequest / most),
    rows: [['분당 요청', dec(r.perMinute)], ['p95', ms(r.p95)], ['요청당 SQL', dec(r.sqlPerRequest) + '번'], ['서버 오류', dec(r.serverErrorRate) + '%']],
  }))
  return (
    <Figure
      span="c7"
      title="경로 지도"
      about="오른쪽 위일수록 자주 오고 느린 경로 · 원이 클수록 SQL이 많음"
      height={270}
      empty={!dots.length && '이 기간에 들어온 요청이 없습니다.'}
      option={useMemo(() => scatter([{ name: '경로', color: SERIES[0]!, dots }], { name: '분당 요청', format: (v) => (v < 0.1 ? String(v) : dec(v)) }, { name: 'p95', format: ms }, { labels: 5, limit: { y: SLOW, text: '느린 요청 300ms' } }), [rows])}
      onPick={(p) => onPick(seen[p.dataIndex])}
      table={() => ({ heads: ['경로', '분당', 'p95 ms', '요청당 SQL'], rows: seen.map((r) => [`${r.method} ${r.route}`, r.perMinute, r.p95, r.sqlPerRequest]) })}
    />
  )
}

const STEPS = [5, 10, 20, 50, 100, 200, 500, 1000, 2000, 5000]
const STEP_NAMES = [...STEPS.map((c) => '~' + ms(c)), '5초~']
/** The server counts in fine bins; a reader wants about ten. */
const coarse = (bins: number[], edges: number[]) => {
  const counts = Array<number>(STEPS.length + 1).fill(0)
  bins.forEach((n, i) => {
    const edge = edges[i] ?? Infinity
    const at = STEPS.findIndex((c) => edge <= c * 1.001)
    counts[at < 0 ? STEPS.length : at]! += n
  })
  return counts
}

/** A slow minute is a column whose light cells sit high. Averages hide the two groups that this shows. */
function LatencyOverTime() {
  const line = useQuery({ queryKey: ['timeline'], queryFn: () => get<Timeline>('/ops/apm/timeline'), refetchInterval: 20_000 })
  const t = line.data
  const minutes = useMemo(() => t?.latency.map((bins) => coarse(bins, t.latencyEdges)) ?? [], [t])
  const names = [...STEP_NAMES].reverse()
  const option = useMemo(
    () =>
      heat(
        t?.at.map(hhmm) ?? [],
        names,
        minutes.flatMap((counts, x) => {
          const all = counts.reduce((s, n) => s + n, 0)
          return [...counts].reverse().map((n, y): [number, number, number] => [x, y, all ? (100 * n) / all : 0])
        }),
        (v) => dec(v) + '%',
        { curve: true },
      ),
    [t, minutes],
  )
  return (
    <Figure
      span="c7"
      title="응답 시간의 흐름"
      about="최근 1시간 · 1분 안에 그 시간이 걸린 요청의 비율"
      height={250}
      option={option}
      table={() => ({ heads: ['시각', ...STEP_NAMES], rows: t!.at.map((a, i) => [hhmm(a), ...minutes[i]!]).reverse() })}
    />
  )
}

function Latency({ apm }: { apm: Apm }) {
  const counts = useMemo(() => coarse(apm.latency, apm.latencyEdges), [apm])
  return (
    <Figure
      span="c5"
      title="응답 시간 분포"
      about="고른 기간의 모든 요청"
      height={250}
      option={useMemo(() => bars(STEP_NAMES, [{ name: '요청', color: SERIES[0]!, values: counts }], { labels: true }), [counts])}
      table={() => ({ heads: ['구간', '요청'], rows: STEP_NAMES.map((n, i) => [n, counts[i]!]) })}
    />
  )
}

function Traces({ route, onRoute }: { route: string; onRoute: (r: string) => void }) {
  const [kind, setKind] = useState('latest')
  const [picked, setPicked] = useState<string | null>(null)
  const traces = useQuery({ queryKey: ['traces', kind], queryFn: () => get<Trace[]>(`/ops/traces?kind=${kind}&limit=400`), refetchInterval: 10_000 })
  return (
    <>
      <div className="row" style={{ marginBottom: 14 }}>
        <Segmented label="종류" value={kind} options={[['latest', '최근 요청'], ['slow', '느린 요청'], ['errors', '거절·오류']]} onChange={setKind} />
        {route && (
          <button className="btn" onClick={() => onRoute('')}>
            <span className="mono">{route}</span> 조건 지우기
          </button>
        )}
      </div>
      <Load query={traces}>
        {(all) => {
          const rows = all.filter((t) => !route || t.route === route)
          const trace = rows.find((t) => t.id === picked) ?? rows[0]
          return (
            <div className="grid">
              {rows.length > 0 && <TraceMap rows={rows} onPick={(t) => setPicked(t.id)} />}
              <Module span={trace ? 'c5' : 'c12'} title="요청" flush>
                <Table<Trace>
                  tall
                  rows={rows}
                  rowKey={(t) => t.id}
                  empty={kind === 'errors' ? '거절되거나 오류로 끝난 요청이 없습니다.' : '300ms를 넘거나 SQL을 40번 넘게 실행한 요청이 없습니다.'}
                  onPick={(t) => setPicked(t.id)}
                  picked={(t) => t.id === trace?.id}
                  columns={[
                    { head: '시각', cell: (t) => <span className="mono" style={{ whiteSpace: 'nowrap' }}>{clock(t.at)}</span> },
                    { head: '경로', cell: (t) => <span className="mono">{t.method} {t.route}</span> },
                    { head: '상태', num: true, cell: (t) => <span className={t.status >= 500 ? 'down' : undefined}>{t.status}</span> },
                    { head: '시간', num: true, cell: (t) => ms(t.ms) },
                  ]}
                />
              </Module>
              {trace && <TraceDetail trace={trace} />}
            </div>
          )
        }}
      </Load>
    </>
  )
}

const OUTCOMES: [string, string, (t: Trace) => boolean][] = [
  ['정상', SERIES[0]!, (t) => t.status < 400],
  ['거절 (4xx)', SERIES[3]!, (t) => t.status >= 400 && t.status < 500],
  ['서버 오류 (5xx)', SERIES[4]!, (t) => t.status >= 500],
]

function TraceMap({ rows, onPick }: { rows: Trace[]; onPick: (t: Trace) => void }) {
  const groups = useMemo(() => OUTCOMES.map(([name, color, is]) => ({ name, color, traces: rows.filter(is) })), [rows])
  const option = useMemo(
    () =>
      scatter(
        groups.map((g) => ({
          ...g,
          dots: g.traces.map((t) => ({
            name: `${t.method} ${t.route}`,
            x: new Date(t.at).getTime(),
            y: Math.max(t.ms, 0.1),
            rows: [['시각', clock(t.at)], ['시간', ms(t.ms)], ['SQL', `${t.sqlCount}번 · ${ms(t.sqlMs)}`], ['상태', String(t.status)]],
          })),
        })),
        { name: '들어온 시각', format: String, time: true },
        { name: '걸린 시간', format: ms },
      ),
    [groups],
  )
  return (
    <Figure
      span="c12"
      title="요청 지도"
      about="점 하나가 요청 한 건 · 누르면 아래에 SQL까지 펼쳐집니다"
      height={210}
      legend={groups}
      option={option}
      onPick={(p) => {
        const t = groups.find((g) => g.name === p.seriesName)?.traces[p.dataIndex]
        if (t) onPick(t)
      }}
      table={() => ({ heads: ['시각', '경로', '상태', 'ms', 'SQL'], rows: rows.map((t) => [clock(t.at), `${t.method} ${t.route}`, t.status, t.ms, t.sqlCount]) })}
    />
  )
}

function TraceDetail({ trace: t }: { trace: Trace }) {
  const total = Math.max(t.ms, 0.1)
  const repeated = useMemo(() => {
    const seen = new Map<string, number>()
    t.spans.forEach((s) => seen.set(s.sql, (seen.get(s.sql) ?? 0) + 1))
    return [...seen].filter(([, n]) => n >= 5).sort((a, b) => b[1] - a[1])[0]
  }, [t])
  return (
    <Module span="c7" title={<span className="mono">{t.method} {t.route}</span>}>
      <dl className="defs" style={{ marginBottom: 14 }}>
        <dt>요청 번호</dt>
        <dd className="mono">{t.id}</dd>
        <dt>시각</dt>
        <dd>{dateTime(t.at)}</dd>
        <dt>결과</dt>
        <dd>
          {t.status} {t.errorCode && <span className="mono">{t.errorCode}</span>} {t.userId && `· 유저 ${t.userId}`}
        </dd>
        <dt>시간</dt>
        <dd>
          {ms(t.ms)} 중 SQL {ms(t.sqlMs)} ({t.sqlCount}번)
        </dd>
      </dl>
      {repeated && (
        <p style={{ marginBottom: 12 }}>
          <Tag tone="warn">같은 SQL {repeated[1]}번 반복</Tag>{' '}
          <span className="small muted">목록을 한 번에 읽도록 바꿀 수 있는지 확인하세요.</span>
        </p>
      )}
      <div className="spans">
        <div className="span">
          <code>요청 전체</code>
          <div className="lane">
            <i className="all" style={{ left: 0, width: '100%' }} />
          </div>
          <span className="num">{ms(t.ms)}</span>
        </div>
        {t.spans.map((s, i) => {
          const left = Math.min(99, (s.atMs / total) * 100)
          return (
            <details key={i}>
              <summary className="span" style={{ cursor: 'pointer' }}>
                <code>{s.sql}</code>
                <div className="lane">
                  <i className={s.failed ? 'bad' : undefined} style={{ left: left + '%', width: Math.min(100 - left, (s.ms / total) * 100) + '%' }} />
                </div>
                <span className="num">{ms(s.ms)}</span>
              </summary>
              <pre style={{ margin: '4px 0 8px' }}>{s.sql}</pre>
            </details>
          )
        })}
        {t.sqlCount > t.spans.length && <p className="small muted">나머지 SQL {t.sqlCount - t.spans.length}번은 기록하지 않았습니다.</p>}
      </div>
    </Module>
  )
}

function Sql() {
  const [order, setOrder] = useState('total')
  const sql = useQuery({ queryKey: ['sql', order], queryFn: () => get<SqlStat[]>('/ops/sql?order=' + order), refetchInterval: 15_000 })
  return (
    <>
      <div className="row" style={{ marginBottom: 14 }}>
        <Segmented label="정렬" value={order} options={[['total', '합계 시간'], ['count', '횟수'], ['avg', '평균 시간'], ['max', '최대 시간']]} onChange={setOrder} />
      </div>
      <Load query={sql}>
        {(rows) => {
          const all = Math.max(rows.reduce((t, r) => t + r.totalMs, 0), 0.001)
          const top = Math.max(...rows.map((r) => r.totalMs), 0.001)
          return (
            <div className="grid">
              <SqlMap rows={rows} />
              <Module title="SQL 문장별 시간" about="값은 ?로 바꿔 같은 문장끼리 묶었습니다" flush>
                <Table<SqlStat>
                  rows={rows}
                  rowKey={(r) => r.sql}
                  columns={[
                    {
                      head: 'SQL',
                      cell: (r) => (
                        <details>
                          <summary style={{ cursor: 'pointer' }}>
                            <code>{r.sql.length > 110 ? r.sql.slice(0, 110) + '…' : r.sql}</code>
                          </summary>
                          <pre style={{ marginTop: 6 }}>{r.sql}</pre>
                        </details>
                      ),
                    },
                    { head: '마지막 경로', cell: (r) => <span className="mono small soft">{r.lastRoute ?? '백그라운드'}</span> },
                    { head: '비중', num: true, width: 110, cell: (r) => <Measure share={r.totalMs / top}>{percent(r.totalMs, all)}</Measure> },
                    { head: '횟수', num: true, cell: (r) => num(r.count) },
                    { head: '합계', num: true, cell: (r) => ms(r.totalMs) },
                    { head: '평균', num: true, cell: (r) => ms(r.averageMs) },
                    { head: '최대', num: true, cell: (r) => ms(r.maxMs) },
                    { head: '실패', num: true, cell: (r) => (r.failures ? <span className="down">{num(r.failures)}</span> : 0) },
                  ]}
                />
              </Module>
            </div>
          )
        }}
      </Load>
    </>
  )
}

/** "SELECT currency_ledger" says enough to recognize a statement in a chart. */
const brief = (sql: string) => {
  const verb = sql.trim().split(/\s/)[0]!.toUpperCase()
  const table = /(?:from|into|update)\s+`?(\w+)/i.exec(sql)?.[1]
  return table ? `${verb} ${table}` : sql.slice(0, 30)
}

function SqlMap({ rows }: { rows: SqlStat[] }) {
  const seen = rows.filter((r) => r.count > 0 && r.averageMs > 0)
  const top = Math.max(...seen.map((r) => r.totalMs), 1)
  const dots: Dot[] = seen.map((r) => ({
    name: brief(r.sql),
    x: r.count,
    y: r.averageMs,
    size: 8 + 32 * Math.sqrt(r.totalMs / top),
    rows: [['횟수', num(r.count)], ['평균', ms(r.averageMs)], ['최대', ms(r.maxMs)], ['합계', ms(r.totalMs)], ['경로', r.lastRoute ?? '백그라운드']],
  }))
  return (
    <Figure
      span="c12"
      title="SQL 지도"
      about="오른쪽은 자주, 위는 느리게 실행한 문장 · 원의 크기는 합계 시간"
      height={280}
      empty={!dots.length && '아직 실행한 SQL이 없습니다.'}
      option={useMemo(() => scatter([{ name: 'SQL', color: SERIES[0]!, dots }], { name: '실행 횟수', format: num }, { name: '평균 시간', format: ms }, { labels: 8 }), [rows])}
      table={() => ({ heads: ['SQL', '횟수', '평균 ms', '합계 ms'], rows: seen.map((r) => [brief(r.sql), r.count, r.averageMs, r.totalMs]) })}
    />
  )
}

function JobsAndDatabase() {
  const jobs = useQuery({ queryKey: ['jobs'], queryFn: () => get<Jobs>('/ops/jobs'), refetchInterval: 5_000 })
  const db = useQuery({ queryKey: ['database'], queryFn: () => get<Database>('/ops/database'), refetchInterval: 30_000 })
  return (
    <div className="grid">
      <div className="c6 stack">
        <Module title="게임 작업" about="끝난 제작·훈련·일감·경매를 처리합니다" flush>
          <Load query={jobs}>
            {(j) => (
              <Table
                rows={[...j.game].sort((a, b) => b.averageMs * b.runs - a.averageMs * a.runs)}
                rowKey={(r) => r.name}
                columns={[
                  { head: '작업', cell: (r) => r.name },
                  { head: '실행', num: true, cell: (r) => num(r.runs) },
                  { head: '평균', num: true, cell: (r) => ms(r.averageMs) },
                  { head: '최근 최대', num: true, width: 110, cell: (r) => <Measure share={r.maxMs / Math.max(...j.game.map((g) => g.maxMs), 0.001)}>{ms(r.maxMs)}</Measure> },
                  { head: '실패', num: true, cell: (r) => (r.failures ? <Tag tone="crit">{num(r.failures)}</Tag> : 0) },
                ]}
              />
            )}
          </Load>
        </Module>
        <Load query={db}>{(d) => <DatabaseState d={d} />}</Load>
      </div>
      <Module span="c6" title="콘솔 작업" about="집계·경보·예약을 처리합니다" flush>
        <Load query={jobs}>
          {(j) => (
            <Table
              rows={j.console}
              rowKey={(r) => r.name}
              columns={[
                { head: '작업', cell: (r) => <>{r.name}{r.lastError && <p className="small down">{r.lastError}</p>}</> },
                { head: '주기', num: true, cell: (r) => span(r.everySeconds) },
                { head: '마지막', num: true, cell: (r) => ago(r.lastRunAt) },
                { head: '걸린 시간', num: true, cell: (r) => ms(r.lastMs) },
                { head: '실패', num: true, cell: (r) => (r.failures ? <Tag tone="warn">{num(r.failures)}</Tag> : 0) },
              ]}
            />
          )}
        </Load>
      </Module>
      <Load query={db}>{(d) => <Storage d={d} />}</Load>
    </div>
  )
}

function DatabaseState({ d }: { d: Database }) {
  const s = d.status
  const reads = s.Innodb_buffer_pool_read_requests ?? 0
  const hit = reads ? 1 - (s.Innodb_buffer_pool_reads ?? 0) / reads : 1
  return (
    <Module title="데이터베이스 상태" about={`MySQL ${d.version}`}>
      <div className="dials">
        <Dial label="연결" share={(s.Threads_connected ?? 0) / Math.max(1, s.Max_connections ?? 1)} text={num(s.Threads_connected)} note={`허용 ${num(s.Max_connections)} · 최대로 쓴 수 ${num(s.Max_used_connections)}`} />
        <Dial label="일하는 연결" share={(s.Threads_running ?? 0) / Math.max(1, s.Threads_connected ?? 1)} text={num(s.Threads_running)} note="지금 SQL을 실행 중" />
      </div>
      <dl className="defs" style={{ marginTop: 16 }}>
        <dt>메모리에서 읽은 비율</dt>
        <dd className="mono">{dec(hit * 100)}%</dd>
        <dt>마지막 마이그레이션</dt>
        <dd>{d.lastMigration ? `${d.lastMigration.version} ${d.lastMigration.description}` : '없음'}</dd>
      </dl>
    </Module>
  )
}

function Storage({ d }: { d: Database }) {
  const size = (t: Database['tables'][number]) => t.dataMb + t.indexMb
  const all = d.tables.reduce((sum, t) => sum + size(t), 0)
  const most = Math.max(...d.tables.map(size), 0.001)
  return (
    <>
      <Figure
        span="c12"
        title="테이블 크기"
        about={`모두 ${dec(all)}MB · 데이터와 인덱스`}
        height={240}
        option={useMemo(() => areas(d.tables.map((t) => ({ name: t.name, value: size(t), rows: [['행 (추정)', num(t.rows)], ['데이터', dec(t.dataMb) + 'MB'], ['인덱스', dec(t.indexMb) + 'MB']] }))), [d])}
        table={() => ({ heads: ['테이블', '행', '데이터 MB', '인덱스 MB'], rows: d.tables.map((t) => [t.name, t.rows, t.dataMb, t.indexMb]) })}
      />
      <Module span="c12" title="데이터베이스 수치" about="켜진 뒤 누적" flush>
            <>
              <div style={{ padding: '0 16px' }}>
                <Stats>
                  {Object.entries(d.status).map(([k, v]) => (
                    <Stat key={k} label={DB_STATUS[k] ?? k} value={k === 'Uptime' ? span(v) : num(v)} />
                  ))}
                </Stats>
              </div>
              <Table
                tall
                rows={d.tables}
                rowKey={(t) => t.name}
                columns={[
                  { head: '테이블', cell: (t) => <span className="mono">{t.name}</span> },
                  { head: '행 (추정)', num: true, cell: (t) => num(t.rows) },
                  { head: '데이터', num: true, cell: (t) => dec(t.dataMb) + ' MB' },
                  { head: '인덱스', num: true, cell: (t) => dec(t.indexMb) + ' MB' },
                  { head: '합계', num: true, width: 120, cell: (t) => <Measure share={size(t) / most}>{dec(size(t))} MB</Measure> },
                ]}
              />
            </>
      </Module>
    </>
  )
}

const DB_STATUS: Record<string, string> = {
  Threads_connected: '연결된 커넥션',
  Threads_running: '실행 중인 커넥션',
  Max_used_connections: '최대로 쓴 커넥션',
  Max_connections: '허용한 커넥션',
  Questions: '받은 SQL',
  Slow_queries: '느린 SQL',
  Innodb_row_lock_waits: '행 잠금 대기',
  Innodb_row_lock_time_avg: '잠금 대기 평균 (ms)',
  Innodb_deadlocks: '교착',
  Innodb_buffer_pool_reads: '디스크에서 읽음',
  Innodb_buffer_pool_read_requests: '메모리에서 읽음',
  Created_tmp_disk_tables: '디스크 임시 테이블',
  Uptime: '켜진 시간',
}

function History() {
  const [hours, setHours] = useState(24)
  const history = useQuery({ queryKey: ['history', hours], queryFn: () => get<HistoryPoint[]>('/ops/history?hours=' + hours), refetchInterval: 60_000 })
  const incidents = useQuery({ queryKey: ['incidents'], queryFn: () => get<Incident[]>('/ops/incidents') })
  const p = history.data ?? []
  const times = p.map((x) => x.at)
  const zones = zonesOf(times, incidents.data)
  const empty = !p.length && '아직 저장된 기록이 없습니다. 1분마다 하나씩 쌓입니다.'
  const chart = (title: string, name: string, pick: (x: HistoryPoint) => number, format: (v: number) => string) => (
    <Figure
      title={title}
      empty={empty}
      group="history"
      option={timeLines(times, [{ name, color: SERIES[0]!, values: p.map(pick), area: true }], { format, exact: format, zones })}
      table={() => ({ heads: ['시각', name], rows: p.map((x) => [dateTime(x.at), pick(x)]).reverse() })}
    />
  )
  return (
    <>
      <div className="row" style={{ marginBottom: 14 }}>
        <Segmented label="기간" value={hours} options={[[6, '6시간'], [24, '하루'], [168, '일주일'], [720, '30일']]} onChange={setHours} />
        <span className="small muted">여섯 차트의 눈금이 함께 움직입니다.{zones.length > 0 && ' 붉은 구간은 인시던트가 열려 있던 때입니다.'}</span>
      </div>
      <Load query={history}>
        {() => (
          <div className="grid">
            {chart('접속 중인 유저', '명', (x) => x.online, num)}
            {chart('초당 요청', '/s', (x) => x.rps, dec)}
            <Figure
              title="응답 시간"
              about="눈금 한 칸이 10배"
              empty={empty}
              group="history"
              legend={[{ name: 'p50', color: SERIES[0]! }, { name: 'p95', color: SERIES[1]! }, { name: 'p99', color: SERIES[2]! }]}
              option={timeLines(times, (['p50', 'p95', 'p99'] as const).map((k, i) => ({ name: k, color: SERIES[i]!, values: p.map((x) => x[k]) })), { format: ms, exact: ms, zones, log: true })}
              table={() => ({ heads: ['시각', 'p50', 'p95', 'p99'], rows: p.map((x) => [dateTime(x.at), x.p50, x.p95, x.p99]).reverse() })}
            />
            <Figure
              title="실패한 요청"
              empty={empty}
              group="history"
              legend={[{ name: '거절 (4xx)', color: SERIES[3]! }, { name: '서버 오류 (5xx)', color: SERIES[4]! }]}
              option={timeLines(times, [{ name: '거절 (4xx)', color: SERIES[3]!, values: p.map((x) => x.clientErrors) }, { name: '서버 오류 (5xx)', color: SERIES[4]!, values: p.map((x) => x.serverErrors) }], { zones })}
              table={() => ({ heads: ['시각', '거절', '서버 오류'], rows: p.map((x) => [dateTime(x.at), x.clientErrors, x.serverErrors]).reverse() })}
            />
            {chart('힙 메모리 (MB)', 'MB', (x) => x.heapMb, num)}
            {chart('CPU (%)', '%', (x) => x.cpu * 100, dec)}
          </div>
        )}
      </Load>
    </>
  )
}
