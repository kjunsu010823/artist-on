import { useQuery } from '@tanstack/react-query'
import { UserRound } from 'lucide-react'
import { useEffect, useMemo, useRef, useState } from 'react'
import { get } from './lib/api'
import { accountStatus } from './lib/format'
import type { FoundPlayer } from './lib/types'
import { NAV } from './nav'
import { useCan } from './ui/kit'

export default function Palette({ onGo, onClose }: { onGo: (path: string) => void; onClose: () => void }) {
  const [text, setText] = useState('')
  const [late, setLate] = useState('')
  const [at, setAt] = useState(0)
  const list = useRef<HTMLUListElement>(null)
  const isAdmin = useCan('ADMIN')
  const q = text.trim()

  useEffect(() => {
    const timer = setTimeout(() => setLate(q), 180)
    return () => clearTimeout(timer)
  }, [q])
  const found = useQuery({
    queryKey: ['search', 'palette', late],
    queryFn: () => get<{ rows: FoundPlayer[] }>('/ops/search?query=' + encodeURIComponent(late)),
    enabled: late.length > 0,
  })

  const entries = useMemo(() => {
    const low = q.toLowerCase()
    const places = NAV.flatMap((g) => g.places.map((p) => ({ ...p, group: g.title })))
      .filter((p) => !p.admin || isAdmin)
      .filter((p) => !low || (p.label + ' ' + p.words).toLowerCase().includes(low))
      .map((p) => ({ key: p.path, path: p.path, icon: p.icon, label: p.label, side: p.group }))
    const wall = { key: 'wall', path: '/wall', icon: NAV[0]!.places[0]!.icon, label: '관제 벽 화면', side: '전체 화면용' }
    const users = (q ? (found.data?.rows ?? []) : []).slice(0, 8).map((u) => ({
      key: 'u' + u.userId,
      path: '/users/' + u.userId,
      icon: UserRound,
      label: `${u.agencyName ?? '기획사 없음'} · 유저 ${u.userId}`,
      side: accountStatus(u.status),
    }))
    return [...places, ...(!low || '벽 화면 wall 관제'.includes(low) ? [wall] : []), ...users]
  }, [q, found.data, isAdmin])

  useEffect(() => setAt(0), [q])
  useEffect(() => {
    // Braces matter: newer browsers return a Promise here, and React would take it for a cleanup function.
    list.current?.children[at]?.scrollIntoView({ block: 'nearest' })
  }, [at])

  return (
    <div className="veil" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <div className="dialog palette" role="dialog" aria-modal aria-label="화면이나 유저 찾기">
        <input
          autoFocus
          value={text}
          placeholder="화면 이름, 유저 번호, 기획사 이름"
          role="combobox"
          aria-expanded
          aria-controls="palette-list"
          aria-activedescendant={'palette-' + at}
          onChange={(e) => setText(e.target.value)}
          onKeyDown={(e) => {
            if (e.nativeEvent.isComposing) return // Korean input still being typed
            if (e.key === 'Escape') onClose()
            else if (e.key === 'ArrowDown') setAt((i) => Math.min(entries.length - 1, i + 1))
            else if (e.key === 'ArrowUp') setAt((i) => Math.max(0, i - 1))
            else if (e.key === 'Enter' && entries[at]) onGo(entries[at].path)
            else return
            e.preventDefault()
          }}
        />
        <ul id="palette-list" role="listbox" ref={list}>
          {entries.map((e, i) => (
            <li key={e.key} id={'palette-' + i} role="option" aria-selected={i === at} onMouseMove={() => setAt(i)} onClick={() => onGo(e.path)}>
              <e.icon aria-hidden />
              {e.label}
              <small>{e.side}</small>
            </li>
          ))}
          {!entries.length && <li className="muted">{found.isFetching ? '찾는 중…' : '찾은 결과가 없습니다.'}</li>}
        </ul>
      </div>
    </div>
  )
}
