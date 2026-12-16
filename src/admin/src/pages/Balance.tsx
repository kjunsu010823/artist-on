import { useQuery } from '@tanstack/react-query'
import { Plus } from 'lucide-react'
import { useNavigate } from 'react-router'
import { get } from '../lib/api'
import { dateTime, num, patchStatus } from '../lib/format'
import type { BalanceValue, Patch, PatchStatus } from '../lib/types'
import { Steps } from '../ui/gauges'
import { Load, Module, Page, Stat, Stats, Table, Tag, useCan, type Tone } from '../ui/kit'

export const PATCH_TONE: Record<PatchStatus, Tone> = {
  DRAFT: 'plain',
  REVIEW: 'warn',
  REJECTED: 'crit',
  SCHEDULED: 'lit',
  APPLIED: 'good',
  ROLLED_BACK: 'plain',
  FAILED: 'crit',
  CANCELLED: 'plain',
}

export default function Balance() {
  const navigate = useNavigate()
  const canOperate = useCan('OPERATOR')
  const patches = useQuery({ queryKey: ['patches'], queryFn: () => get<Patch[]>('/ops/patches') })
  const values = useQuery({ queryKey: ['balance'], queryFn: () => get<BalanceValue[]>('/ops/balance') })
  return (
    <Page
      title="밸런스 패치"
      about="게임 수치를 앱 업데이트 없이 바꿉니다. 초안을 쓰고, 가상 플레이어로 시험하고, 승인을 받아 적용합니다."
      tools={
        canOperate && (
          <button className="btn main" onClick={() => void navigate('/balance/new')}>
            <Plus /> 패치 쓰기
          </button>
        )
      }
    >
      {patches.data && <Pipeline rows={patches.data} />}
      <div className="grid">
        <Module title="패치" flush>
          <Load query={patches}>
            {(rows) => (
              <Table<Patch>
                rows={rows}
                rowKey={(p) => p.id}
                empty="아직 쓴 패치가 없습니다."
                onPick={(p) => void navigate('/balance/' + p.id)}
                columns={[
                  { head: '번호', cell: (p) => <span className="mono">#{p.id}</span> },
                  { head: '상태', cell: (p) => <Tag tone={PATCH_TONE[p.status]}>{patchStatus(p.status)}</Tag> },
                  { head: '제목', cell: (p) => p.title },
                  { head: '바꾸는 값', cell: (p) => <span className="soft">{p.changes.length}개</span> },
                  { head: '쓴 사람', cell: (p) => p.author },
                  { head: '검토', cell: (p) => p.reviewer ?? '—' },
                  { head: '적용', num: true, cell: (p) => (p.appliedAt ? dateTime(p.appliedAt) : p.applyAt ? dateTime(p.applyAt) + ' 예정' : '—') },
                ]}
              />
            )}
          </Load>
        </Module>
        <Module title="지금 게임에 적용된 값" flush>
          <Load query={values}>
            {(rows) => (
              <Table<BalanceValue>
                tall
                rows={rows}
                rowKey={(v) => v.spec.target}
                columns={[
                  { head: '묶음', cell: (v) => v.spec.group },
                  { head: '이름', cell: (v) => v.spec.label },
                  { head: '단계별 모양', width: 110, cell: (v) => v.value.includes(',') && <Steps values={v.value.split(',').map(Number)} /> },
                  { head: '값', cell: (v) => <Readable value={v} /> },
                  { head: '단위', cell: (v) => v.spec.unit },
                  { head: '범위', num: true, cell: (v) => (v.spec.lock ? <span title={v.spec.lock}>잠김</span> : `${v.spec.min.toLocaleString()} ~ ${v.spec.max.toLocaleString()}`) },
                ]}
              />
            )}
          </Load>
        </Module>
      </div>
    </Page>
  )
}

/** The way every patch goes, with how many stand at each step now. */
function Pipeline({ rows }: { rows: Patch[] }) {
  const count = (...s: PatchStatus[]) => rows.filter((p) => s.includes(p.status)).length
  const last = rows.filter((p) => p.appliedAt).sort((a, b) => b.appliedAt!.localeCompare(a.appliedAt!))[0]
  const waiting = count('REVIEW')
  return (
    <Stats>
      <Stat label="① 초안" value={num(count('DRAFT', 'REJECTED'))} unit="건" note={count('REJECTED') ? `반려되어 고치는 중 ${count('REJECTED')}건` : '쓰는 중'} />
      <Stat label="② 검토" value={num(waiting)} unit="건" note={waiting ? '다른 운영자의 승인이 필요합니다' : '기다리는 패치 없음'} />
      <Stat label="③ 적용 대기" value={num(count('SCHEDULED'))} unit="건" note="정한 시각에 적용" />
      <Stat label="④ 적용됨" value={num(count('APPLIED'))} unit="건" note={last ? `마지막 ${dateTime(last.appliedAt)}` : '아직 없음'} />
      <Stat label="되돌림" value={num(count('ROLLED_BACK'))} unit="건" note={`실패 ${count('FAILED')} · 취소 ${count('CANCELLED')}`} />
    </Stats>
  )
}

export function Readable({ value, text = value.value }: { value: BalanceValue; text?: string }) {
  const parts = text.split(',')
  if (parts.length === 1) return <span className="mono">{Number(text).toLocaleString()}</span>
  return (
    <span className="mono">
      {parts.map((p, i) => (
        <span key={i} style={{ marginRight: 12, whiteSpace: 'nowrap' }}>
          <span className="small muted">{value.spec.labels[i]}</span> {Number(p).toLocaleString()}
        </span>
      ))}
    </span>
  )
}
