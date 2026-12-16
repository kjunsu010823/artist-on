import { useQuery } from '@tanstack/react-query'
import { Plus } from 'lucide-react'
import { useState } from 'react'
import { useSearchParams } from 'react-router'
import { get, messageOf, post, put } from '../lib/api'
import { ago, dateTime, dec, incidentStatus, num, severity, span } from '../lib/format'
import { queryClient } from '../lib/query'
import type { Incident, MetricDef, Rule, RuleStatus } from '../lib/types'
import { Lanes, Limit } from '../ui/gauges'
import { ActionDialog, Dialog, Field, Load, Module, Note, Page, Segmented, Stat, Stats, Table, Tag, toast, useCan, type Tone } from '../ui/kit'

interface AlertsAnswer {
  rules: RuleStatus[]
  metrics: MetricDef[]
  webhook: boolean
}

const severityTone = (s: string): Tone => (s === 'CRIT' ? 'crit' : s === 'WARN' ? 'warn' : 'plain')

export default function Alerts() {
  const canOperate = useCan('OPERATOR')
  const [params, setParams] = useSearchParams()
  const [editing, setEditing] = useState<Partial<Rule> | null>(null)
  const alerts = useQuery({ queryKey: ['alerts'], queryFn: () => get<AlertsAnswer>('/ops/alerts'), refetchInterval: 10_000 })
  const incidents = useQuery({ queryKey: ['incidents'], queryFn: () => get<Incident[]>('/ops/incidents'), refetchInterval: 30_000 })
  const opened = params.get('incident')
  return (
    <Page
      title="경보·인시던트"
      about="규칙이 정한 시간 동안 기준을 넘으면 인시던트가 열리고, 1분 동안 정상이면 저절로 닫힙니다."
      tools={
        canOperate && (
          <button className="btn main" onClick={() => setEditing({ name: '', comparator: 'GT', threshold: 0, forSeconds: 60, severity: 'WARN', enabled: true })}>
            <Plus /> 규칙 추가
          </button>
        )
      }
    >
      {incidents.data && <Summary rows={incidents.data} />}
      <div className="grid">
        {incidents.data && <Flow rows={incidents.data} onPick={(id) => setParams({ incident: String(id) })} />}
        <Module
          span="c12"
          title="규칙과 지금 값"
          about={alerts.data && '흰 선이 기준, 붉은 쪽이 넘은 구간 · ' + (alerts.data.webhook ? '외부 메신저로도 알립니다' : '외부 메신저 알림은 꺼져 있습니다')}
          flush
        >
          <Load query={alerts}>
            {(a) => (
              <div className="rules">
                {a.rules.map((r) => (
                  <RuleCard key={r.rule.id} status={r} onPick={canOperate ? () => setEditing(r.rule) : undefined} />
                ))}
              </div>
            )}
          </Load>
        </Module>
        <Module span="c12" title="인시던트 기록" flush>
          <Load query={incidents}>
            {(rows) => (
              <Table<Incident>
                tall
                rows={rows}
                rowKey={(i) => i.id}
                empty="아직 열린 적이 없습니다."
                onPick={(i) => setParams({ incident: String(i.id) })}
                columns={[
                  { head: '상태', cell: (i) => (i.status === 'OPEN' ? <Tag tone="crit">발생</Tag> : i.status === 'ACK' ? <Tag tone="warn">확인함</Tag> : <Tag tone="good">종료</Tag>) },
                  { head: '수준', cell: (i) => severity(i.severity) },
                  { head: '내용', cell: (i) => i.title },
                  { head: '기준', num: true, cell: (i) => dec(i.threshold) },
                  { head: '최고', num: true, cell: (i) => dec(i.peakValue) },
                  { head: '시작', num: true, cell: (i) => dateTime(i.openedAt) },
                  { head: '이어진 시간', num: true, cell: (i) => span(((i.resolvedAt ? new Date(i.resolvedAt).getTime() : Date.now()) - new Date(i.openedAt).getTime()) / 1000) },
                  { head: '확인한 사람', cell: (i) => i.ackedBy ?? '—' },
                ]}
              />
            )}
          </Load>
        </Module>
      </div>
      {opened && <IncidentDialog id={Number(opened)} onClose={() => setParams({})} />}
      {editing && alerts.data && <RuleDialog rule={editing} metrics={alerts.data.metrics} onClose={() => setEditing(null)} />}
    </Page>
  )
}

const until = (i: Incident) => (i.resolvedAt ? new Date(i.resolvedAt).getTime() : Date.now())
const since = (i: Incident) => new Date(i.openedAt).getTime()

function Summary({ rows }: { rows: Incident[] }) {
  const open = rows.filter((i) => i.status !== 'RESOLVED')
  const week = rows.filter((i) => Date.now() - since(i) < 7 * 86_400_000)
  const average = (list: number[]) => (list.length ? span(list.reduce((s, v) => s + v, 0) / list.length / 1000) : '—')
  return (
    <Stats>
      <Stat label="지금 열린 인시던트" value={<span className={open.length ? 'down' : undefined}>{num(open.length)}</span>} unit="건" note={open.length ? `확인 전 ${open.filter((i) => i.status === 'OPEN').length}건` : '모두 정상입니다'} />
      <Stat label="최근 7일" value={num(week.length)} unit="건" note={`긴급 ${week.filter((i) => i.severity === 'CRIT').length}건`} />
      <Stat label="확인까지 평균" value={average(week.filter((i) => i.ackedAt).map((i) => new Date(i.ackedAt!).getTime() - since(i)))} note="최근 7일, 사람이 확인한 건" />
      <Stat label="정상까지 평균" value={average(week.filter((i) => i.resolvedAt).map((i) => until(i) - since(i)))} note="최근 7일, 닫힌 건" />
    </Stats>
  )
}

/** Incidents side by side in time: what broke together usually has one cause. */
function Flow({ rows, onPick }: { rows: Incident[]; onPick: (id: number) => void }) {
  const [hours, setHours] = useState(24)
  const to = Date.now()
  const from = to - hours * 3_600_000
  const shown = rows.filter((i) => until(i) >= from)
  return (
    <Module span="c12" title="인시던트 흐름" about="막대를 누르면 대응 기록이 열립니다" flush tools={<Segmented label="기간" value={hours} options={[[1, '1시간'], [6, '6시간'], [24, '하루'], [168, '일주일']]} onChange={setHours} />}>
      {shown.length ? (
        <>
          <div className="legend" style={{ padding: '0 16px 10px' }}>
            {(['CRIT', 'WARN', 'INFO'] as const).map((s) => (
              <span key={s}>
                <i className="box" style={{ background: `var(--${s === 'CRIT' ? 'crit' : s === 'WARN' ? 'warn' : 'blue'})` }} />
                {severity(s)}
              </span>
            ))}
            <span className="muted">깜빡이면 아직 열려 있음</span>
          </div>
          <Lanes
            from={from}
            to={to}
            onPick={onPick}
            stays={shown.map((i) => ({
              id: i.id,
              lane: i.title,
              from: since(i),
              to: until(i),
              tone: i.severity === 'CRIT' ? 'crit' : i.severity === 'WARN' ? 'warn' : 'info',
              open: i.status !== 'RESOLVED',
              text: `${i.title} · ${dateTime(i.openedAt)}부터 ${span((until(i) - since(i)) / 1000)} · 최고 ${dec(i.peakValue)}`,
            }))}
          />
        </>
      ) : (
        <div className="empty">이 기간에 열린 인시던트가 없습니다.</div>
      )}
    </Module>
  )
}

function RuleCard({ status: { rule, metric, value, breachedSince }, onPick }: { status: RuleStatus; onPick?: () => void }) {
  const over = rule.enabled && !!breachedSince
  const tone = over ? (rule.severity === 'CRIT' ? 'crit' : 'warn') : 'good'
  const Box = onPick ? 'button' : 'div'
  return (
    <Box className={'rule ' + (over ? tone : '')} onClick={onPick} title={metric?.help}>
      <header>
        <span>{rule.name}</span>
        {!rule.enabled ? <Tag>꺼짐</Tag> : value === undefined ? <Tag>값 없음</Tag> : over ? <Tag tone={severityTone(rule.severity)}>기준 넘음</Tag> : <Tag tone="good">정상</Tag>}
      </header>
      <b className="value">
        {dec(value)}
        {value !== undefined && <small>{metric?.unit}</small>}
      </b>
      <Limit value={value} threshold={rule.threshold} above={rule.comparator === 'GT'} tone={rule.enabled ? tone : 'plain'} />
      <span className="small muted">
        {rule.comparator === 'GT' ? '>' : '<'} {dec(rule.threshold)}
        {metric?.unit} · {rule.forSeconds ? span(rule.forSeconds) + ' 동안' : '즉시'} · {severity(rule.severity)}
      </span>
    </Box>
  )
}

function RuleDialog({ rule, metrics, onClose }: { rule: Partial<Rule>; metrics: MetricDef[]; onClose: () => void }) {
  const [r, setR] = useState({ ...rule, metric: rule.metric ?? metrics[0]!.key } as Rule)
  const metric = metrics.find((m) => m.key === r.metric)
  const change = (next: Partial<Rule>) => setR({ ...r, ...next })
  return (
    <ActionDialog
      title={rule.id ? '경보 규칙 고치기' : '경보 규칙 추가'}
      action="저장"
      onClose={onClose}
      run={async () => {
        const { id, ...body } = r
        await (id ? put('/ops/alerts/' + id, body) : post('/ops/alerts', body))
        await queryClient.invalidateQueries({ queryKey: ['alerts'] })
        toast('규칙을 저장했습니다.')
      }}
    >
      <Field label="이름">
        <input value={r.name} maxLength={80} required onChange={(e) => change({ name: e.target.value })} />
      </Field>
      <Field label="지표" hint={metric?.help}>
        <select value={r.metric} onChange={(e) => change({ metric: e.target.value })}>
          {metrics.map((m) => (
            <option key={m.key} value={m.key}>
              {m.label}
            </option>
          ))}
        </select>
      </Field>
      <div className="two">
        <Field label="비교">
          <select value={r.comparator} onChange={(e) => change({ comparator: e.target.value as Rule['comparator'] })}>
            <option value="GT">기준보다 크면</option>
            <option value="LT">기준보다 작으면</option>
          </select>
        </Field>
        <Field label={`기준 (${metric?.unit ?? ''})`}>
          <input type="number" step="any" required value={r.threshold} onChange={(e) => change({ threshold: Number(e.target.value) })} />
        </Field>
        <Field label="이어진 시간 (초)">
          <input type="number" min={0} max={86400} required value={r.forSeconds} onChange={(e) => change({ forSeconds: Number(e.target.value) })} />
        </Field>
        <Field label="수준">
          <select value={r.severity} onChange={(e) => change({ severity: e.target.value as Rule['severity'] })}>
            {['INFO', 'WARN', 'CRIT'].map((s) => (
              <option key={s} value={s}>
                {severity(s)}
              </option>
            ))}
          </select>
        </Field>
      </div>
      <label className="check">
        <input type="checkbox" checked={r.enabled} onChange={(e) => change({ enabled: e.target.checked })} /> 이 규칙을 켭니다
      </label>
    </ActionDialog>
  )
}

interface IncidentDetail {
  incident: Incident
  metric?: MetricDef
  notes: { id: number; adminLoginId?: string; body: string; at: string }[]
}

function IncidentDialog({ id, onClose }: { id: number; onClose: () => void }) {
  const canOperate = useCan('OPERATOR')
  const [note, setNote] = useState('')
  const detail = useQuery({ queryKey: ['incidents', id], queryFn: () => get<IncidentDetail>('/ops/incidents/' + id) })
  const send = async (path: string, body?: unknown) => {
    try {
      await post(`/ops/incidents/${id}/${path}`, body)
      setNote('')
    } catch (e) {
      toast(messageOf(e), 'crit')
    }
    await queryClient.invalidateQueries({ queryKey: ['incidents'] })
  }
  return (
    <Dialog wide title={detail.data?.incident.title ?? '인시던트'} onClose={onClose}>
      <Load query={detail}>
        {({ incident: i, metric, notes }) => (
          <>
            <div className="row">
              <Tag tone={severityTone(i.severity)}>{severity(i.severity)}</Tag>
              <Tag tone={i.status === 'RESOLVED' ? 'good' : 'plain'}>{incidentStatus(i.status)}</Tag>
              {i.status === 'OPEN' && canOperate && (
                <button className="btn main" onClick={() => void send('ack')}>
                  내가 확인 중
                </button>
              )}
            </div>
            <dl className="defs">
              <dt>지표</dt>
              <dd>
                {metric?.label} <span className="muted">{metric?.help}</span>
              </dd>
              <dt>열릴 때 값 · 최고</dt>
              <dd className="mono">
                {dec(i.openedValue)} · {dec(i.peakValue)} {metric?.unit} (기준 {dec(i.threshold)})
              </dd>
              <dt>시작</dt>
              <dd>{dateTime(i.openedAt)}</dd>
              <dt>확인</dt>
              <dd>{i.ackedAt ? `${i.ackedBy} · ${dateTime(i.ackedAt)}` : '아직 아무도 확인하지 않았습니다'}</dd>
              <dt>종료</dt>
              <dd>{dateTime(i.resolvedAt)}</dd>
            </dl>
            <h3 style={{ fontSize: 14 }}>대응 기록</h3>
            {notes.length ? (
              <ul style={{ display: 'grid', gap: 10 }}>
                {notes.map((n) => (
                  <li key={n.id}>
                    <span className="small muted">
                      {n.adminLoginId ?? '자동'} · {ago(n.at)}
                    </span>
                    <p style={{ whiteSpace: 'pre-wrap' }}>{n.body}</p>
                  </li>
                ))}
              </ul>
            ) : (
              <Note>원인과 한 일을 남기면 다음에 같은 일이 생겼을 때 바로 찾을 수 있습니다.</Note>
            )}
            {canOperate && (
              <form
                className="row"
                onSubmit={(e) => {
                  e.preventDefault()
                  void send('notes', { body: note })
                }}
              >
                <input style={{ flex: 1 }} value={note} maxLength={1000} required aria-label="대응 기록" placeholder="원인, 한 일" onChange={(e) => setNote(e.target.value)} />
                <button className="btn">기록 남기기</button>
              </form>
            )}
          </>
        )}
      </Load>
    </Dialog>
  )
}
