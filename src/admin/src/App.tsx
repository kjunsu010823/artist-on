import { useQuery } from '@tanstack/react-query'
import { KeyRound, LogOut, Menu, Minimize, Search } from 'lucide-react'
import { Component, lazy, Suspense, useEffect, useState, type ReactNode } from 'react'
import { NavLink, Navigate, Route, Routes, useLocation, useNavigate } from 'react-router'
import Palette from './Palette'
import { get, loadSession, saveSession, whenExpired } from './lib/api'
import { clock, roleName, severity } from './lib/format'
import { keepLive, useLive } from './lib/live'
import { queryClient } from './lib/query'
import type { Incident, Patch, RiskCase, Session } from './lib/types'
import { NAV } from './nav'
import Login from './pages/Login'
import PasswordDialog from './pages/PasswordDialog'
import { SessionContext, toast, Toasts, useCan, useNow, useSession } from './ui/kit'

const ControlRoom = lazy(() => import('./pages/ControlRoom'))
const Server = lazy(() => import('./pages/Server'))
const Traffic = lazy(() => import('./pages/Traffic'))
const ClientHealth = lazy(() => import('./pages/ClientHealth'))
const Flows = lazy(() => import('./pages/Flows'))
const Sessions = lazy(() => import('./pages/Sessions'))
const Replay = lazy(() => import('./pages/Replay'))
const Errors = lazy(() => import('./pages/Errors'))
const Alerts = lazy(() => import('./pages/Alerts'))
const Economy = lazy(() => import('./pages/Economy'))
const Players = lazy(() => import('./pages/Players'))
const Auctions = lazy(() => import('./pages/Auctions'))
const Content = lazy(() => import('./pages/Content'))
const Users = lazy(() => import('./pages/Users'))
const User = lazy(() => import('./pages/User'))
const Risks = lazy(() => import('./pages/Risks'))
const Campaigns = lazy(() => import('./pages/Campaigns'))
const Balance = lazy(() => import('./pages/Balance'))
const PatchEditor = lazy(() => import('./pages/PatchEditor'))
const Switches = lazy(() => import('./pages/Switches'))
const Items = lazy(() => import('./pages/Items'))
const Operators = lazy(() => import('./pages/Operators'))
const Audit = lazy(() => import('./pages/Audit'))

export default function App() {
  const [session, setSession] = useState<Session | null>(loadSession)
  useEffect(() => whenExpired(() => setSession(null)), [])
  useEffect(() => {
    if (!session) return
    return keepLive()
  }, [session])

  if (!session)
    return (
      <Login
        onLogin={(s) => {
          saveSession(s)
          queryClient.clear()
          setSession(s)
        }}
      />
    )
  return (
    <SessionContext value={session}>
      <Shell
        onLogout={() => {
          saveSession(null)
          setSession(null)
        }}
      />
      <Toasts />
    </SessionContext>
  )
}

function Shell({ onLogout }: { onLogout: () => void }) {
  const { pathname } = useLocation()
  const navigate = useNavigate()
  const isAdmin = useCan('ADMIN')
  const [menu, setMenu] = useState(false)
  const [palette, setPalette] = useState(false)
  const wall = pathname === '/wall'

  useEffect(() => {
    setMenu(false)
    window.scrollTo(0, 0)
  }, [pathname])
  useEffect(() => {
    document.body.classList.toggle('wall', wall)
  }, [wall])
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault()
        setPalette((open) => !open)
      }
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [])

  return (
    <div className="shell">
      <aside className={'rail' + (menu ? ' open' : '')} aria-label="메뉴">
        <NavLink to="/" className="brand">
          <Faders />
          <div>
            <b>음악 타이쿤</b>
            <span>운영 콘솔</span>
          </div>
        </NavLink>
        {NAV.map((group) => (
          <div key={group.title}>
            <h2>{group.title}</h2>
            <nav aria-label={group.title}>
              {group.places
                .filter((p) => !p.admin || isAdmin)
                .map((p) => (
                  <NavLink key={p.path} to={p.path} end={p.path === '/'}>
                    <p.icon aria-hidden />
                    {p.label}
                    <Waiting path={p.path} />
                  </NavLink>
                ))}
            </nav>
          </div>
        ))}
      </aside>
      <div>
        <TopBar wall={wall} onMenu={() => setMenu(!menu)} onSearch={() => setPalette(true)} onLogout={onLogout} />
        <main onClick={() => menu && setMenu(false)}>
          <News />
          <Safe key={pathname}>
          <Suspense fallback={<div className="loading">불러오는 중…</div>}>
            <Routes>
              <Route path="/" element={<ControlRoom />} />
              <Route path="/wall" element={<ControlRoom wall />} />
              <Route path="/server" element={<Server />} />
              <Route path="/traffic" element={<Traffic />} />
              <Route path="/client" element={<ClientHealth />} />
              <Route path="/flows" element={<Flows />} />
              <Route path="/sessions" element={<Sessions />} />
              <Route path="/sessions/:id" element={<Replay />} />
              <Route path="/errors" element={<Errors />} />
              <Route path="/alerts" element={<Alerts />} />
              <Route path="/economy" element={<Economy />} />
              <Route path="/players" element={<Players />} />
              <Route path="/auctions" element={<Auctions />} />
              <Route path="/content" element={<Content />} />
              <Route path="/users" element={<Users />} />
              <Route path="/users/:id" element={<User />} />
              <Route path="/risks" element={<Risks />} />
              <Route path="/campaigns" element={<Campaigns />} />
              <Route path="/balance" element={<Balance />} />
              <Route path="/balance/:id" element={<PatchEditor />} />
              <Route path="/switches" element={<Switches />} />
              <Route path="/items" element={<Items />} />
              <Route path="/operators" element={<Operators />} />
              <Route path="/audit" element={<Audit />} />
              <Route path="*" element={<Navigate to="/" replace />} />
            </Routes>
          </Suspense>
          </Safe>
        </main>
      </div>
      {palette && (
        <Palette
          onClose={() => setPalette(false)}
          onGo={(path) => {
            setPalette(false)
            void navigate(path)
          }}
        />
      )}
    </div>
  )
}

/** A page that cannot be drawn must not take the rest of the console with it. */
class Safe extends Component<{ children: ReactNode }, { error: Error | null }> {
  override state = { error: null as Error | null }
  static getDerivedStateFromError(error: Error) {
    return { error }
  }
  override render() {
    const { error } = this.state
    if (!error) return this.props.children
    // After a deploy the old page asks for script files that are gone; loading the page again fixes that.
    return (
      <div className="empty">
        <p>이 화면을 그리지 못했습니다. 다른 화면은 그대로 쓸 수 있습니다.</p>
        <p className="mono small muted">{error.message}</p>
        <button className="btn" style={{ marginTop: 12 }} onClick={() => location.reload()}>
          새로 열기
        </button>
      </div>
    )
  }
}

function Faders() {
  return (
    <svg width="30" height="30" viewBox="0 0 32 32" aria-hidden>
      <path d="M8 5v22M16 5v22M24 5v22" stroke="#465661" strokeWidth="2" />
      <rect x="3.5" y="17" width="9" height="6" rx="1.5" fill="#efe9dc" />
      <rect x="11.5" y="8" width="9" height="6" rx="1.5" fill="#efe9dc" />
      <rect x="19.5" y="13" width="9" height="6" rx="1.5" fill="#dc3c3d" />
    </svg>
  )
}

/** How many things wait for an operator behind this menu entry. */
function Waiting({ path }: { path: string }) {
  const incidents = useQuery({ queryKey: ['incidents'], queryFn: () => get<Incident[]>('/ops/incidents'), enabled: path === '/alerts', refetchInterval: 60_000 })
  const risks = useQuery({ queryKey: ['risks', 'OPEN'], queryFn: () => get<RiskCase[]>('/ops/risks?status=OPEN'), enabled: path === '/risks', refetchInterval: 60_000 })
  const patches = useQuery({ queryKey: ['patches'], queryFn: () => get<Patch[]>('/ops/patches'), enabled: path === '/balance', refetchInterval: 60_000 })
  const count =
    path === '/alerts'
      ? incidents.data?.filter((i) => i.status === 'OPEN').length
      : path === '/risks'
        ? risks.data?.length
        : path === '/balance'
          ? patches.data?.filter((p) => p.status === 'REVIEW').length
          : 0
  if (!count) return null
  return (
    <span className={'count' + (path === '/alerts' ? '' : ' warn')} title="처리를 기다리는 건">
      {count}
    </span>
  )
}

function TopBar({ wall, onMenu, onSearch, onLogout }: { wall: boolean; onMenu: () => void; onSearch: () => void; onLogout: () => void }) {
  const live = useLive()
  const session = useSession()
  const now = useNow()
  const [changing, setChanging] = useState(false)
  const text = { live: '실시간 연결됨', connecting: '연결 중', lost: '연결 끊김, 다시 연결 중' }[live.status]
  return (
    <div className="topbar">
      <button className="btn quiet hamburger" onClick={onMenu} aria-label="메뉴 열기">
        <Menu />
      </button>
      <button className="searchkey" onClick={onSearch} aria-label="화면이나 유저 찾기">
        <Search aria-hidden />
        <span>화면이나 유저 찾기</span>
        <kbd>Ctrl K</kbd>
      </button>
      <div className="grow" />
      {live.snapshot?.maintenance && (
        <NavLink to="/switches" className="tag warn" style={{ textDecoration: 'none' }}>
          점검 중
        </NavLink>
      )}
      <span className="line" role="status">
        <i className={'led ' + { live: 'good', connecting: 'warn', lost: 'crit' }[live.status]} />
        <span className="wide-only small soft">{text}</span>
      </span>
      <span className="mono wide-only" title="한국 시각">
        {clock(now)}
      </span>
      {wall && (
        <NavLink to="/" className="btn quiet" aria-label="벽 화면 나가기" title="벽 화면 나가기" onClick={() => void document.exitFullscreen?.().catch(() => {})}>
          <Minimize />
        </NavLink>
      )}
      <span className="line who small">
        <span className="soft wide-only">
          {session.loginId} · {roleName(session.role)}
        </span>
        <button className="btn quiet" onClick={() => setChanging(true)} aria-label="내 비밀번호 바꾸기" title="내 비밀번호 바꾸기">
          <KeyRound />
        </button>
        <button className="btn quiet" onClick={onLogout} aria-label="로그아웃" title="로그아웃">
          <LogOut />
        </button>
      </span>
      {changing && <PasswordDialog onClose={() => setChanging(false)} />}
    </div>
  )
}

/** Incidents and risk cases that arrive while the console is open also appear as toasts, on every page. */
function News() {
  const { news } = useLive()
  const newest = news[0]
  useEffect(() => {
    if (!newest) return
    if (newest.type === 'risk') toast(`이상 행위 감지: 유저 ${newest.item.userId} · ${newest.item.label}`, 'warn')
    else if (newest.item.status === 'OPEN') toast(`${severity(newest.item.severity)} 경보: ${newest.item.title}`, newest.item.severity === 'CRIT' ? 'crit' : 'warn')
    else if (newest.item.status === 'RESOLVED') toast(`경보 종료: ${newest.item.title}`)
  }, [newest])
  return null
}
