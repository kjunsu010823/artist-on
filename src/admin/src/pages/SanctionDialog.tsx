import { useState } from 'react'
import { post } from '../lib/api'
import { evidence, sanctionKind } from '../lib/format'
import { queryClient } from '../lib/query'
import type { AccountStatus, RiskCase } from '../lib/types'
import { ActionDialog, Field, Note, toast } from '../ui/kit'

const EFFECT: Record<string, string> = {
  WARNING: '기록만 남고 게임은 계속할 수 있습니다.',
  SUSPEND: '정한 날짜까지 로그인할 수 없고, 이미 접속한 화면도 다음 요청부터 막힙니다.',
  BAN: '해제할 때까지 로그인할 수 없고, 이미 접속한 화면도 다음 요청부터 막힙니다.',
  LIFT: '정지를 풀고 바로 로그인할 수 있게 합니다.',
}

/** Sanctions one player. Opened from a risk case it also closes that case. */
export default function SanctionDialog({ userId, name, status, risk, onClose }: { userId: number; name?: string; status: AccountStatus; risk?: RiskCase; onClose: () => void }) {
  // A risk case is closed as sanctioned, so lifting a ban is not offered from there.
  const kinds = ['WARNING', 'SUSPEND', 'BAN', ...(status === 'ACTIVE' || risk ? [] : ['LIFT'])]
  const [kind, setKind] = useState(status === 'ACTIVE' ? 'SUSPEND' : risk ? 'BAN' : 'LIFT')
  const [days, setDays] = useState('7')
  const [why, setWhy] = useState(risk ? `${risk.label} (${evidence(risk.evidence).map(([name, value]) => name + ' ' + value).join(', ')})`.slice(0, 500) : '')
  return (
    <ActionDialog
      title={`${name ?? '유저 ' + userId} 제재`}
      action={kind === 'LIFT' ? '정지 해제' : sanctionKind(kind)}
      danger={kind !== 'LIFT'}
      onClose={onClose}
      run={async () => {
        await post(`/users/${userId}/sanctions`, { kind, reason: why, days: kind === 'SUSPEND' ? Number(days) : undefined })
        if (risk) await post(`/ops/risks/${risk.id}/close`, { sanctioned: true, note: `${sanctionKind(kind)}: ${why}`.slice(0, 500) })
        await Promise.all(['user', 'dossier', 'search', 'risks'].map((key) => queryClient.invalidateQueries({ queryKey: [key] })))
        toast(`${name ?? '유저 ' + userId}: ${sanctionKind(kind)} 처리했습니다.`)
      }}
    >
      <div className="row">
        {kinds.map((k) => (
          <label className="check" key={k}>
            <input type="radio" name="kind" checked={kind === k} onChange={() => setKind(k)} /> {sanctionKind(k)}
          </label>
        ))}
      </div>
      <Note tone={kind === 'BAN' ? 'warn' : 'plain'}>{EFFECT[kind]}</Note>
      {kind === 'SUSPEND' && (
        <Field label="정지 기간 (일)">
          <input type="number" min={1} max={3650} required value={days} onChange={(e) => setDays(e.target.value)} />
        </Field>
      )}
      <Field label="사유" hint="감사 로그와 제재 이력에 남습니다.">
        <textarea maxLength={500} required value={why} onChange={(e) => setWhy(e.target.value)} />
      </Field>
    </ActionDialog>
  )
}
