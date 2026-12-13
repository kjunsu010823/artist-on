import { useEffect, useState } from 'react'
import { can, label, loadSession, saveSession, whenExpired, type Session } from './api'
import Login from './pages/Login'
import Users from './pages/Users'
import Stats from './pages/Stats'
import Operators from './pages/Operators'
import Items from './pages/Items'

type Page = 'users' | 'stats' | 'items' | 'operators'

export default function App() {
  const [session, setSession] = useState<Session | null>(loadSession)
  const [page, setPage] = useState<Page>('users')

  useEffect(() => whenExpired(() => setSession(null)), [])

  if (!session) {
    return (
      <Login
        onLogin={(s) => {
          saveSession(s)
          setSession(s)
        }}
      />
    )
  }

  const tabs: [Page, string][] = [
    ['users', '유저 검색 (SCR-101 · 102)'],
    ['stats', '통계 (SCR-103)'],
    ['items', '아이템'],
    ...(can.manageOperators(session.role) ? ([['operators', '운영자 계정']] as [Page, string][]) : []),
  ]

  return (
    <div className="shell">
      <header>
        <strong>음악 타이쿤 운영자</strong>
        <nav>
          {tabs.map(([id, text]) => (
            <button key={id} className={page === id ? 'tab active' : 'tab'} onClick={() => setPage(id)}>
              {text}
            </button>
          ))}
        </nav>
        <span className="who">
          {session.loginId} · {label.role[session.role]}
          <button
            className="link"
            onClick={() => {
              saveSession(null)
              setSession(null)
            }}
          >
            로그아웃
          </button>
        </span>
      </header>
      <main>
        {page === 'users' && <Users role={session.role} />}
        {page === 'stats' && <Stats />}
        {page === 'items' && <Items role={session.role} />}
        {page === 'operators' && <Operators self={session.adminId} />}
      </main>
    </div>
  )
}
