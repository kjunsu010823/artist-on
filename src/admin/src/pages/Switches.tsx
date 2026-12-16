import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import LockDialog from './LockDialog'
import { get, put } from '../lib/api'
import { dateTime, toInstant } from '../lib/format'
import { queryClient } from '../lib/query'
import type { Control } from '../lib/types'
import { ActionDialog, Field, Load, Module, Note, Page, Table, Tag, toast, useCan } from '../ui/kit'

export default function Switches() {
  const canOperate = useCan('OPERATOR')
  const [locking, setLocking] = useState<Control['channels'][number] | null>(null)
  const [editing, setEditing] = useState<'on' | 'off' | null>(null)
  const control = useQuery({ queryKey: ['control'], queryFn: () => get<Control>('/ops/control'), refetchInterval: 30_000 })
  return (
    <Page title="점검·기능 스위치" about="문제가 커지기 전에 멈추는 곳입니다. 바꾸면 서버가 바로 따르고 감사 로그에 남습니다.">
      <Load query={control}>
        {(c) => (
          <div className="grid">
            <Module
              span="c5"
              title="점검 모드"
              lit={c.active}
              tools={c.active ? <Tag tone="crit">점검 중</Tag> : c.maintenance.enabled ? <Tag tone="warn">예약됨</Tag> : <Tag tone="good">운영 중</Tag>}
            >
              <div className="form">
                <p className="soft">점검하는 동안 모든 게임 요청을 거절하고 앱에 안내를 보여 줍니다. 이미 시작한 제작과 훈련은 서버에서 계속 끝나고, 운영 콘솔은 그대로 쓸 수 있습니다.</p>
                {c.maintenance.enabled && (
                  <dl className="defs">
                    <dt>시작</dt>
                    <dd>{c.maintenance.startsAt ? dateTime(c.maintenance.startsAt) : '바로'}</dd>
                    <dt>끝</dt>
                    <dd>{c.maintenance.endsAt ? dateTime(c.maintenance.endsAt) : '직접 풀 때까지'}</dd>
                    <dt>안내</dt>
                    <dd>{c.maintenance.message || '기본 안내'}</dd>
                    <dt>들어올 수 있는 유저</dt>
                    <dd className="mono">{c.maintenance.allowUserIds.join(', ') || '없음'}</dd>
                  </dl>
                )}
                {canOperate && (
                  <div className="row">
                    <button className={'btn' + (c.maintenance.enabled ? '' : ' danger')} onClick={() => setEditing('on')}>
                      {c.maintenance.enabled ? '내용 고치기' : '점검 시작·예약'}
                    </button>
                    {c.maintenance.enabled && (
                      <button className="btn main" onClick={() => setEditing('off')}>
                        점검 끝내기
                      </button>
                    )}
                  </div>
                )}
              </div>
            </Module>
            <Module span="c7" title="기능별 잠금" about="새로 시작하는 요청만 막습니다" flush>
              <Table
                rows={c.channels}
                rowKey={(x) => x.id}
                columns={[
                  { head: '채널', cell: (x) => x.label },
                  { head: '막는 것', cell: (x) => <span className="soft">{x.locks}</span> },
                  { head: '상태', cell: (x) => (x.locked ? <><Tag tone="crit">잠김</Tag> <span className="small muted">{x.message}</span></> : <Tag tone="good">열림</Tag>) },
                  {
                    head: '',
                    cell: (x) =>
                      canOperate && (
                        <button className={'btn tiny' + (x.locked ? '' : ' danger')} onClick={() => setLocking(x)}>
                          {x.locked ? '잠금 풀기' : '잠그기'}
                        </button>
                      ),
                  },
                ]}
              />
            </Module>
            {editing === 'on' && <MaintenanceDialog control={c} onClose={() => setEditing(null)} />}
            {editing === 'off' && (
              <ActionDialog
                title="점검 끝내기"
                action="게임 다시 열기"
                onClose={() => setEditing(null)}
                run={async () => {
                  queryClient.setQueryData(['control'], await put<Control>('/ops/control/maintenance', { enabled: false }))
                  toast('점검을 끝냈습니다.')
                }}
              >
                <p>모든 유저가 바로 다시 들어올 수 있습니다.</p>
              </ActionDialog>
            )}
          </div>
        )}
      </Load>
      {locking && <LockDialog channel={locking} onClose={() => setLocking(null)} />}
    </Page>
  )
}

/** "2026-12-16T09:30" in the browser's zone, the shape datetime-local wants. */
const local = (iso?: string) => {
  if (!iso) return ''
  const d = new Date(iso)
  return new Date(d.getTime() - d.getTimezoneOffset() * 60_000).toISOString().slice(0, 16)
}

function MaintenanceDialog({ control, onClose }: { control: Control; onClose: () => void }) {
  const m = control.maintenance
  const [startsAt, setStartsAt] = useState(local(m.startsAt))
  const [endsAt, setEndsAt] = useState(local(m.endsAt))
  const [message, setMessage] = useState(m.message)
  const [allow, setAllow] = useState(m.allowUserIds.join(', '))
  return (
    <ActionDialog
      title="점검 모드"
      action={startsAt ? '점검 예약' : '지금 점검 시작'}
      danger
      onClose={onClose}
      run={async () => {
        const body = { enabled: true, startsAt: toInstant(startsAt), endsAt: toInstant(endsAt), message, allowUserIds: allow.split(/[\s,]+/).filter((x) => /^\d+$/.test(x)).map(Number) }
        queryClient.setQueryData(['control'], await put<Control>('/ops/control/maintenance', body))
        toast(startsAt ? '점검을 예약했습니다.' : '점검을 시작했습니다.', 'warn')
      }}
    >
      {!startsAt && <Note tone="warn">시작 시각을 비우면 지금 접속한 유저도 바로 막힙니다.</Note>}
      <div className="two">
        <Field label="시작" hint="비워 두면 바로 시작">
          <input type="datetime-local" value={startsAt} onChange={(e) => setStartsAt(e.target.value)} />
        </Field>
        <Field label="끝" hint="비워 두면 직접 풀 때까지">
          <input type="datetime-local" value={endsAt} onChange={(e) => setEndsAt(e.target.value)} />
        </Field>
      </div>
      <Field label="유저에게 보일 안내">
        <input maxLength={200} value={message} placeholder="예: 서버를 점검하고 있습니다. 15시에 다시 열립니다." onChange={(e) => setMessage(e.target.value)} />
      </Field>
      <Field label="점검 중에도 들어올 유저 번호" hint="확인용 계정을 쉼표로 나눠 적습니다.">
        <input value={allow} onChange={(e) => setAllow(e.target.value)} />
      </Field>
    </ActionDialog>
  )
}
