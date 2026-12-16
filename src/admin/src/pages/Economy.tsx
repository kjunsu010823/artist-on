import { useQuery } from '@tanstack/react-query'
import { useMemo } from 'react'
import { useNavigate } from 'react-router'
import { get } from '../lib/api'
import { day, dec, num, reason, short, signed } from '../lib/format'
import type { Economy as EconomyData, Patch } from '../lib/types'
import { bars, Figure, flow, OTHER, ranking, SERIES, timeLines } from '../ui/charts'
import { useDays } from '../ui/Days'
import { Measure } from '../ui/gauges'
import { Load, Module, Note, Page, Stat, Stats, Table } from '../ui/kit'

export default function Economy() {
  const [days, control] = useDays()
  const economy = useQuery({ queryKey: ['economy', days], queryFn: () => get<EconomyData>('/ops/economy?days=' + days) })
  return (
    <Page title="경제" about="모든 재화 이동은 원장에 남습니다. 발행은 게임이 유저에게 준 돈, 소모는 유저가 쓴 돈입니다." tools={control}>
      <Load query={economy}>{(e) => <Body e={e} days={days} />}</Load>
    </Page>
  )
}

/** The biggest reasons keep a fixed color; the rest fold into one gray series. */
function split(e: EconomyData, sign: 1 | -1) {
  const sums = new Map<string, number>()
  for (const d of e.days) for (const [r, v] of Object.entries(d.byReason)) if (v * sign > 0) sums.set(r, (sums.get(r) ?? 0) + v * sign)
  const order = [...sums].sort((a, b) => b[1] - a[1]).map(([r]) => r)
  const main = order.slice(0, 5)
  const series = main.map((r, i) => ({ name: reason(r), color: SERIES[i]!, values: e.days.map((d) => Math.max(0, (d.byReason[r] ?? 0) * sign)) }))
  if (order.length > 5)
    series.push({
      name: '나머지',
      color: OTHER,
      values: e.days.map((d) => order.slice(5).reduce((sum, r) => sum + Math.max(0, (d.byReason[r] ?? 0) * sign), 0)),
    })
  return series
}

function Body({ e, days }: { e: EconomyData; days: number }) {
  const navigate = useNavigate()
  const issued = e.days.reduce((s, d) => s + d.issued, 0)
  const spent = e.days.reduce((s, d) => s + d.spent, 0)
  const names = e.days.map((d) => day(d.date))
  const patches = useQuery({ queryKey: ['patches'], queryFn: () => get<Patch[]>('/ops/patches') })
  // A patch that changed the game stands on the day it was applied, next to what happened after it.
  const marks = useMemo(
    () =>
      names.flatMap((name, at) => {
        const ids = (patches.data ?? []).filter((p) => p.appliedAt && day(p.appliedAt) === name).map((p) => '#' + p.id)
        return ids.length ? [{ at, text: '패치 ' + ids.reverse().join(' ') }] : []
      }),
    [patches.data, e],
  )
  const sources = useMemo(() => split(e, 1), [e])
  const sinks = useMemo(() => split(e, -1), [e])
  const supply = useMemo(() => timeLines(e.days.map((d) => d.date), [{ name: '재화 총량', color: SERIES[0]!, values: e.days.map((d) => d.supply), area: true }], { stamp: 'day', exact: num }), [e])
  const net = useMemo(
    () =>
      timeLines(
        e.days.map((d) => d.date),
        [
          { name: '발행', color: SERIES[2]!, values: e.days.map((d) => d.issued) },
          { name: '소모', color: SERIES[1]!, values: e.days.map((d) => d.spent) },
        ],
        { stamp: 'day', exact: num, marks },
      ),
    [e, marks],
  )
  const streams = useMemo(() => money(e), [e])
  const stack = (series: ReturnType<typeof split>) => ({
    option: bars(names, series),
    legend: series.map((s) => ({ name: s.name, color: s.color, box: true })),
    table: () => ({ heads: ['날짜', ...series.map((s) => s.name)], rows: names.map((n, i) => [n, ...series.map((s) => s.values[i]!)]).reverse() }),
  })
  const largest = Math.max(1, ...e.flows.map((f) => Math.max(f.issued, f.spent)))
  const a = stack(sources)
  const b = stack(sinks)
  return (
    <>
      {e.mismatches.length > 0 && (
        <div style={{ marginBottom: 14 }}>
          <Note tone="crit">
            잔액이 원장과 다른 기획사가 {e.mismatches.length}곳 있습니다:{' '}
            {e.mismatches.map((m) => `${m.name} (잔액 ${num(m.currency)}, 원장 ${num(m.ledger)})`).join(', ')}. 지급이나 회수를 하기 전에 원인을 확인하세요.
          </Note>
        </div>
      )}
      <Stats>
        <Stat label="재화 총량" value={short(e.supply)} note={`기획사 ${num(e.agencies)}곳`} />
        <Stat label={`${days}일 순증`} value={(issued - spent > 0 ? '+' : '') + short(issued - spent)} note={`발행 ${short(issued)} · 소모 ${short(spent)}`} />
        <Stat label="소모 비율" value={issued ? dec((100 * spent) / issued) : '—'} unit="%" note="100%에 가까울수록 돈이 쌓이지 않음" />
        <Stat label="잔액 중앙값" value={num(e.median)} note={`평균 ${num(e.average)}`} />
        <Stat label="지니 계수" value={e.gini.toFixed(2)} note="0은 모두 같음, 1은 한 명이 독점" />
        <Stat label="상위 10% 보유" value={dec(e.top10Share)} unit="%" />
      </Stats>
      <div className="grid">
        <Figure span="c6" title="하루 발행과 소모" option={net} legend={[{ name: '발행', color: SERIES[2]! }, { name: '소모', color: SERIES[1]! }]} table={() => ({ heads: ['날짜', '발행', '소모', '순증'], rows: e.days.map((d) => [day(d.date), d.issued, d.spent, d.issued - d.spent]).reverse() })} />
        <Figure span="c6" title="재화 총량" about="하루가 끝날 때" option={supply} table={() => ({ heads: ['날짜', '총량'], rows: e.days.map((d) => [day(d.date), d.supply]).reverse() })} />
        <Figure
          span="c12"
          title="돈이 도는 길"
          about={`${days}일 동안 들어온 곳 → 나간 곳 · 띠가 넓을수록 큰돈`}
          height={330}
          empty={!streams.links.length && '이 기간에 움직인 재화가 없습니다.'}
          option={useMemo(() => flow(streams.nodes, streams.links), [streams])}
          table={() => ({ heads: ['들어온 곳 · 나간 곳', '금액'], rows: streams.links.map((l) => [`${l.from} → ${l.to}`, l.value]) })}
        />
        <Figure span="c6" title="어디서 벌었나" {...a} empty={!sources.length && '이 기간에 발행한 재화가 없습니다.'} />
        <Figure span="c6" title="어디에 썼나" {...b} empty={!sinks.length && '이 기간에 쓴 재화가 없습니다.'} />
        <Figure
          span="c4"
          title="잔액 분포"
          about="기획사 수"
          option={ranking(e.balances.map((x) => x.label), e.balances.map((x) => x.count))}
          height={300}
          table={() => ({ heads: ['잔액', '기획사'], rows: e.balances.map((x) => [x.label, x.count]) })}
        />
        <Lorenz e={e} />
        <Figure
          span="c4"
          title="재화가 많은 기획사"
          about="누르면 그 유저로 갑니다"
          option={ranking(e.richest.map((r) => r.name), e.richest.map((r) => r.currency))}
          height={300}
          onPick={(p) => void navigate('/users/' + e.richest[p.dataIndex]!.userId)}
          empty={!e.richest.length && '기획사가 없습니다.'}
          table={() => ({ heads: ['기획사', '레벨', '잔액', '30일 수입'], rows: e.richest.map((r) => [r.name, r.level, r.currency, r.issued30d]) })}
        />
        <Module span="c12" title="사유별 흐름" flush>
          <Table
            rows={e.flows}
            rowKey={(f) => f.reason}
            columns={[
              { head: '사유', cell: (f) => reason(f.reason) },
              { head: '건수', num: true, cell: (f) => num(f.count) },
              { head: '발행', num: true, width: 150, cell: (f) => <Measure share={f.issued / largest}>{num(f.issued)}</Measure> },
              { head: '소모', num: true, width: 150, cell: (f) => <Measure share={f.spent / largest}>{num(f.spent)}</Measure> },
              { head: '순증', num: true, cell: (f) => <span className={f.issued >= f.spent ? 'up' : 'down'}>{signed(f.issued - f.spent)}</span> },
              { head: '건당', num: true, cell: (f) => num(f.count ? (f.issued + f.spent) / f.count : 0) },
            ]}
          />
        </Module>
      </div>
    </>
  )
}

const WALLET = '유저가 번 돈'
const SAVED = '쌓인 돈'
const DRAWN = '모아 둔 돈에서'

/** Sources on the left, uses on the right. What is left over, or had to come from savings, closes the gap. */
function money(e: EconomyData) {
  const fold = (list: [string, number][]) => {
    const order = list.filter(([, v]) => v > 0).sort((a, b) => b[1] - a[1])
    const rest = order.slice(6).reduce((s, [, v]) => s + v, 0)
    return rest ? [...order.slice(0, 6), ['나머지', rest] as [string, number]] : order
  }
  const sources = fold(e.flows.map((f) => [reason(f.reason), f.issued]))
  const uses = fold(e.flows.map((f) => [reason(f.reason), f.spent]))
  const gap = sources.reduce((s, [, v]) => s + v, 0) - uses.reduce((s, [, v]) => s + v, 0)
  // The same reason can stand on both sides, and a name may appear only once in the chart.
  const left = new Set(sources.map(([n]) => n))
  const right = uses.map(([n, v]): [string, number] => [left.has(n) ? n + ' (소모)' : n, v])
  if (gap < 0) sources.push([DRAWN, -gap])
  if (gap > 0) right.push([SAVED, gap])
  return {
    nodes: [
      ...sources.map(([name]) => ({ name, color: name === DRAWN ? OTHER : SERIES[2]! })),
      { name: WALLET, color: '#efe9dc' },
      ...right.map(([name]) => ({ name, color: name === SAVED ? OTHER : SERIES[1]! })),
    ],
    links: sources.length ? [...sources.map(([from, value]) => ({ from, to: WALLET, value })), ...right.map(([to, value]) => ({ from: WALLET, to, value }))] : [],
  }
}

/** The further the curve hangs below the even line, the fewer agencies hold the money. */
function Lorenz({ e }: { e: EconomyData }) {
  const steps = e.lorenz.map((_, i) => i * 5 + '%')
  return (
    <Figure
      span="c4"
      title="재화가 쏠린 정도"
      about={`지니 계수 ${e.gini.toFixed(2)}`}
      height={277}
      legend={[{ name: '실제', color: SERIES[0]! }, { name: '모두 같을 때', color: OTHER }]}
      option={useMemo(
        () =>
          timeLines(
            steps.map((s) => `재화가 적은 쪽 ${s}의 몫`),
            [
              { name: '실제', color: SERIES[0]!, values: e.lorenz, area: true },
              { name: '모두 같을 때', color: OTHER, values: steps.map((_, i) => i * 5), dashed: true },
            ],
            { stamp: 'plain', format: (v) => v + '%', exact: (v) => dec(v) + '%', ticks: steps, max: 100 },
          ),
        [e],
      )}
      table={() => ({ heads: ['적은 쪽부터', '가진 몫 (%)'], rows: steps.map((s, i) => [s, e.lorenz[i]!]) })}
    />
  )
}
