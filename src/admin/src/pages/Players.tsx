import { useQuery } from '@tanstack/react-query'
import { Mails } from 'lucide-react'
import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { get } from '../lib/api'
import { day, dec, num, percent, short } from '../lib/format'
import type { Leaver, PlayerStats } from '../lib/types'
import { bars, Figure, heat, ranking, SERIES, timeLines } from '../ui/charts'
import { useDays } from '../ui/Days'
import { Load, Module, Page, Stat, Stats, Table, useCan } from '../ui/kit'

const WEEK = ['월', '화', '수', '목', '금', '토', '일']

export default function Players() {
  const [days, control] = useDays()
  const stats = useQuery({ queryKey: ['playerStats', days], queryFn: () => get<PlayerStats>('/ops/players?days=' + days) })
  return (
    <Page title="성장·잔존" about="유저가 늘고 있는지, 가입부터 트루 엔딩까지 어디서 멈추는지, 누가 떠나려 하는지 봅니다." tools={control}>
      <Load query={stats}>{(p) => <Body p={p} />}</Load>
    </Page>
  )
}

/** Share of everyone who could have come back on day n. Today is not over yet, so cohorts whose day n is today are left out. */
function retention(p: PlayerStats, n: number) {
  const old = p.cohorts.filter((c) => c.returned.length > n + 1 && c.size > 0)
  const size = old.reduce((s, c) => s + c.size, 0)
  return size ? (100 * old.reduce((s, c) => s + c.returned[n]!, 0)) / size : null
}

function Body({ p }: { p: PlayerStats }) {
  const today = p.days[p.days.length - 1]
  const stick = today?.mau ? (100 * today.dau) / today.mau : 0
  const cohorts = p.cohorts.filter((c) => c.size > 0)
  const width = Math.max(1, ...cohorts.map((c) => c.returned.length))
  const total = Math.max(1, p.funnel[0]?.count ?? 1)
  return (
    <>
      <Stats>
        <Stat label="오늘 접속 (DAU)" value={num(today?.dau)} unit="명" note={`주간 ${num(today?.wau)} · 월간 ${num(today?.mau)}`} />
        <Stat label="고착도" value={dec(stick)} unit="%" note="DAU ÷ MAU" />
        <Stat label="1일 잔존" value={retention(p, 1) === null ? '—' : dec(retention(p, 1))} unit="%" />
        <Stat label="3일 잔존" value={retention(p, 3) === null ? '—' : dec(retention(p, 3))} unit="%" />
        <Stat label="7일 잔존" value={retention(p, 7) === null ? '—' : dec(retention(p, 7))} unit="%" />
        <Stat label="Google 연결" value={percent(p.google, p.google + p.guests)} note={`게스트 ${num(p.guests)}명`} />
      </Stats>
      <div className="grid">
        <Figure
          span="c8"
          title="접속한 유저"
          legend={[{ name: '하루 (DAU)', color: SERIES[0]! }, { name: '7일 (WAU)', color: SERIES[1]! }, { name: '30일 (MAU)', color: SERIES[2]! }]}
          option={timeLines(
            p.days.map((d) => d.date),
            [
              { name: '하루 (DAU)', color: SERIES[0]!, values: p.days.map((d) => d.dau) },
              { name: '7일 (WAU)', color: SERIES[1]!, values: p.days.map((d) => d.wau) },
              { name: '30일 (MAU)', color: SERIES[2]!, values: p.days.map((d) => d.mau) },
            ],
            { stamp: 'day', exact: num },
          )}
          table={() => ({ heads: ['날짜', 'DAU', 'WAU', 'MAU', '신규'], rows: p.days.map((d) => [day(d.date), d.dau, d.wau, d.mau, d.newUsers]).reverse() })}
        />
        <Figure
          span="c4"
          title="새로 가입한 유저"
          option={bars(p.days.map((d) => day(d.date)), [{ name: '신규', color: SERIES[0]!, values: p.days.map((d) => d.newUsers) }])}
          height={247}
          table={() => ({ heads: ['날짜', '신규'], rows: p.days.map((d) => [day(d.date), d.newUsers]).reverse() })}
        />
        <Growth p={p} />
        <div className="c5 stack">
          <Module title="가입 뒤 진행" about="이 기간에 가입한 유저 기준">
            <ol style={{ display: 'grid', gap: 11 }}>
              {p.funnel.map((s, i) => {
                const before = p.funnel[i - 1]?.count
                const lost = before ? 100 - (100 * s.count) / before : 0
                return (
                  <li key={s.id} style={{ display: 'grid', gridTemplateColumns: '92px 1fr 128px', gap: 12, alignItems: 'center' }}>
                    <span>{s.label}</span>
                    <div className="bar" style={{ height: 18 }}>
                      <i style={{ width: (100 * s.count) / total + '%' }} />
                    </div>
                    <span className="num">
                      {num(s.count)} <span className={'small ' + (lost >= 30 ? 'down' : 'muted')}>{before ? `−${dec(lost)}%` : ''}</span>
                    </span>
                  </li>
                )
              })}
            </ol>
          </Module>
          <Figure
            title="기획사 레벨"
            about="지금 게임에 있는 모든 기획사"
            option={ranking(p.levels.map((l) => l.label), p.levels.map((l) => l.count), { exact: (v) => num(v) + '곳' })}
            height={Math.max(120, p.levels.length * 30 + 10)}
            empty={!p.levels.length && '기획사가 없습니다.'}
            table={() => ({ heads: ['레벨', '기획사'], rows: p.levels.map((l) => [l.label, l.count]) })}
          />
        </div>
        <Figure
          span="c7"
          title="가입일별 잔존율"
          about="가입하고 n일 뒤에 다시 접속한 비율 · 줄마다 마지막 칸은 아직 끝나지 않은 오늘"
          height={Math.max(478, cohorts.length * 24 + 30)}
          empty={!cohorts.length && '이 기간에 가입한 유저가 없습니다.'}
          option={heat(
            Array.from({ length: width }, (_, i) => (i ? i + '일' : '당일')),
            cohorts.map((c) => `${day(c.date)} (${c.size})`),
            cohorts.flatMap((c, y) => c.returned.map((n, x): [number, number, number] => [x, y, Math.round((100 * n) / c.size)])),
            (v) => v + '%',
            { labels: width <= 15, max: 100 },
          )}
          table={() => ({ heads: ['가입일', '유저', ...Array.from({ length: width }, (_, i) => i + '일')], rows: cohorts.map((c) => [day(c.date), c.size, ...Array.from({ length: width }, (_, i) => (i < c.returned.length ? percent(c.returned[i]!, c.size) : ''))]) })}
        />
        <Figure
          span="c7"
          title="처음 접속하는 시간대"
          about="하루의 첫 접속, 한국 시각"
          height={230}
          option={heat(Array.from({ length: 24 }, (_, i) => i + '시'), WEEK, p.loginHours.flatMap((row, y) => row.map((v, x): [number, number, number] => [x, y, v])), (v) => num(v) + '명')}
          table={() => ({ heads: ['요일', ...Array.from({ length: 24 }, (_, i) => i + '시')], rows: p.loginHours.map((r, i) => [WEEK[i]!, ...r]) })}
        />
        <Figure
          span="c5"
          title="첫 해금까지 걸린 시간"
          about="게임 시작부터, 자리를 비운 시간 포함"
          height={230}
          option={bars(p.firstUnlockMinutes.map((b) => b.label), [{ name: '유저', color: SERIES[0]!, values: p.firstUnlockMinutes.map((b) => b.count) }], { labels: true })}
          table={() => ({ heads: ['구간', '유저'], rows: p.firstUnlockMinutes.map((b) => [b.label, b.count]) })}
        />
        <Leavers rows={p.leavers} />
      </div>
    </>
  )
}

/** Why the weekly number of players moves: the same number of players can be a growing game or a leaking one. */
function Growth({ p }: { p: PlayerStats }) {
  const g = p.growth
  const last = g[g.length - 1]
  const won = last ? last.joined + last.returned : 0
  const series = [
    { name: '신규', color: SERIES[2]!, values: g.map((d) => d.joined) },
    { name: '유지', color: SERIES[0]!, values: g.map((d) => d.stayed) },
    { name: '복귀', color: SERIES[3]!, values: g.map((d) => d.returned) },
    { name: '이탈', color: SERIES[1]!, values: g.map((d) => -d.left) },
  ]
  return (
    <Figure
      span="c12"
      title="늘어난 유저와 떠난 유저"
      about={last ? `최근 7일에 ${num(won)}명이 들어오고 ${num(last.left)}명이 떠남 · 떠난 사람 1명마다 ${last.left ? dec(won / last.left) : '—'}명이 들어옴` : undefined}
      height={250}
      legend={series.map((s) => ({ ...s, box: true }))}
      option={bars(g.map((d) => day(d.date)), series, { exact: (v) => num(Math.abs(v)) + '명', format: (v) => short(Math.abs(v)) })}
      table={() => ({ heads: ['날짜', '신규', '유지', '복귀', '이탈'], rows: g.map((d) => [day(d.date), d.joined, d.stayed, d.returned, d.left]).reverse() })}
    />
  )
}

/** Regular players who stopped. They can be picked and written to right here. */
function Leavers({ rows }: { rows: Leaver[] }) {
  const navigate = useNavigate()
  const canOperate = useCan('OPERATOR')
  const [picked, setPicked] = useState<Set<number>>(new Set())
  const reachable = rows.filter((r) => r.agencyId)
  const toggle = (id: number) => {
    const next = new Set(picked)
    if (!next.delete(id)) next.add(id)
    setPicked(next)
  }
  return (
    <Module
      span="c12"
      title="떠나려는 단골"
      about="최근 3주에 사흘 넘게 플레이했지만 사흘째 오지 않은 유저"
      flush
      tools={
        canOperate &&
        reachable.length > 0 && (
          <>
            <button className="btn tiny" onClick={() => setPicked(picked.size ? new Set() : new Set(reachable.map((r) => r.agencyId!)))}>
              {picked.size ? '모두 풀기' : '모두 고르기'}
            </button>
            <button className="btn tiny main" disabled={!picked.size} onClick={() => void navigate('/campaigns?agencies=' + [...picked].join(','))}>
              <Mails /> {picked.size ? `${num(picked.size)}곳에 우편 쓰기` : '우편 쓰기'}
            </button>
          </>
        )
      }
    >
      <Table
        tall
        rows={rows}
        rowKey={(r) => r.userId}
        empty="떠나려는 단골이 없습니다."
        columns={[
          ...(canOperate ? [{ head: '고르기', width: 70, cell: (r: Leaver) => r.agencyId && <input type="checkbox" aria-label={`${r.agency} 고르기`} checked={picked.has(r.agencyId)} onChange={() => toggle(r.agencyId!)} /> }] : []),
          { head: '유저', cell: (r) => <Link to={'/users/' + r.userId}>{r.agency ?? '유저 ' + r.userId}</Link> },
          { head: '마지막 접속', cell: (r) => day(r.lastLogin) },
          { head: '마지막 화면', cell: (r) => r.lastScreen ?? <span className="muted">기록 없음</span> },
          { head: '접속한 날', num: true, cell: (r) => num(r.loginDays) + '일' },
          { head: '레벨', num: true, cell: (r) => r.level || '—' },
          { head: '발매', num: true, cell: (r) => num(r.releases) },
          { head: '재화', num: true, cell: (r) => num(r.currency) },
        ]}
      />
    </Module>
  )
}
