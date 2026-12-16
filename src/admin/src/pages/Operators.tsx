import { useQuery } from '@tanstack/react-query'
import { Plus } from 'lucide-react'
import { useState } from 'react'
import { get, messageOf, post, put } from '../lib/api'
import { dateTime, roleName } from '../lib/format'
import { queryClient } from '../lib/query'
import type { Operator, Role } from '../lib/types'
import { ActionDialog, Field, Load, Module, Page, Table, Tag, toast, useSession } from '../ui/kit'

const ROLES: [Role, string][] = [
  ['VIEWER', '모든 화면을 볼 수 있고 아무것도 바꾸지 못합니다.'],
  ['OPERATOR', '지급, 제재, 우편, 점검, 밸런스 패치까지 할 수 있습니다.'],
  ['ADMIN', '운영자 계정을 관리하고 자기 패치를 혼자 승인할 수 있습니다.'],
]

export default function Operators() {
  const me = useSession()
  const [open, setOpen] = useState<'add' | null>(null)
  const admins = useQuery({ queryKey: ['admins'], queryFn: () => get<Operator[]>('/admins') })
  const change = async (path: string, body: unknown, done: string) => {
    try {
      await put(path, body)
      toast(done)
    } catch (e) {
      toast(messageOf(e), 'crit')
    }
    await queryClient.invalidateQueries({ queryKey: ['admins'] })
  }
  return (
    <Page
      title="운영자 계정"
      about="권한과 사용 여부는 바꾸는 즉시 적용됩니다. 쓰지 않는 계정은 지우지 않고 꺼서 기록을 남깁니다."
      tools={
        <button className="btn main" onClick={() => setOpen('add')}>
          <Plus /> 운영자 추가
        </button>
      }
    >
      <div className="grid">
        <Module span="c8" flush>
          <Load query={admins}>
            {(rows) => (
              <Table<Operator>
                rows={rows}
                rowKey={(a) => a.id}
                columns={[
                  { head: '아이디', cell: (a) => <>{a.loginId} {a.id === me.adminId && <span className="muted">(나)</span>}</> },
                  {
                    head: '권한',
                    cell: (a) => (
                      <select
                        style={{ width: 'auto', padding: '2px 8px' }}
                        aria-label={a.loginId + ' 권한'}
                        value={a.role}
                        disabled={a.id === me.adminId}
                        onChange={(e) => void change(`/admins/${a.id}/role`, { role: e.target.value }, `${a.loginId} 권한을 ${roleName(e.target.value)}(으)로 바꿨습니다.`)}
                      >
                        {ROLES.map(([r]) => (
                          <option key={r} value={r}>
                            {roleName(r)}
                          </option>
                        ))}
                      </select>
                    ),
                  },
                  { head: '상태', cell: (a) => (a.enabled ? <Tag tone="good">사용 중</Tag> : <Tag>꺼짐</Tag>) },
                  { head: '마지막 로그인', num: true, cell: (a) => dateTime(a.lastLoginAt) },
                  {
                    head: '',
                    cell: (a) =>
                      a.id !== me.adminId && (
                        <button className={'btn tiny' + (a.enabled ? ' danger' : '')} onClick={() => void change(`/admins/${a.id}/enabled`, { enabled: !a.enabled }, `${a.loginId} 계정을 ${a.enabled ? '껐습니다' : '켰습니다'}.`)}>
                          {a.enabled ? '끄기' : '켜기'}
                        </button>
                      ),
                  },
                ]}
              />
            )}
          </Load>
        </Module>
        <Module span="c4" title="권한">
          <dl style={{ display: 'grid', gap: 12 }}>
            {ROLES.map(([r, text]) => (
              <div key={r}>
                <dt>{roleName(r)}</dt>
                <dd className="soft small">{text}</dd>
              </div>
            ))}
          </dl>
        </Module>
      </div>
      {open === 'add' && <AddDialog onClose={() => setOpen(null)} />}
    </Page>
  )
}

function AddDialog({ onClose }: { onClose: () => void }) {
  const [loginId, setLoginId] = useState('')
  const [password, setPassword] = useState('')
  const [role, setRole] = useState<Role>('VIEWER')
  return (
    <ActionDialog
      title="운영자 추가"
      action="추가"
      onClose={onClose}
      run={async () => {
        await post('/admins', { loginId, password, role })
        await queryClient.invalidateQueries({ queryKey: ['admins'] })
        toast('운영자를 추가했습니다.')
      }}
    >
      <Field label="아이디" hint="영문 소문자, 숫자, 점, 밑줄, 붙임표 4자 이상">
        <input required pattern="[a-z0-9._\-]{4,50}" autoComplete="off" value={loginId} onChange={(e) => setLoginId(e.target.value)} />
      </Field>
      <Field label="처음 비밀번호" hint="10자 이상. 받은 사람이 로그인한 뒤 바꾸게 하세요.">
        <input type="password" required minLength={10} autoComplete="new-password" value={password} onChange={(e) => setPassword(e.target.value)} />
      </Field>
      <Field label="권한" hint={ROLES.find(([r]) => r === role)![1]}>
        <select value={role} onChange={(e) => setRole(e.target.value as Role)}>
          {ROLES.map(([r]) => (
            <option key={r} value={r}>
              {roleName(r)}
            </option>
          ))}
        </select>
      </Field>
    </ActionDialog>
  )
}
