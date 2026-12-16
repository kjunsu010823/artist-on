import { useState } from 'react'
import { num } from '../lib/format'
import type { Present, RoomId } from '../lib/types'
import picture from '../assets/building.webp'

/** Where each room is on the picture, in percent: the same art as the Hub of the game. */
const ROOMS: { id: RoomId; name: string; left: number; top: number; width: number; height: number; floor: number; slim?: boolean }[] = [
  { id: 'STUDIO', name: '녹음실', left: 3, top: 12.5, width: 46.5, height: 36, floor: 88 },
  { id: 'OFFICE', name: '기획실', left: 52, top: 12.5, width: 45.5, height: 36, floor: 88 },
  { id: 'LOUNGE', name: '대기실', left: 3, top: 53, width: 40, height: 38, floor: 78 },
  { id: 'HUB', name: '사옥', left: 45, top: 53, width: 10, height: 38, floor: 74, slim: true },
  { id: 'PRACTICE', name: '연습실', left: 57, top: 53, width: 40.5, height: 38, floor: 78 },
]
const CROWD = 14

/** The agency building with everyone who is playing now, in the room whose screens they have open. */
export default function Building({ present }: { present: Present[] }) {
  const [picked, setPicked] = useState<RoomId | null>(null)
  const of = (room: RoomId) => present.filter((p) => p.room === room)
  const count = (room: RoomId) => of(room).reduce((s, p) => s + p.players, 0)
  const most = Math.max(1, ...ROOMS.map((r) => count(r.id)))
  const listed = picked ? of(picked) : present
  return (
    <>
      <div className="building">
        <img src={picture} alt="" />
        {ROOMS.map((r) => {
          const n = count(r.id)
          return (
            <button
              key={r.id}
              className={`place ${n ? 'busy' : ''} ${r.slim ? 'slim' : ''} ${picked === r.id ? 'on' : ''}`}
              style={{ left: r.left + '%', top: r.top + '%', width: r.width + '%', height: r.height + '%', ['--heat' as string]: n / most }}
              aria-pressed={picked === r.id}
              aria-label={`${r.name} ${n}명`}
              onClick={() => setPicked(picked === r.id ? null : r.id)}
            >
              {Array.from({ length: Math.min(n, r.slim ? 5 : CROWD) }, (_, i) => (
                // A fixed scatter: the third of the golden ratio spreads the crowd without lining it up.
                <i key={i} style={{ left: 10 + ((i * 38.2 + 17) % 80) + '%', top: r.floor + ((i * 23.6) % 14) - 4 + '%' }} />
              ))}
              <b>
                {r.name} <span>{num(n)}</span>
              </b>
            </button>
          )
        })}
      </div>
      <div className="outside">
        {listed.length ? (
          listed.map((p) => (
            <span key={p.screen}>
              {p.label}
              <b>{num(p.players)}</b>
            </span>
          ))
        ) : (
          <span className="muted">{picked ? '이 방에는 지금 아무도 없습니다.' : '지금 게임을 켜 둔 유저가 없습니다.'}</span>
        )}
      </div>
    </>
  )
}
