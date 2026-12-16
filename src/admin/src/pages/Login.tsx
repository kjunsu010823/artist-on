import { useState } from 'react'
import { messageOf, post } from '../lib/api'
import type { Session } from '../lib/types'
import { Field, Note } from '../ui/kit'

const LADDER = [0.5, 0.75, 0.6, 0.95, 0.7, 1, 0.8, 0.55, 0.85, 0.65, 0.9, 0.6, 0.75, 0.5]

export default function Login({ onLogin }: { onLogin: (s: Session) => void }) {
  const [loginId, setLoginId] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  return (
    <div className="login">
      <form
        className="module"
        onSubmit={async (e) => {
          e.preventDefault()
          setBusy(true)
          setError('')
          try {
            onLogin(await post<Session>('/auth/login', { loginId: loginId.trim(), password }))
          } catch (err) {
            setError(messageOf(err))
            setBusy(false)
          }
        }}
      >
        <div className="ladder" aria-hidden>
          {LADDER.map((h, i) => (
            <i key={i} style={{ height: h * 100 + '%', animationDelay: -i * 0.23 + 's', animationDuration: 0.9 + (i % 4) * 0.22 + 's' }} />
          ))}
        </div>
        <div>
          <h1 style={{ fontSize: 20 }}>음악 타이쿤 운영 콘솔</h1>
          <p className="soft">운영자 계정으로 로그인하세요.</p>
        </div>
        <div className="form">
          <Field label="아이디">
            <input value={loginId} onChange={(e) => setLoginId(e.target.value)} autoComplete="username" autoFocus required />
          </Field>
          <Field label="비밀번호">
            <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} autoComplete="current-password" required />
          </Field>
          {error && <Note tone="crit">{error}</Note>}
          <button className="btn main" disabled={busy}>
            {busy ? '확인 중…' : '로그인'}
          </button>
        </div>
      </form>
    </div>
  )
}
