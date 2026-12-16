import { useQuery } from '@tanstack/react-query'
import { ArrowRight, FlaskConical, RotateCcw, Save, Send } from 'lucide-react'
import { useEffect, useMemo, useRef, useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { PATCH_TONE, Readable } from './Balance'
import ForecastView from './ForecastView'
import { get, messageOf, post, put } from '../lib/api'
import { problemOf, sameValue } from '../lib/balance'
import { dateTime, dec, num, patchStatus, toInstant } from '../lib/format'
import { queryClient } from '../lib/query'
import type { BalanceValue, Impact, Patch } from '../lib/types'
import type { Forecast } from '../sim/forecast'
import type { Answer, Job } from '../sim/worker'
import { ActionDialog, Field, Load, Module, Note, Page, Segmented, Table, Tabs, Tag, toast, useCan, useSession } from '../ui/kit'

export default function PatchEditor() {
  const { id } = useParams()
  const fresh = id === 'new'
  const values = useQuery({ queryKey: ['balance'], queryFn: () => get<BalanceValue[]>('/ops/balance') })
  const patch = useQuery({ queryKey: ['patches', id], queryFn: () => get<Patch>('/ops/patches/' + id), enabled: !fresh })
  if (fresh) return <Load query={values}>{(v) => <Editor key="new" values={v} />}</Load>
  return (
    <Load query={patch}>
      {(p) => <Load query={values}>{(v) => <Opened key={p.id + p.status} patch={p} values={v} />}</Load>}
    </Load>
  )
}

function Opened({ patch, values }: { patch: Patch; values: BalanceValue[] }) {
  const session = useSession()
  const mine = patch.authorId === session.adminId
  if (mine && session.role !== 'VIEWER' && (patch.status === 'DRAFT' || patch.status === 'REJECTED')) return <Editor patch={patch} values={values} />
  return <Review patch={patch} values={values} />
}

// ---- simulation in a worker, so the page stays responsive ----

function useSimulation(values: BalanceValue[], changes: Record<string, string>) {
  const [state, setState] = useState<{ progress: number | null; error: string; result: Forecast | null; of: string }>({ progress: null, error: '', result: null, of: '' })
  const worker = useRef<Worker | null>(null)
  useEffect(() => () => worker.current?.terminate(), [])
  const run = (players: number, hours: number) => {
    worker.current?.terminate()
    const w = new Worker(new URL('../sim/worker.ts', import.meta.url), { type: 'module' })
    worker.current = w
    const of = JSON.stringify(changes)
    setState({ progress: 0, error: '', result: null, of })
    w.onmessage = ({ data }: MessageEvent<Answer>) => {
      if ('progress' in data) setState((s) => ({ ...s, progress: data.progress }))
      else if ('error' in data) setState({ progress: null, error: data.error, result: null, of })
      else setState({ progress: null, error: '', result: data.result, of })
    }
    w.onerror = () => setState({ progress: null, error: '시뮬레이션을 시작하지 못했습니다.', result: null, of })
    w.postMessage({ values, changes, players, hours } satisfies Job)
  }
  return { ...state, run, stale: state.result !== null && state.of !== JSON.stringify(changes) }
}

function Editor({ patch, values }: { patch?: Patch; values: BalanceValue[] }) {
  const navigate = useNavigate()
  const [title, setTitle] = useState(patch?.title ?? '')
  const [note, setNote] = useState(patch?.note ?? '')
  const [draft, setDraft] = useState<Record<string, string>>(() => Object.fromEntries(patch?.changes.map((c) => [c.target, c.newValue]) ?? []))
  const groups = [...new Set(values.map((v) => v.spec.group))]
  const [group, setGroup] = useState(groups[0]!)
  const [hours, setHours] = useState(8)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  const changes = useMemo(() => Object.fromEntries(values.filter((v) => draft[v.spec.target] !== undefined && !sameValue(draft[v.spec.target]!, v.value)).map((v) => [v.spec.target, draft[v.spec.target]!])), [draft, values])
  const changed = values.filter((v) => changes[v.spec.target] !== undefined)
  const wrong = changed.filter((v) => problemOf(v.spec, changes[v.spec.target]!))
  const ready = changed.length > 0 && wrong.length === 0
  const sim = useSimulation(values, changes)

  const save = async (submit: boolean) => {
    setBusy(true)
    setError('')
    try {
      const body = { title, note, changes: changed.map((v) => ({ target: v.spec.target, newValue: changes[v.spec.target] })) }
      const saved = patch ? await put<Patch>('/ops/patches/' + patch.id, body) : await post<Patch>('/ops/patches', body)
      if (submit) await post('/ops/patches/' + saved.id + '/submit', { forecast: sim.result && !sim.stale ? JSON.stringify(sim.result) : undefined })
      await queryClient.invalidateQueries({ queryKey: ['patches'] })
      toast(submit ? '검토를 요청했습니다.' : '초안을 저장했습니다.')
      void navigate('/balance/' + saved.id, { replace: true })
    } catch (e) {
      setError(messageOf(e))
    }
    setBusy(false)
  }

  return (
    <Page
      title={patch ? `패치 #${patch.id} 고치기` : '밸런스 패치 쓰기'}
      tools={
        <>
          <button className="btn" disabled={!ready || !title.trim() || busy} onClick={() => void save(false)}>
            <Save /> 초안 저장
          </button>
          <button className="btn main" disabled={!ready || !title.trim() || busy || !sim.result || sim.stale} title={!sim.result || sim.stale ? '지금 값으로 시뮬레이션을 돌린 뒤 요청할 수 있습니다' : undefined} onClick={() => void save(true)}>
            <Send /> 검토 요청
          </button>
        </>
      }
    >
      <Steps patch={patch} />
      {patch?.status === 'REJECTED' && (
        <div style={{ marginBottom: 14 }}>
          <Note tone="warn">
            {patch.reviewer} 반려: {patch.reviewNote}
          </Note>
        </div>
      )}
      {error && (
        <div style={{ marginBottom: 14 }}>
          <Note tone="crit">{error}</Note>
        </div>
      )}
      <div className="grid">
        <Module span="c7">
          <div className="form">
            <Field label="제목">
              <input maxLength={120} value={title} placeholder="예: 훈련 보상을 늘려 첫 해금 앞당기기" onChange={(e) => setTitle(e.target.value)} />
            </Field>
            <Field label="왜 바꾸나요">
              <textarea maxLength={2000} value={note} onChange={(e) => setNote(e.target.value)} />
            </Field>
          </div>
        </Module>
        <Module span="c5" title={`바꾼 값 ${changed.length}개`}>
          {changed.length ? (
            <ul style={{ display: 'grid', gap: 8 }}>
              {changed.map((v) => (
                <li key={v.spec.target} className="row" style={{ justifyContent: 'space-between' }}>
                  <button className="linkish" onClick={() => setGroup(v.spec.group)}>
                    {v.spec.label}
                  </button>
                  <span className="change">
                    <s>{v.value}</s>
                    <span>{changes[v.spec.target]}</span>
                  </span>
                </li>
              ))}
            </ul>
          ) : (
            <p className="muted">아래에서 값을 고치면 여기에 모입니다.</p>
          )}
          {wrong.length > 0 && <p className="down small" style={{ marginTop: 10 }}>고쳐야 할 값이 {wrong.length}개 있습니다.</p>}
        </Module>
        <Module span="c12" flush>
          <div style={{ padding: '2px 16px 0' }}>
            <Tabs value={group} options={groups.map((g) => [g, g + (changed.some((v) => v.spec.group === g) ? ' •' : '')])} onChange={setGroup} />
          </div>
          {values
            .filter((v) => v.spec.group === group)
            .map((v) => (
              <Knob key={v.spec.target} value={v} draft={draft[v.spec.target]} onChange={(text) => setDraft((d) => {
                const next = { ...d }
                if (text === undefined) delete next[v.spec.target]
                else next[v.spec.target] = text
                return next
              })} />
            ))}
        </Module>
      </div>
      <div className="page-head" style={{ marginTop: 26 }}>
        <div>
          <h1 style={{ fontSize: 18 }}>시뮬레이션</h1>
          <p>가상 플레이어 400명이 지금 수치와 패치를 각각 처음부터 플레이합니다.</p>
        </div>
        <div className="tools">
          <Segmented label="플레이 시간" value={hours} options={[[4, '4시간'], [8, '8시간'], [12, '12시간']]} onChange={setHours} />
          <button className="btn main" disabled={!ready || sim.progress !== null} onClick={() => sim.run(400, hours)}>
            <FlaskConical /> {sim.progress === null ? '돌려 보기' : `${Math.round(sim.progress * 100)}%`}
          </button>
        </div>
      </div>
      {sim.progress !== null && (
        <div className="bar" role="progressbar" aria-valuenow={Math.round(sim.progress * 100)} style={{ marginBottom: 14 }}>
          <i style={{ width: sim.progress * 100 + '%' }} />
        </div>
      )}
      {sim.error && <Note tone="crit">{sim.error}</Note>}
      {sim.stale && (
        <div style={{ marginBottom: 14 }}>
          <Note tone="warn">시뮬레이션 뒤에 값을 바꿨습니다. 아래 결과는 이전 값 기준이니 다시 돌려 주세요.</Note>
        </div>
      )}
      {sim.result ? <ForecastView forecast={sim.result} /> : sim.progress === null && !sim.error && <Note>값을 바꾸고 돌려 보면 첫 해금 시간, 잔액 흐름, 손해 보는 플레이어 비율이 나옵니다. 검토를 요청하려면 이 결과가 필요합니다.</Note>}
    </Page>
  )
}

function Knob({ value: v, draft, onChange }: { value: BalanceValue; draft?: string; onChange: (text?: string) => void }) {
  const { spec } = v
  const now = v.value.split(',')
  const parts = (draft ?? v.value).split(',')
  const changed = draft !== undefined && !sameValue(draft, v.value)
  const problem = changed ? problemOf(spec, draft) : null
  const free = spec.size === 0
  return (
    <div className={'knob' + (changed ? ' changed' : '')}>
      <div>
        {spec.label}
        <p className="small muted">{spec.lock ?? `${spec.unit} · ${spec.min.toLocaleString()} ~ ${spec.max.toLocaleString()}`}</p>
      </div>
      <div className="cells">
        {free ? (
          <input style={{ width: 260 }} className="mono" aria-label={spec.label} value={draft ?? v.value} onChange={(e) => onChange(e.target.value.replace(/\s/g, ''))} />
        ) : (
          parts.map((p, i) => (
            <label key={i} className={changed && Number(p) !== Number(now[i]) ? 'diff' : undefined}>
              {spec.labels[i] && <span>{spec.labels[i]}</span>}
              <input
                inputMode="decimal"
                aria-label={[spec.label, spec.labels[i]].filter(Boolean).join(' ')}
                disabled={!!spec.lock}
                value={p}
                onChange={(e) => onChange(parts.map((x, j) => (j === i ? e.target.value.replace(/[^\d.]/g, '') : x)).join(','))}
              />
            </label>
          ))
        )}
      </div>
      <div style={{ textAlign: 'right' }}>
        {changed && (
          <button className="btn quiet tiny" onClick={() => onChange(undefined)}>
            <RotateCcw /> 되돌리기
          </button>
        )}
      </div>
      {problem && <p className="bad">{problem}</p>}
    </div>
  )
}

function Steps({ patch }: { patch?: Patch }) {
  const order = ['초안', '검토', '적용 대기', '적용']
  const at = !patch || patch.status === 'DRAFT' || patch.status === 'REJECTED' ? 0 : patch.status === 'REVIEW' ? 1 : patch.status === 'SCHEDULED' ? 2 : patch.status === 'APPLIED' || patch.status === 'ROLLED_BACK' ? 3 : -1
  if (at < 0) return null
  return (
    <ol className="steps" style={{ marginBottom: 16 }}>
      {order.map((s, i) => (
        <li key={s} className={i === at ? 'now' : i < at ? 'done' : undefined} aria-current={i === at ? 'step' : undefined}>
          <i className="led" />
          {s}
        </li>
      ))}
    </ol>
  )
}

// ---- a patch someone has already handed in ----

function Review({ patch: p, values }: { patch: Patch; values: BalanceValue[] }) {
  const navigate = useNavigate()
  const session = useSession()
  const canOperate = useCan('OPERATOR')
  const [open, setOpen] = useState<'approve' | 'reject' | 'cancel' | 'rollback' | null>(null)
  const forecast = useMemo(() => {
    try {
      const f = JSON.parse(p.forecast ?? 'null') as Forecast | null
      return f?.version === 1 ? f : null
    } catch {
      return null
    }
  }, [p])
  const solo = p.authorId === session.adminId
  const mayApprove = canOperate && p.status === 'REVIEW' && (!solo || session.role === 'ADMIN')
  const specOf = new Map(values.map((v) => [v.spec.target, v]))
  const moved = p.status === 'REVIEW' || p.status === 'SCHEDULED' ? p.changes.filter((c) => specOf.get(c.target) && !sameValue(specOf.get(c.target)!.value, c.oldValue)) : []
  const act = async (path: string, body?: unknown) => {
    const next = await post<Patch>(`/ops/patches/${p.id}/${path}`, body)
    await Promise.all(['patches', 'balance'].map((key) => queryClient.invalidateQueries({ queryKey: [key] })))
    return next
  }
  return (
    <Page
      title={
        <span className="row">
          {p.title} <Tag tone={PATCH_TONE[p.status]}>{patchStatus(p.status)}</Tag>
        </span>
      }
      about={p.note}
      tools={
        canOperate && (
          <>
            {['DRAFT', 'REVIEW', 'REJECTED', 'SCHEDULED', 'FAILED'].includes(p.status) && (
              <button className="btn" onClick={() => setOpen('cancel')}>
                취소
              </button>
            )}
            {p.status === 'REVIEW' && (
              <button className="btn danger" onClick={() => setOpen('reject')}>
                반려
              </button>
            )}
            {mayApprove && (
              <button className="btn main" onClick={() => setOpen('approve')}>
                승인
              </button>
            )}
            {p.status === 'APPLIED' && (
              <button className="btn danger" onClick={() => setOpen('rollback')}>
                <RotateCcw /> 롤백
              </button>
            )}
          </>
        )
      }
    >
      <Steps patch={p} />
      <div style={{ display: 'grid', gap: 10, marginBottom: 14 }}>
        {p.failure && <Note tone="crit">적용하지 못했습니다: {p.failure}</Note>}
        {moved.length > 0 && <Note tone="warn">초안을 쓴 뒤에 다른 패치가 {moved.map((c) => specOf.get(c.target)!.spec.label).join(', ')} 값을 바꿨습니다. 이대로는 적용되지 않으니 취소하고 새로 쓰세요.</Note>}
        {p.status === 'REVIEW' && solo && session.role !== 'ADMIN' && <Note>내가 쓴 패치입니다. 다른 운영자가 승인해야 적용됩니다.</Note>}
        {p.rollbackOf && <Note>#{p.rollbackOf} 패치를 되돌린 기록입니다.</Note>}
      </div>
      <div className="grid">
        <Module span="c8" title="바꾸는 값" flush>
          <Table
            rows={p.changes}
            rowKey={(c) => c.target}
            columns={[
              { head: '이름', cell: (c) => <>{specOf.get(c.target)?.spec.label ?? c.target}<p className="small muted">{specOf.get(c.target)?.spec.group}</p></> },
              { head: '전', cell: (c) => (specOf.get(c.target) ? <Readable value={specOf.get(c.target)!} text={c.oldValue} /> : c.oldValue) },
              { head: '', cell: () => <ArrowRight size={14} aria-label="다음 값으로" /> },
              { head: '후', cell: (c) => <b>{specOf.get(c.target) ? <Readable value={specOf.get(c.target)!} text={c.newValue} /> : c.newValue}</b> },
            ]}
          />
        </Module>
        <Module span="c4" title="기록">
          <dl className="defs">
            <dt>쓴 사람</dt>
            <dd>
              {p.author} · {dateTime(p.createdAt)}
            </dd>
            <dt>검토</dt>
            <dd>{p.reviewer ? `${p.reviewer} · ${dateTime(p.reviewedAt)}` : '아직'}</dd>
            {p.reviewNote && (
              <>
                <dt>검토 의견</dt>
                <dd>{p.reviewNote}</dd>
              </>
            )}
            <dt>적용</dt>
            <dd>{p.appliedAt ? dateTime(p.appliedAt) : p.applyAt ? `${dateTime(p.applyAt)} 예정` : '—'}</dd>
          </dl>
        </Module>
      </div>
      {p.appliedAt && <ImpactView id={p.id} />}
      {forecast && (
        <>
          <h2 style={{ fontSize: 18, margin: '26px 0 12px' }}>검토를 요청할 때의 시뮬레이션</h2>
          <ForecastView forecast={forecast} />
        </>
      )}
      {open === 'approve' && <ApproveDialog solo={solo} onClose={() => setOpen(null)} run={(body) => act('approve', body)} />}
      {(open === 'reject' || open === 'rollback') && (
        <ReasonDialog
          title={open === 'reject' ? '패치 반려' : '패치 롤백'}
          action={open === 'reject' ? '반려' : '바로 롤백'}
          about={open === 'reject' ? '쓴 사람이 의견을 보고 고쳐서 다시 요청할 수 있습니다.' : '모든 값을 이 패치 전으로 바로 되돌립니다. 이미 시작한 제작과 훈련은 시작할 때의 값으로 끝납니다.'}
          onClose={() => setOpen(null)}
          run={async (reason) => {
            const next = await act(open, { reason })
            toast(open === 'reject' ? '반려했습니다.' : '롤백했습니다.')
            if (open === 'rollback') void navigate('/balance/' + next.id)
          }}
        />
      )}
      {open === 'cancel' && (
        <ActionDialog title="패치 취소" action="패치 취소" danger onClose={() => setOpen(null)} run={() => act('cancel')}>
          <p>「{p.title}」을 적용하지 않습니다. 기록은 남습니다.</p>
        </ActionDialog>
      )}
    </Page>
  )
}

function ApproveDialog({ solo, run, onClose }: { solo: boolean; run: (body: unknown) => Promise<Patch>; onClose: () => void }) {
  const [note, setNote] = useState('')
  const [at, setAt] = useState('')
  return (
    <ActionDialog
      title="패치 승인"
      action={at ? '승인하고 예약' : '승인하고 바로 적용'}
      onClose={onClose}
      run={async () => {
        const next = await run({ note, applyAt: toInstant(at) })
        toast(next.status === 'APPLIED' ? '모든 유저에게 적용했습니다.' : next.status === 'FAILED' ? '적용하지 못했습니다.' : '예약했습니다.', next.status === 'FAILED' ? 'crit' : 'good')
      }}
    >
      {solo && <Note tone="warn">내가 쓴 패치를 혼자 승인합니다. 감사 로그에 단독 승인으로 남으니 이유를 적어 주세요.</Note>}
      <Field label={solo ? '단독 승인 이유 (5자 이상)' : '검토 의견'}>
        <input maxLength={500} required={solo} minLength={solo ? 5 : undefined} value={note} onChange={(e) => setNote(e.target.value)} />
      </Field>
      <Field label="적용 시각" hint="비워 두면 바로 적용합니다.">
        <input type="datetime-local" value={at} onChange={(e) => setAt(e.target.value)} />
      </Field>
    </ActionDialog>
  )
}

function ReasonDialog({ title, action, about, run, onClose }: { title: string; action: string; about: string; run: (reason: string) => Promise<unknown>; onClose: () => void }) {
  const [reason, setReason] = useState('')
  return (
    <ActionDialog title={title} action={action} danger onClose={onClose} run={() => run(reason)}>
      <p>{about}</p>
      <Field label="이유">
        <input required maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} />
      </Field>
    </ActionDialog>
  )
}

const IMPACT: [keyof Impact['before'], string, (v: number) => string][] = [
  ['activeAgencies', '활동한 기획사', num],
  ['releases', '발매', num],
  ['averageScore', '평균 평점', dec],
  ['averageRevenue', '평균 매출', num],
  ['unlocks', '곡 해금', num],
  ['issued', '발행한 재화', num],
  ['spent', '소모한 재화', num],
  ['trainings', '훈련', num],
  ['gigs', '일감', num],
]

function ImpactView({ id }: { id: number }) {
  const [hours, setHours] = useState(24)
  const impact = useQuery({ queryKey: ['patches', id, 'impact', hours], queryFn: () => get<Impact>(`/ops/patches/${id}/impact?hours=${hours}`), refetchInterval: 60_000 })
  return (
    <div style={{ marginTop: 14 }}>
      <Module title="적용 전후 실제 게임" about="같은 길이의 시간을 비교합니다" flush tools={<Segmented label="비교 기간" value={hours} options={[[6, '6시간'], [24, '하루'], [168, '일주일']]} onChange={setHours} />}>
        <Load query={impact}>
          {(x) => x.hours < 0.1 ? (
            <div className="empty">방금 적용했습니다. 기록이 5분 넘게 쌓이면 여기서 적용 전과 비교합니다.</div>
          ) : (
            <>
              <p className="small soft" style={{ padding: '0 16px 8px' }}>
                적용한 뒤 {dec(x.hours)}시간과 적용하기 전 {dec(x.hours)}시간입니다.{x.hours < 1 && ' 아직 짧아서 우연의 영향이 큽니다.'}
              </p>
              <Table
                rows={IMPACT}
                rowKey={([k]) => k}
                columns={[
                  { head: '지표', cell: ([, name]) => name },
                  { head: '적용 전', num: true, cell: ([k, , f]) => f(x.before[k]) },
                  { head: '적용 후', num: true, cell: ([k, , f]) => f(x.after[k]) },
                  { head: '변화', num: true, cell: ([k]) => (x.before[k] ? (x.after[k] >= x.before[k] ? '+' : '') + dec((100 * (x.after[k] - x.before[k])) / x.before[k]) + '%' : '—') },
                ]}
              />
            </>
          )}
        </Load>
      </Module>
    </div>
  )
}
