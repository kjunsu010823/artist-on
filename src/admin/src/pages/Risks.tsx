import { useQuery } from '@tanstack/react-query'
import { useMemo, useState } from 'react'
import { Link } from 'react-router'
import SanctionDialog from './SanctionDialog'
import { StatusTag } from './Users'
import { get, post } from '../lib/api'
import { ago, dateTime, evidence, num } from '../lib/format'
import { queryClient } from '../lib/query'
import type { FoundPlayer, RiskCase } from '../lib/types'
import { Figure, ranking } from '../ui/charts'
import { Score } from '../ui/gauges'
import { ActionDialog, Field, Load, Module, Page, Segmented, Stat, Stats, Table, toast, useCan } from '../ui/kit'

export default function Risks() {
  const [status, setStatus] = useState('OPEN')
  const open = useQuery({ queryKey: ['risks', 'OPEN'], queryFn: () => get<RiskCase[]>('/ops/risks?status=OPEN') })
  const closed = useQuery({ queryKey: ['risks', 'CLOSED'], queryFn: () => get<RiskCase[]>('/ops/risks?status=CLOSED') })
  const risks = status === 'OPEN' ? open : closed
  const blocked = useQuery({
    queryKey: ['search', 'blocked'],
    queryFn: async () => {
      const [banned, suspended] = await Promise.all(['BANNED', 'SUSPENDED'].map((s) => get<{ rows: FoundPlayer[] }>('/ops/search?sort=login&status=' + s)))
      return [...banned!.rows, ...suspended!.rows]
    },
  })
  return (
    <Page
      title="제재 센터"
      about="규칙으로 찾은 이상 행위입니다. 자동으로 제재하지 않고, 근거를 보고 운영자가 결정합니다."
      tools={<Segmented label="상태" value={status} options={[['OPEN', '검토 대기'], ['CLOSED', '처리함']]} onChange={setStatus} />}
    >
      {open.data && closed.data && <Summary open={open.data} closed={closed.data} blocked={blocked.data?.length} />}
      <div className="grid">
        <Module span="c7" title={status === 'OPEN' ? '검토할 유저' : '처리한 건'} flush>
          <Load query={risks}>{(rows) => (rows.length ? rows.map((r) => <RiskRow key={r.id} risk={r} />) : <div className="empty">{status === 'OPEN' ? '검토할 건이 없습니다.' : '처리한 건이 없습니다.'}</div>)}</Load>
        </Module>
        <div className="c5 stack">
          <Kinds rows={risks.data ?? []} />
          <Module title="지금 막힌 계정" flush>
            <Load query={blocked}>
              {(rows) => (
                <Table
                  tall
                  rows={rows}
                  rowKey={(u) => u.userId}
                  empty="정지한 계정이 없습니다."
                  columns={[
                    { head: '유저', cell: (u) => <Link to={'/users/' + u.userId}>{u.agencyName ?? '유저 ' + u.userId}</Link> },
                    { head: '상태', cell: (u) => <StatusTag status={u.status} /> },
                    { head: '마지막 로그인', num: true, cell: (u) => ago(u.lastLoginAt) },
                  ]}
                />
              )}
            </Load>
          </Module>
        </div>
      </div>
    </Page>
  )
}

function Summary({ open, closed, blocked }: { open: RiskCase[]; closed: RiskCase[]; blocked?: number }) {
  const serious = open.filter((r) => r.score >= 80).length
  const punished = closed.filter((r) => r.status === 'SANCTIONED').length
  return (
    <Stats>
      <Stat label="검토 대기" value={num(open.length)} unit="건" note={`유저 ${num(new Set(open.map((r) => r.userId)).size)}명`} />
      <Stat label="위험도 80 이상" value={<span className={serious ? 'down' : undefined}>{num(serious)}</span>} unit="건" note="먼저 볼 것" />
      <Stat label="처리한 건" value={num(closed.length)} unit="건" note={`제재 ${num(punished)} · 문제없음 ${num(closed.length - punished)}`} />
      <Stat label="지금 막힌 계정" value={num(blocked)} unit="명" />
    </Stats>
  )
}

function Kinds({ rows }: { rows: RiskCase[] }) {
  const kinds = useMemo(() => {
    const counts = new Map<string, number>()
    rows.forEach((r) => counts.set(r.label, (counts.get(r.label) ?? 0) + 1))
    return [...counts].sort((a, b) => b[1] - a[1])
  }, [rows])
  return (
    <Figure
      title="무엇이 걸렸나"
      about="규칙별 건수"
      height={Math.max(90, kinds.length * 30 + 12)}
      empty={!kinds.length && '걸린 규칙이 없습니다.'}
      option={useMemo(() => ranking(kinds.map((k) => k[0]), kinds.map((k) => k[1])), [kinds])}
      table={() => ({ heads: ['규칙', '건수'], rows: kinds })}
    />
  )
}

function Evidence({ text }: { text: string }) {
  return (
    <dl className="evidence">
      {evidence(text).map(([name, value]) => (
        <div key={name}>
          <dt>{name}</dt>
          <dd>{value}</dd>
        </div>
      ))}
    </dl>
  )
}

export function RiskRow({ risk: r, hideUser }: { risk: RiskCase; hideUser?: boolean }) {
  const canOperate = useCan('OPERATOR')
  const [open, setOpen] = useState<'sanction' | 'dismiss' | null>(null)
  const [note, setNote] = useState('')
  return (
    <article className="risk">
      <Score value={r.score} tone={r.score >= 80 ? 'crit' : r.score >= 50 ? 'warn' : 'plain'} />
      <div className="what">
        <div className="row">
          <b>{r.label}</b>
          {!hideUser && (
            <>
              <Link to={'/users/' + r.userId}>{r.agency ?? '유저 ' + r.userId}</Link>
              {r.accountStatus !== 'ACTIVE' && <StatusTag status={r.accountStatus} />}
            </>
          )}
          <span className="small muted" style={{ marginLeft: 'auto' }}>
            {num(r.hits)}번 감지 · 마지막 {ago(r.lastSeenAt)}
          </span>
        </div>
        <Evidence text={r.evidence} />
        <p className="small muted">{r.normal}.</p>
        {r.status === 'OPEN' ? (
          canOperate && (
            <div className="row">
              <button className="btn danger tiny" onClick={() => setOpen('sanction')}>
                제재
              </button>
              <button className="btn tiny" onClick={() => setOpen('dismiss')}>
                문제없음
              </button>
            </div>
          )
        ) : (
          <p className="small soft">
            {r.status === 'SANCTIONED' ? '제재함' : '문제없음'} · {r.closedBy} · {dateTime(r.closedAt)} · {r.closeNote}
          </p>
        )}
      </div>
      {open === 'sanction' && <SanctionDialog userId={r.userId} name={r.agency} status={r.accountStatus} risk={r} onClose={() => setOpen(null)} />}
      {open === 'dismiss' && (
        <ActionDialog
          title="문제없음으로 닫기"
          action="닫기로 결정"
          onClose={() => setOpen(null)}
          run={async () => {
            await post(`/ops/risks/${r.id}/close`, { sanctioned: false, note })
            await Promise.all(['risks', 'dossier'].map((key) => queryClient.invalidateQueries({ queryKey: [key] })))
            toast('문제없음으로 닫았습니다.')
          }}
        >
          <Field label="그렇게 판단한 이유">
            <input required maxLength={500} value={note} onChange={(e) => setNote(e.target.value)} />
          </Field>
        </ActionDialog>
      )}
    </article>
  )
}
