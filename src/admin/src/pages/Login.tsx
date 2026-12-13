import { useState, type FormEvent } from 'react'
import { api, ApiError, type Session } from '../api'

export default function Login({ onLogin }: { onLogin: (session: Session) => void }) {
  const [loginId, setLoginId] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  async function submit(e: FormEvent) {
    e.preventDefault()
    setBusy(true)
    setError('')
    try {
      onLogin(await api.login(loginId, password))
    } catch (err) {
      setError(err instanceof ApiError ? err.message : '서버에 연결할 수 없습니다.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <form className="login" onSubmit={submit}>
      <h1>음악 타이쿤 운영자</h1>
      <label>
        아이디
        <input value={loginId} onChange={(e) => setLoginId(e.target.value)} autoComplete="username" required />
      </label>
      <label>
        비밀번호
        <input
          type="password"
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          autoComplete="current-password"
          required
        />
      </label>
      {error && <p className="error">{error}</p>}
      <button className="primary" disabled={busy}>
        {busy ? '확인 중…' : '로그인'}
      </button>
    </form>
  )
}
