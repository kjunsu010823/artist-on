import { useEffect, useState, type FormEvent } from 'react'
import { api, ApiError, fmt, label, type Operator, type Role } from '../api'

const ROLES: Role[] = ['VIEWER', 'OPERATOR', 'ADMIN']

export default function Operators({ self }: { self: number }) {
  const [list, setList] = useState<Operator[]>([])
  const [loginId, setLoginId] = useState('')
  const [password, setPassword] = useState('')
  const [role, setRole] = useState<Role>('VIEWER')
  const [note, setNote] = useState('')

  const load = () => api.operators().then(setList, (err) => setNote(message(err)))
  useEffect(() => {
    void load()
  }, [])

  async function create(e: FormEvent) {
    e.preventDefault()
    try {
      await api.createOperator(loginId, password, role)
      setNote(`${loginId} 계정을 만들었습니다.`)
      setLoginId('')
      setPassword('')
      void load()
    } catch (err) {
      setNote(message(err))
    }
  }

  async function change(op: Operator, next: Role) {
    try {
      await api.changeRole(op.id, next)
      void load()
    } catch (err) {
      setNote(message(err))
    }
  }

  return (
    <div>
      <form className="row" onSubmit={create}>
        <input placeholder="아이디 (소문자 · 숫자 4~50자)" value={loginId} onChange={(e) => setLoginId(e.target.value)} />
        <input
          type="password"
          placeholder="비밀번호 (10자 이상)"
          value={password}
          onChange={(e) => setPassword(e.target.value)}
        />
        <select value={role} onChange={(e) => setRole(e.target.value as Role)}>
          {ROLES.map((r) => (
            <option key={r} value={r}>
              {label.role[r]}
            </option>
          ))}
        </select>
        <button className="primary">운영자 추가</button>
      </form>
      {note && <p className="note">{note}</p>}
      <table>
        <thead>
          <tr>
            <th>아이디</th>
            <th>역할</th>
            <th>마지막 로그인</th>
            <th>만든 날</th>
          </tr>
        </thead>
        <tbody>
          {list.map((op) => (
            <tr key={op.id}>
              <td>{op.loginId}</td>
              <td>
                <select value={op.role} disabled={op.id === self} onChange={(e) => void change(op, e.target.value as Role)}>
                  {ROLES.map((r) => (
                    <option key={r} value={r}>
                      {label.role[r]}
                    </option>
                  ))}
                </select>
              </td>
              <td>{fmt.time(op.lastLoginAt)}</td>
              <td>{fmt.time(op.createdAt)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

function message(err: unknown) {
  return err instanceof ApiError ? err.message : '서버에 연결할 수 없습니다.'
}
