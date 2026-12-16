import { useQuery } from '@tanstack/react-query'
import { Coins, Pause, Play, SkipForward } from 'lucide-react'
import { useEffect, useMemo, useRef, useState } from 'react'
import { Link, useParams } from 'react-router'
import { get } from '../lib/api'
import { ago, clock, dateTime, ms, num, percent, span } from '../lib/format'
import { build, stamp, stateAt, type Moment, type Reel } from '../lib/replay'
import type { Replay as Data } from '../lib/types'
import { Load, Module, Note, Page, Segmented, Stat, Stats, Tag } from '../ui/kit'

export default function Replay() {
  const { id } = useParams()
  const replay = useQuery({
    queryKey: ['replay', id],
    queryFn: () => get<Data>('/ops/sessions/' + id),
    refetchInterval: (q) => (q.state.data?.session.live ? 5_000 : false),
  })
  const s = replay.data?.session
  return (
    <Page
      title={s ? (s.agency ?? '기획사 없음') : '세션 ' + id}
      about={
        s && (
          <span className="row" style={{ marginTop: 4 }}>
            {s.live ? <Tag tone="lit">지금 플레이 중</Tag> : s.crashed ? <Tag tone="crit">강제 종료</Tag> : <Tag>끝난 세션</Tag>}
            <span>{dateTime(s.startedAt)}에 시작</span>
            <span>
              {s.device} · {s.os} · 앱 {s.version}
            </span>
          </span>
        )
      }
      tools={
        s && (
          <Link className="btn" to={'/users/' + s.userId}>
            이 유저 보기
          </Link>
        )
      }
    >
      <Load query={replay}>{(r) => <Body r={r} />}</Load>
    </Page>
  )
}

function Body({ r }: { r: Data }) {
  const s = r.session
  const reel = useMemo(() => build(r), [r])
  const [t, setT] = useState(s.live ? Infinity : 0)
  const at = Math.min(t, reel.length)
  const trouble = reel.moments.filter((m) => m.tone !== 'plain')
  return (
    <>
      <Stats>
        <Stat label="플레이" value={span(s.playMs / 1000)} note={s.live ? `마지막 신호 ${ago(s.lastAt)}` : `${clock(s.lastAt)}에 끝남`} />
        <Stat label="연 화면" value={num(s.screens)} unit="번" note={`서로 다른 화면 ${num(reel.lanes.length)}개`} />
        <Stat label="버튼 누름" value={num(s.taps)} unit="번" />
        <Stat label="요청 실패" value={num(s.apiErrors)} unit="번" />
        <Stat label="앱 예외" value={<span className={s.exceptions ? 'down' : undefined}>{num(s.exceptions)}</span>} unit="번" />
        <Stat label="켜지는 데" value={s.startMs ? ms(s.startMs) : '—'} note="첫 화면까지" />
      </Stats>
      {r.cut && (
        <div style={{ marginBottom: 14 }}>
          <Note>기록이 너무 길어 앞부분만 보여 줍니다.</Note>
        </div>
      )}
      {reel.moments.length === 0 ? (
        <Note>이 세션의 자세한 기록은 없습니다. 화면과 버튼 기록은 30일 뒤에 지웁니다.</Note>
      ) : (
        <div className="grid">
          <Tape reel={reel} at={at} live={s.live} onSeek={setT} trouble={trouble} />
          <Log reel={reel} at={at} onSeek={setT} />
          <div className="c5 stack">
            <Module title="화면마다 머문 시간">
              <ul className="amounts stays">
                {[...reel.lanes].sort((a, b) => b.total - a.total).slice(0, 10).map((l) => (
                  <li key={l.screen}>
                    <span>{l.label}</span>
                    <div className="bar">
                      <i style={{ width: percent(l.total, Math.max(...reel.lanes.map((x) => x.total))) }} />
                    </div>
                    <span className="num">{span(l.total / 1000)}</span>
                  </li>
                ))}
              </ul>
            </Module>
            {trouble.some((m) => m.stack) && (
              <Module title="예외 위치">
                {[...new Map(trouble.filter((m) => m.stack).map((m) => [m.what + m.stack, m])).values()].map((m) => (
                  <div key={m.what + m.stack} style={{ display: 'grid', gap: 6, marginBottom: 10 }}>
                    <b>{m.what}</b>
                    <pre className="mono small soft" style={{ whiteSpace: 'pre-wrap', overflowWrap: 'anywhere', margin: 0 }}>{m.stack}</pre>
                  </div>
                ))}
              </Module>
            )}
          </div>
        </div>
      )}
    </>
  )
}

const SPEEDS: [number, string][] = [
  [1, '1배'],
  [4, '4배'],
  [16, '16배'],
  [60, '60배'],
]

/** The phone at one moment next to the whole session: a lane per screen, taps and problems as marks. */
function Tape({ reel, at, live, onSeek, trouble }: { reel: Reel; at: number; live: boolean; onSeek: (t: number) => void; trouble: Moment[] }) {
  const [playing, setPlaying] = useState(false)
  const [speed, setSpeed] = useState(16)
  const now = useRef(at)
  now.current = at
  useEffect(() => {
    if (!playing) return
    let last = performance.now()
    let frame = requestAnimationFrame(function move(clockNow) {
      const next = now.current + (clockNow - last) * speed
      last = clockNow
      onSeek(Math.min(next, reel.length))
      if (next >= reel.length) setPlaying(false)
      else frame = requestAnimationFrame(move)
    })
    return () => cancelAnimationFrame(frame)
  }, [playing, speed, reel.length, onSeek])
  const state = stateAt(reel, at)
  const share = (t: number) => (100 * t) / reel.length + '%'
  const next = trouble.find((m) => m.t > at + 1)
  return (
    <Module
      span="c12"
      title="다시 보기"
      about={live ? '플레이가 이어지는 동안 5초마다 새 기록이 붙습니다' : '파란 띠가 그 화면에 있던 시간, 세로 선이 누른 버튼입니다'}
      flush
      tools={
        <>
          <button className="btn tiny" disabled={!next} onClick={() => next && onSeek(next.t)}>
            <SkipForward /> 다음 문제
          </button>
          <Segmented label="빠르기" value={speed} options={SPEEDS} onChange={setSpeed} />
        </>
      }
    >
      <div className="replay">
        <div className={'phone' + (state.away ? ' off' : '')} aria-live="off">
          <span className="small muted">{state.away ? '다른 앱을 보는 중' : stamp(at)}</span>
          <div className="where">{state.visit?.label ?? '켜지는 중'}</div>
          {state.visit && <span className="small soft">이 화면에 {span((at - state.visit.from) / 1000)}째</span>}
          <span className="money row">
            <Coins aria-hidden size={15} /> {num(state.balance)}
          </span>
          <ul>
            {state.recent.map((m, i) => (
              <li key={m.t + m.what + i} className={m.tone === 'plain' ? undefined : 'down'}>
                {m.kind} · {m.what}
              </li>
            ))}
          </ul>
        </div>
        <div className="reel">
          <div className="rows">
            {reel.lanes.map((l) => (
              <div className="row-line" key={l.screen}>
                <span title={l.label}>{l.label}</span>
                <div
                  className="lane"
                  onClick={(e) => {
                    const box = e.currentTarget.getBoundingClientRect()
                    onSeek(((e.clientX - box.left) / box.width) * reel.length)
                  }}
                >
                  {reel.visits
                    .filter((v) => v.screen === l.screen)
                    .map((v) => (
                      <i key={v.from} className={state.visit === v ? 'now' : undefined} style={{ left: share(v.from), width: share(v.to - v.from) }} title={`${stamp(v.from)} · ${span((v.to - v.from) / 1000)}`} />
                    ))}
                  {reel.moments
                    .filter((m) => m.mark && m.screen === l.screen)
                    .map((m, i) => (
                      <u key={i} className={m.tone === 'plain' ? undefined : m.tone} style={{ left: share(m.t) }} title={`${stamp(m.t)} ${m.kind} · ${m.what}`} />
                    ))}
                  <span className="head" style={{ left: share(at) }} />
                </div>
              </div>
            ))}
          </div>
          <div className="row" style={{ flexWrap: 'nowrap', marginTop: 10 }}>
            <button
              className="btn"
              aria-label={playing ? '멈추기' : '재생'}
              onClick={() => {
                if (!playing && at >= reel.length) onSeek(0)
                setPlaying(!playing)
              }}
            >
              {playing ? <Pause /> : <Play />}
            </button>
            <input type="range" aria-label="시점" style={{ margin: 0 }} min={0} max={reel.length} step={100} value={at} onChange={(e) => (setPlaying(false), onSeek(Number(e.target.value)))} />
            <span className="mono small nowrap">
              {stamp(at)} / {stamp(reel.length)}
            </span>
          </div>
          <div className="legend" style={{ padding: '10px 0 0' }}>
            <span><i className="box" style={{ background: 'var(--blue)' }} />화면에 머묾</span>
            <span><i className="box" style={{ background: 'var(--ink)', width: 3 }} />누름</span>
            <span><i className="box" style={{ background: 'var(--warn)' }} />요청 실패·끊김</span>
            <span><i className="box" style={{ background: 'var(--crit)' }} />예외·강제 종료</span>
          </div>
        </div>
      </div>
    </Module>
  )
}

function Log({ reel, at, onSeek }: { reel: Reel; at: number; onSeek: (t: number) => void }) {
  const [only, setOnly] = useState<'all' | 'trouble' | 'money'>('all')
  const list = useRef<HTMLOListElement>(null)
  const shown = reel.moments.filter((m) => only === 'all' || (only === 'trouble' ? m.tone !== 'plain' : m.kind === '재화'))
  const current = shown.findLastIndex((m) => m.t <= at)
  // Keeps the line being played in view inside its own box, without moving the page.
  useEffect(() => {
    const box = list.current
    const row = box?.children[current] as HTMLElement | undefined
    if (box && row) box.scrollTop = row.offsetTop - box.offsetTop - box.clientHeight / 2
  }, [current])
  return (
    <Module
      span="c7"
      title="한 일"
      about="줄을 누르면 그때로 갑니다"
      flush
      tools={<Segmented label="종류" value={only} options={[['all', '모두'], ['trouble', '문제만'], ['money', '재화만']]} onChange={setOnly} />}
    >
      {shown.length ? (
        <ol className="steps-log" ref={list}>
          {shown.map((m, i) => (
            <li key={i} className={[m.tone !== 'plain' && m.tone, i > current && 'later', i === current && 'on'].filter(Boolean).join(' ') || undefined}>
              <button className="mono small" onClick={() => onSeek(m.t)} title={clock(m.at)}>
                {stamp(m.t)}
              </button>
              <span className="small muted">{m.kind}</span>
              <span>{m.what}</span>
              <span className="small soft">{m.more}</span>
            </li>
          ))}
        </ol>
      ) : (
        <div className="empty">이 종류의 기록이 없습니다.</div>
      )}
    </Module>
  )
}
