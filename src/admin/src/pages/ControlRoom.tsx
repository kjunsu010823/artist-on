import { useQuery } from '@tanstack/react-query'
import { BadgeCheck, Ban, Building2, Coins, Disc3, Gavel, Maximize, Pause, Play, UserPlus, type LucideIcon } from 'lucide-react'
import { useMemo, useRef, useState } from 'react'
import { Link, useNavigate } from 'react-router'
import LockDialog from './LockDialog'
import { get } from '../lib/api'
import { ago, clock, countdown, dec, describe, hhmm, ms, num, severity, short, signed, span } from '../lib/format'
import { useLive } from '../lib/live'
import type { Channel, GameEvent, GameMinute, HistoryPoint, Incident, Snapshot, Timeline } from '../lib/types'
import { bars, Figure, heat, OTHER, SERIES, timeLines, zonesOf } from '../ui/charts'
import Building from '../ui/Building'
import { Dial } from '../ui/gauges'
import { Load, Module, Note, Page, Segmented, Stat, Stats, Tag, useCan, useNow } from '../ui/kit'

export default function ControlRoom({ wall }: { wall?: boolean }) {
  const live = useLive()
  const navigate = useNavigate()
  const s = live.snapshot
  return (
    <Page
      title="컨트롤 룸"
      about="채널 하나가 게임 기능 하나입니다. 녹색은 요청량, 파란색은 응답 시간(p95)이고 2초마다 움직입니다."
      tools={
        <button className="btn" onClick={() => void document.documentElement.requestFullscreen?.().catch(() => {}).then(() => navigate('/wall'))}>
          <Maximize /> 벽 화면
        </button>
      }
    >
      {!s ? (
        <div className="loading">서버에 연결하는 중…</div>
      ) : (
        <>
          {live.status === 'lost' && (
            <div style={{ marginBottom: 14 }}>
              <Note tone="crit">실시간 연결이 끊겼습니다. 아래 값은 {clock(s.at)} 기준이고, 자동으로 다시 연결합니다.</Note>
            </div>
          )}
          {s.databaseSilent && (
            <div style={{ marginBottom: 14 }}>
              <Note tone="crit">서버가 데이터베이스에서 답을 받지 못하고 있습니다. 접속·요청·응답 시간은 지금 값이고, 게임 수치는 마지막으로 읽은 값입니다.</Note>
            </div>
          )}
          <Desk snapshot={s} />
          <Numbers snapshot={s} online={live.beats.map((b) => b.online)} rps={live.beats.map((b) => b.rps)} p95={live.beats.map((b) => b.p95)} />
          {wall ? (
            <div className="grid">
              <div className="c4 stack">
                <Traffic wall />
              </div>
              <div className="c5 stack">
                <Incidents wall />
                <ChannelHeat wall />
                <Feed events={live.events} />
              </div>
              <div className="c3 stack">
                <Where wall snapshot={s} />
              </div>
            </div>
          ) : (
            <>
              <div className="grid">
                <Where snapshot={s} />
                <div className="c7 stack" style={{ alignContent: 'stretch', gridTemplateRows: 'auto 1fr' }}>
                  <ChannelHeat />
                  <Incidents />
                </div>
              </div>
              <div className="grid">
                <Traffic />
                <Machine snapshot={s} />
              </div>
              <div className="grid">
                <Activity />
                <Studio snapshot={s} />
              </div>
              <div className="grid">
                <Feed span="c8" events={live.events} />
                <Money />
              </div>
            </>
          )}
        </>
      )}
    </Page>
  )
}

// ---- the desk ----

const STEPS = 22
/** Meters are logarithmic like a real one: 0.03 to 100 requests a second, 1 ms to 3 s. */
const level = (v: number, low: number, high: number) =>
  v <= 0 ? 0 : Math.max(0, Math.min(1, Math.log(v / low) / Math.log(high / low)))

function Meter({ value, thin, kind }: { value: number; thin?: boolean; kind: 'rate' | 'latency' }) {
  const lit = Math.round(value * STEPS)
  const peak = useRef({ at: 0, level: 0 })
  const now = Date.now()
  if (lit >= peak.current.level || now - peak.current.at > 12_000) peak.current = { at: now, level: lit }
  return (
    <div className={'meter' + (thin ? ' thin' : '')} aria-hidden>
      {Array.from({ length: STEPS }, (_, i) => {
        const on = i < lit
        const hold = !on && i === peak.current.level - 1
        const tone = kind === 'latency' ? (i >= STEPS * 0.83 ? 'over' : i >= STEPS * 0.66 ? 'hot' : 'lat') : 'on'
        return <i key={i} className={on ? tone : hold ? 'hold' : undefined} />
      })}
    </div>
  )
}

const Scale = ({ marks }: { marks: string[] }) => (
  <div className="scale" aria-hidden>
    {marks.map((m) => (
      <span key={m}>{m}</span>
    ))}
  </div>
)

function Desk({ snapshot }: { snapshot: Snapshot }) {
  const navigate = useNavigate()
  const canOperate = useCan('OPERATOR')
  const [locking, setLocking] = useState<Channel | null>(null)
  const { http, server } = snapshot
  return (
    <>
      <div className="desk">
        {snapshot.channels.map((c, i) => (
          <section key={c.id} className={'strip' + (c.locked ? ' muted-on' : '')} aria-label={c.label}>
            <div className="top">
              <span>CH {i + 1}</span>
              <span className={'clip' + (c.serverErrors ? ' lit' : '')} title="최근 5분에 서버 오류(5xx)가 있으면 켜집니다">
                CLIP
              </span>
            </div>
            <div className="meters">
              <Meter kind="rate" value={level(c.rps, 0.02, 60)} />
              <Meter kind="latency" thin value={level(c.p95, 1, 3000)} />
            </div>
            <dl className="reads">
              <dt>요청</dt>
              <dd>{dec(c.rps)}/s</dd>
              <dt>p95</dt>
              <dd>{c.count ? ms(c.p95) : '—'}</dd>
              <dt>거절</dt>
              <dd>{num(c.clientErrors)}</dd>
              <dt>오류</dt>
              <dd className={c.serverErrors ? 'down' : undefined}>{num(c.serverErrors)}</dd>
            </dl>
            <button
              className="mute"
              aria-pressed={c.locked}
              disabled={!c.locks || !canOperate}
              title={c.locks ? `${c.locks} 잠금` : '잠글 수 없는 채널입니다'}
              onClick={() => setLocking(c)}
            >
              {c.locked ? '잠김' : '잠금'}
            </button>
            <button className="tape" title="이 채널의 경로별 성능 보기" onClick={() => void navigate('/server?domain=' + c.id)}>
              {c.label}
            </button>
          </section>
        ))}
        <section className="strip master" aria-label="전체">
          <div className="top">
            <span>MASTER</span>
            <span>{server.instance}</span>
          </div>
          <div className="meters">
            <Scale marks={['60/s', '10', '1', '0.1', '']} />
            <Meter kind="rate" value={level(http.rps, 0.02, 60)} />
            <Meter kind="latency" value={level(http.p95, 1, 3000)} />
            <Scale marks={['3초', '300', '30', '3ms', '']} />
          </div>
          <dl className="reads">
            <dt>CPU</dt>
            <dd>{dec(server.cpu * 100)}%</dd>
            <dt>힙</dt>
            <dd>
              {num(server.heapUsedMb)}/{num(server.heapMaxMb)}MB
            </dd>
            <dt>DB 연결</dt>
            <dd>
              {server.dbActive}/{server.dbMax}
            </dd>
            <dt>가동</dt>
            <dd>{span(server.uptimeSeconds)}</dd>
          </dl>
          <button className="mute" aria-pressed={snapshot.maintenance} onClick={() => void navigate('/switches')}>
            {snapshot.maintenance ? '점검 중' : '점검 모드'}
          </button>
          <button className="tape" onClick={() => void navigate('/server')}>
            전체
          </button>
        </section>
      </div>
      {locking && <LockDialog channel={locking} onClose={() => setLocking(null)} />}
    </>
  )
}

function Numbers({ snapshot: s, online, rps, p95 }: { snapshot: Snapshot; online: number[]; rps: number[]; p95: number[] }) {
  return (
    <Stats>
      <Stat label="접속 중" value={num(s.online5m)} unit="명" note={`1분 안에 ${num(s.onlineNow)}명`} trend={online} />
      <Stat label="초당 요청" value={dec(s.http.rps)} unit="/s" note={`요청당 SQL ${dec(s.http.sqlPerRequest)}번`} trend={rps} />
      <Stat label="응답 시간 p95" value={ms(s.http.p95)} note={`중앙값 ${ms(s.http.p50)} · p99 ${ms(s.http.p99)}`} trend={p95} />
      <Stat label="서버 오류율" value={dec(s.http.errorRate)} unit="%" note={`거절 ${dec(s.http.clientErrorRate)}% · 최근 5분`} />
      <Stat label="오늘 접속" value={num(s.game.activeToday)} unit="명" note={`신규 ${num(s.game.newUsersToday)}명`} />
      <Stat label="오늘 발매" value={num(s.game.releasesToday)} unit="건" note={`곡 해금 ${num(s.game.unlocksToday)}건`} />
      <Stat label="재화 총량" value={short(s.game.supply)} note={`오늘 ${signed(s.game.issuedToday - s.game.spentToday)}`} />
    </Stats>
  )
}

function Traffic({ wall }: { wall?: boolean }) {
  const history = useQuery({ queryKey: ['history', 1], queryFn: () => get<HistoryPoint[]>('/ops/history?hours=1'), refetchInterval: 10_000 })
  const incidents = useQuery({ queryKey: ['incidents'], queryFn: () => get<Incident[]>('/ops/incidents') })
  const points = history.data ?? []
  const zones = useMemo(() => zonesOf(points.map((p) => p.at), incidents.data), [points, incidents.data])
  const option = useMemo(
    () => timeLines(points.map((p) => p.at), [{ name: '초당 요청', color: SERIES[0]!, values: points.map((p) => p.rps), area: true }], { format: dec, exact: (v) => dec(v) + '/s', zones }),
    [points, zones],
  )
  const slow = useMemo(
    () =>
      timeLines(
        points.map((p) => p.at),
        [
          { name: 'p50', color: SERIES[0]!, values: points.map((p) => (p.rps ? p.p50 : null)) },
          { name: 'p95', color: SERIES[1]!, values: points.map((p) => (p.rps ? p.p95 : null)) },
        ],
        { format: ms, exact: ms, zones, log: true },
      ),
    [points, zones],
  )
  const table = () => ({
    heads: ['시각', '요청/s', 'p50 ms', 'p95 ms', '거절', '오류'],
    rows: points.map((p) => [clock(p.at), p.rps, p.p50, p.p95, p.clientErrors, p.serverErrors]).reverse(),
  })
  return (
    <>
      <Figure span={wall ? undefined : 'c4'} title="요청량" about={'최근 1시간' + (zones.length ? ' · 붉은 구간은 인시던트' : '')} group="traffic" option={option} table={table} height={wall ? 190 : 274} />
      <Figure
        span={wall ? undefined : 'c4'}
        title="응답 시간"
        about="최근 1시간 · 눈금 한 칸이 10배"
        group="traffic"
        option={slow}
        table={table}
        height={wall ? 168 : 250}
        legend={[
          { name: '중앙값(p50)', color: SERIES[0]! },
          { name: 'p95', color: SERIES[1]! },
        ]}
      />
    </>
  )
}

/** Which room of the building the players are in, by the screen open on their phone. */
function Where({ snapshot: s, wall }: { snapshot: Snapshot; wall?: boolean }) {
  return (
    <Module span={wall ? undefined : 'c5'} title="지금 유저가 있는 곳" about={`${num(s.present.reduce((n, p) => n + p.players, 0))}명이 플레이 중`} flush tools={!wall && <Link className="small soft" to="/sessions?kind=live">세션 보기</Link>}>
      <Building present={s.present} />
    </Module>
  )
}

/** What the machine has left. A needle in the amber stretch is worth a look, in the red one it is urgent. */
function Machine({ snapshot: { server, http } }: { snapshot: Snapshot }) {
  return (
    <Module span="c4" title="서버 자원" tools={<Link className="small soft" to="/server">자세히</Link>}>
      <div className="dials two-up">
        <Dial label="CPU" share={server.cpu} text={dec(server.cpu * 100) + '%'} />
        <Dial label="힙 메모리" share={server.heapUsedMb / server.heapMaxMb} text={dec((100 * server.heapUsedMb) / server.heapMaxMb) + '%'} />
        <Dial label="DB 연결" share={server.dbActive / server.dbMax} text={`${server.dbActive}/${server.dbMax}`} />
        <Dial label="서버 오류율" share={http.errorRate / 5} warn={0.2} crit={0.6} text={dec(http.errorRate) + '%'} />
      </div>
    </Module>
  )
}

type View = 'count' | 'p95' | 'failed'

/** Every channel over the last hour at once: which part of the game got busy, slow or refused, and when. */
function ChannelHeat({ wall }: { wall?: boolean }) {
  const navigate = useNavigate()
  const [view, setView] = useState<View>('count')
  const line = useQuery({ queryKey: ['timeline'], queryFn: () => get<Timeline>('/ops/apm/timeline'), refetchInterval: 20_000 })
  const t = line.data
  const rows = useMemo(() => t?.channels.map((c) => (view === 'count' ? c.count : view === 'p95' ? c.p95 : c.clientErrors.map((n, i) => n + c.serverErrors[i]!))) ?? [], [t, view])
  const exact = (v: number) => (view === 'p95' ? ms(v) : num(v) + '건')
  const option = useMemo(
    () =>
      heat(
        t?.at.map(hhmm) ?? [],
        t?.channels.map((c) => c.label) ?? [],
        rows.flatMap((row, y) => row.map((v, x): [number, number, number] => [x, y, v])),
        exact,
        { curve: true },
      ),
    [t, rows],
  )
  return (
    <Figure
      title="채널별 1시간"
      about="밝을수록 큰 값 · 1분에 한 칸"
      height={wall ? 150 : 282}
      empty={line.isError ? '채널 기록을 불러오지 못했습니다.' : false}
      tools={!wall && <Segmented<View> label="지표" value={view} options={[['count', '요청'], ['p95', '응답 시간'], ['failed', '거절·오류']]} onChange={setView} />}
      option={option}
      onPick={(p) => t && void navigate('/server?domain=' + t.channels[Math.floor(p.dataIndex / t.at.length)]!.id)}
      table={() => ({ heads: ['시각', ...t!.channels.map((c) => c.label)], rows: t!.at.map((a, i) => [hhmm(a), ...rows.map((row) => row[i]!)]).reverse() })}
    />
  )
}

const DOING: [string, string][] = [
  ['RELEASE_REVENUE', '발매'],
  ['PRODUCTION_COST', '녹음 시작'],
  ['TRAINING_COST', '훈련 시작'],
  ['GIG_PAY', '일감 보수'],
  ['RECRUIT_COST', '영입'],
  ['BID_HOLD', '입찰'],
]
const useActivity = () => useQuery({ queryKey: ['activity'], queryFn: () => get<GameMinute[]>('/ops/activity'), refetchInterval: 15_000 })

/** What players did, minute by minute. A part of the game that stops working shows up as a color that disappears. */
function Activity() {
  const rows = useActivity().data ?? []
  const series = useMemo(() => {
    const known = new Set(DOING.map(([r]) => r))
    return [
      ...DOING.map(([r, name], i) => ({ name, color: SERIES[i]!, values: rows.map((m) => m.byReason[r] ?? 0) })),
      { name: '나머지', color: OTHER, values: rows.map((m) => Object.entries(m.byReason).reduce((s, [r, n]) => s + (known.has(r) ? 0 : n), 0)) },
    ]
  }, [rows])
  return (
    <Figure
      span="c8"
      title="유저가 하는 일"
      about="최근 1시간, 1분마다 · 재화가 움직인 횟수"
      height={250}
      empty={rows.length > 0 && rows.every((m) => !Object.keys(m.byReason).length) && '최근 1시간에 재화가 움직이지 않았습니다.'}
      legend={series.map((s) => ({ ...s, box: true }))}
      option={useMemo(() => bars(rows.map((m) => hhmm(m.at)), series, { dense: true, format: num }), [rows, series])}
      table={() => ({ heads: ['시각', ...series.map((s) => s.name)], rows: rows.map((m, i) => [hhmm(m.at), ...series.map((s) => s.values[i]!)]).reverse() })}
    />
  )
}

function Money() {
  const rows = useActivity().data ?? []
  const all = (key: 'issued' | 'spent') => rows.reduce((s, m) => s + m[key], 0)
  return (
    <Figure
      span="c4"
      title="재화 흐름"
      about={`1시간 순증 ${signed(all('issued') - all('spent'))}`}
      height={388}
      legend={[{ name: '발행', color: SERIES[2]!, box: true }, { name: '소모', color: SERIES[1]!, box: true }]}
      option={useMemo(
        () =>
          bars(
            rows.map((m) => hhmm(m.at)),
            [
              { name: '발행', color: SERIES[2]!, values: rows.map((m) => m.issued) },
              { name: '소모', color: SERIES[1]!, values: rows.map((m) => -m.spent) },
            ],
            { dense: true, exact: (v) => num(Math.abs(v)), format: (v) => short(Math.abs(v)) },
          ),
        [rows],
      )}
      table={() => ({ heads: ['시각', '발행', '소모'], rows: rows.map((m) => [hhmm(m.at), m.issued, m.spent]).reverse() })}
    />
  )
}

function Incidents({ wall }: { wall?: boolean }) {
  const incidents = useQuery({ queryKey: ['incidents'], queryFn: () => get<Incident[]>('/ops/incidents') })
  const open = incidents.data?.filter((i) => i.status !== 'RESOLVED') ?? []
  const closed = incidents.data?.filter((i) => i.resolvedAt) ?? []
  useNow(10_000)
  return (
    <Module span={wall ? undefined : 'c4'} title="지금 열린 인시던트" lit={open.some((i) => i.severity === 'CRIT')} flush tools={<Link className="small soft" to="/alerts">모두 보기</Link>}>
      <Load query={incidents}>
        {() =>
          open.length ? (
            <ul className={wall ? 'side-by-side' : undefined}>
              {open.slice(0, wall ? 2 : 6).map((i) => (
                <li key={i.id} style={{ padding: '8px 16px', display: 'grid', gap: 3 }}>
                  <div className="row">
                    <Tag tone={i.severity === 'CRIT' ? 'crit' : i.severity === 'WARN' ? 'warn' : 'plain'}>{severity(i.severity)}</Tag>
                    <Link to={'/alerts?incident=' + i.id}>{i.title}</Link>
                  </div>
                  <span className="small muted">
                    {ago(i.openedAt)} 시작 · 기준 {dec(i.threshold)} · 최고 {dec(i.peakValue)}
                    {i.ackedBy && ` · ${i.ackedBy} 확인`}
                  </span>
                </li>
              ))}
            </ul>
          ) : (
            <div className="empty">
              <BadgeCheck aria-hidden style={{ color: '#7ddc8d' }} />
              <p>열린 인시던트가 없습니다.</p>
            </div>
          )
        }
      </Load>
      {!wall && closed.length > 0 && (
        <>
          <h3 style={{ fontSize: 12, fontWeight: 500, color: 'var(--ink-3)', padding: '12px 16px 4px' }}>최근에 닫힌 것</h3>
          <ul>
            {closed.slice(0, 5).map((i) => (
              <li key={i.id} className="row small" style={{ padding: '4px 16px', flexWrap: 'nowrap' }}>
                <Link className="soft" to={'/alerts?incident=' + i.id}>{i.title}</Link>
                <span className="muted nowrap" style={{ marginLeft: 'auto' }}>
                  {ago(i.resolvedAt)} · {span((new Date(i.resolvedAt!).getTime() - new Date(i.openedAt).getTime()) / 1000)} 동안
                </span>
              </li>
            ))}
          </ul>
        </>
      )}
    </Module>
  )
}

const KINDS: Record<GameEvent['kind'], [string, LucideIcon]> = {
  SIGN_UP: ['가입', UserPlus],
  AGENCY: ['설립', Building2],
  MONEY: ['재화', Coins],
  RELEASE: ['발매', Disc3],
  UNLOCK: ['해금', BadgeCheck],
  BID: ['입찰', Gavel],
  SANCTION: ['제재', Ban],
}

function Feed({ events, span }: { events: GameEvent[]; span?: 'c8' }) {
  const [frozen, setFrozen] = useState<GameEvent[] | null>(null)
  const [only, setOnly] = useState<GameEvent['kind'] | ''>('')
  const shown = (frozen ?? events).filter((e) => !only || e.kind === only).slice(0, 120)
  const opened = useRef(Date.now())
  return (
    <Module
      span={span}
      title="게임에서 지금 일어나는 일"
      flush
      tools={
        <>
          <select value={only} onChange={(e) => setOnly(e.target.value as typeof only)} aria-label="이벤트 종류" style={{ width: 'auto', padding: '2px 8px' }}>
            <option value="">모든 종류</option>
            {Object.entries(KINDS).map(([k, [text]]) => (
              <option key={k} value={k}>
                {text}
              </option>
            ))}
          </select>
          <button className="btn tiny" aria-pressed={!!frozen} onClick={() => setFrozen(frozen ? null : events)}>
            {frozen ? <Play /> : <Pause />}
            {frozen ? '이어 보기' : '멈추기'}
          </button>
        </>
      }
    >
      {shown.length ? (
        <ul className="feed">
          {shown.map((e) => {
            const [text, Icon] = KINDS[e.kind]
            const [what, detail] = describe(e)
            return (
              <li key={e.key} className={new Date(e.at).getTime() > opened.current ? 'fresh' : undefined}>
                <time>{clock(e.at)}</time>
                <span className="kind">
                  <Icon aria-hidden />
                  {text}
                </span>
                <span className="what">
                  {e.userId ? <Link to={'/users/' + e.userId}>{e.agency ?? '유저 ' + e.userId}</Link> : '—'}{' '}
                  <span className="soft">
                    {what !== text && what} {detail}
                  </span>
                </span>
                <span className={'mono ' + (e.kind === 'BID' ? '' : (e.amount ?? 0) < 0 ? 'down' : 'up')}>
                  {e.amount === undefined ? '' : e.kind === 'BID' ? num(e.amount) : signed(e.amount)}
                </span>
              </li>
            )
          })}
        </ul>
      ) : (
        <div className="empty">아직 들어온 이벤트가 없습니다. 유저가 무언가 하면 여기에 바로 나타납니다.</div>
      )}
    </Module>
  )
}

function Elapsed({ from, to, now }: { from: string; to: string; now: number }) {
  const end = new Date(to).getTime()
  const start = new Date(from).getTime()
  return (
    <div className="bar" style={{ margin: '6px 0 4px' }}>
      <i style={{ width: Math.max(0, Math.min(100, (100 * (now - start)) / (end - start))) + '%' }} />
    </div>
  )
}

function Studio({ snapshot: s }: { snapshot: Snapshot }) {
  const now = useNow()
  const a = s.game.auction
  const work: [string, number][] = [
    ['녹음 중', s.game.productions],
    ['발매 대기', s.game.waitingReleases],
    ['훈련 중', s.game.trainings],
    ['일감 중', s.game.gigs],
  ]
  return (
    <Module span="c4" title="진행 중인 작업">
      <ul className="amounts">
        {work.map(([name, n]) => (
          <li key={name}>
            <span>{name}</span>
            <div className="bar">
              <i style={{ width: (100 * n) / Math.max(1, ...work.map((w) => w[1])) + '%' }} />
            </div>
            <span className="num">{num(n)}</span>
          </li>
        ))}
      </ul>
      <p className={'small ' + (s.game.overdueSeconds > 60 ? 'down' : 'muted')} style={{ marginTop: 8 }}>
        끝난 작업의 처리 지연 {span(s.game.overdueSeconds)}
      </p>
      <hr style={{ border: 0, borderTop: '1px solid var(--line)', margin: '16px 0' }} />
      <h3 style={{ fontSize: 14, marginBottom: 8 }}>경매</h3>
      {a ? (
        <>
          <p className="soft">{a.status === 'OPEN' ? `${a.roundId}회차 마감까지` : a.status === 'SETTLING' ? `${a.roundId}회차 정산 중` : '다음 개장까지'}</p>
          {a.status === 'OPEN' && <Elapsed from={a.opensAt} to={a.closesAt} now={now} />}
          <p className="mono" style={{ fontSize: 34, fontWeight: 600, lineHeight: 1.3, letterSpacing: '-0.03em' }}>
            {a.status === 'SETTLING' ? '—' : countdown(a.status === 'OPEN' ? a.closesAt : a.opensAt, now)}
          </p>
          {a.status === 'OPEN' && (
            <p className="small soft">
              입찰 {num(a.bids)}번 · 최고가 {num(a.topPrice)} · 연장 {a.extendCount}번
            </p>
          )}
          <Link className="small" to="/auctions">
            경매 현황 보기
          </Link>
        </>
      ) : (
        <p className="muted">예정된 회차가 없습니다.</p>
      )}
    </Module>
  )
}
