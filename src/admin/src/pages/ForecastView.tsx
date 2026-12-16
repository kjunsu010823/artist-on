import { useMemo } from 'react'
import { dec, num, percent, short } from '../lib/format'
import { bars, Figure, SERIES, timeLines } from '../ui/charts'
import { Module, Stat, Stats, Table } from '../ui/kit'
import { BIN, BINS, type Forecast, type Side } from '../sim/forecast'
import type { Source } from '../sim/engine'

const BEFORE = SERIES[0]!
const AFTER = SERIES[1]!
const legend = (box = false) => [
  { name: '지금', color: BEFORE, box },
  { name: '패치', color: AFTER, box },
]

const FLOW: [Source, string][] = [
  ['release', '발매 수익'],
  ['gig', '일감 보수'],
  ['production', '제작비'],
  ['recruit', '영입'],
  ['facility', '시설'],
  ['training', '훈련'],
]

/** What the virtual players did under today's numbers and under the patch. */
export default function ForecastView({ forecast: f }: { forecast: Forecast }) {
  const bins = Array.from({ length: BINS }, (_, i) => (i === BINS - 1 ? `${i * BIN}~` : String(i * BIN)))
  const hours = f.before.balance.p50.map((_, i) => `${Math.floor((i * f.step) / 60)}:${String((i * f.step) % 60).padStart(2, '0')}`)
  const unlock = useMemo(
    () =>
      bars(
        bins,
        [
          { name: '지금', color: BEFORE, values: f.before.histogram },
          { name: '패치', color: AFTER, values: f.after.histogram },
        ],
        { side: true, exact: (v) => v + '명' },
      ),
    [f],
  )
  const balance = useMemo(
    () =>
      timeLines(
        hours,
        [
          { name: '지금 (중앙값)', color: BEFORE, values: f.before.balance.p50 },
          { name: '패치 (중앙값)', color: AFTER, values: f.after.balance.p50 },
          { name: '패치 하위 10%', color: AFTER, values: f.after.balance.p10, dashed: true },
          { name: '패치 상위 10%', color: AFTER, values: f.after.balance.p90, dashed: true },
        ],
        { stamp: 'plain', exact: num },
      ),
    [f],
  )
  const diff = (f.after.songs[0] ?? 0) - (f.before.songs[0] ?? 0)
  return (
    <>
      <Stats>
        <Stat label="첫 해금 (중앙값)" value={f.after.songs[0] ?? '—'} unit="분" note={<Change before={f.before.songs[0] ?? undefined} after={f.after.songs[0] ?? undefined} unit="분" />} />
        <Stat label="더 빨라진 플레이어" value={percent(f.faster, 1)} note="5분 넘게 빨라진 비율" />
        <Stat label="더 느려진 플레이어" value={percent(f.slower, 1)} note="5분 넘게 느려진 비율" />
        <Stat label="돈이 막힌 시간" value={percent(f.after.brokeShare, 1)} note={`지금은 ${percent(f.before.brokeShare, 1)}`} />
        <Stat label="여섯 곡 완성" value={percent(f.after.endingShare, 1)} note={`지금은 ${percent(f.before.endingShare, 1)} · ${f.hours}시간 안에`} />
      </Stats>
      <p className="soft" style={{ margin: '0 0 14px' }}>{sentence(f, diff)}</p>
      <div className="grid">
        <Figure span="c6" title="첫 해금까지 걸린 시간" about="플레이한 시간(분)별 플레이어 수" option={unlock} legend={legend(true)} table={() => ({ heads: ['분', '지금', '패치'], rows: bins.map((b, i) => [b, f.before.histogram[i]!, f.after.histogram[i]!]) })} />
        <Figure
          span="c6"
          title="잔액 흐름"
          about="플레이한 시간. 점선은 패치 뒤 하위·상위 10%"
          option={balance}
          legend={legend()}
          table={() => ({ heads: ['시간', '지금 중앙값', '패치 중앙값', '패치 하위 10%', '패치 상위 10%'], rows: hours.map((h, i) => [h, f.before.balance.p50[i]!, f.after.balance.p50[i]!, f.after.balance.p10[i]!, f.after.balance.p90[i]!]) })}
        />
        <Module span="c6" title="곡마다 걸린 시간" about={`중앙값, ${f.hours}시간 안에 절반이 못 가면 빈칸`} flush>
          <Table
            rows={f.before.songs.map((b, i) => ({ i, b, a: f.after.songs[i] ?? null }))}
            rowKey={(r) => r.i}
            columns={[
              { head: '순서', cell: (r) => `${r.i + 1}번째 곡` },
              { head: '지금', num: true, cell: (r) => (r.b === null ? '—' : r.b + '분') },
              { head: '패치', num: true, cell: (r) => (r.a === null ? '—' : r.a + '분') },
              { head: '차이', num: true, cell: (r) => (r.a === null || r.b === null ? '—' : (r.a > r.b ? '+' : '') + (r.a - r.b) + '분') },
            ]}
          />
        </Module>
        <Module span="c6" title="한 사람이 번 돈과 쓴 돈" about={`${f.hours}시간 평균`} flush>
          <Table
            rows={FLOW}
            rowKey={([k]) => k}
            columns={[
              { head: '항목', cell: ([, name]) => name },
              { head: '지금', num: true, cell: ([k]) => short(f.before.flow[k]) },
              { head: '패치', num: true, cell: ([k]) => short(f.after.flow[k]) },
              { head: '변화', num: true, cell: ([k]) => ratio(f.before, f.after, k) },
            ]}
          />
        </Module>
        <Module span="c12" title="문서의 두 경로" about="economy.md 장부를 이 수치로 다시 플레이한 결과" flush>
          <Table
            rows={f.before.plans.map((b, i) => ({ b, a: f.after.plans[i]! }))}
            rowKey={(r) => r.b.name}
            columns={[
              { head: '경로', cell: (r) => r.b.name },
              { head: '첫 해금 (지금)', num: true, cell: (r) => (r.b.minutes === null ? '막힘' : r.b.minutes + '분') },
              { head: '첫 해금 (패치)', num: true, cell: (r) => (r.a.minutes === null ? '막힘' : r.a.minutes + '분') },
              { head: '가장 낮은 잔액 (지금)', num: true, cell: (r) => num(r.b.low) },
              { head: '가장 낮은 잔액 (패치)', num: true, cell: (r) => num(r.a.low) },
            ]}
          />
        </Module>
      </div>
      <p className="small muted" style={{ marginTop: 10 }}>
        가상 플레이어 {num(f.players)}명이 같은 주사위로 두 수치를 {f.hours}시간씩 플레이했습니다. 경매와 우편 선물은 계산에 넣지 않았습니다. 실제 유저는 더 자주 쉬고 더 엉뚱하게 움직이므로, 절대 시간보다 두 값의 차이를 보세요.
      </p>
    </>
  )
}

const Change = ({ before, after, unit }: { before?: number; after?: number; unit: string }) => {
  if (before === undefined || after === undefined) return <>비교할 수 없음</>
  const d = after - before
  return <>지금 {before + unit}{d ? ` · ${d > 0 ? '+' : ''}${d}${unit}` : ' · 그대로'}</>
}

const ratio = (before: Side, after: Side, k: Source) => {
  const b = before.flow[k]
  if (!b) return '—'
  const change = (100 * (after.flow[k] - b)) / b
  return Math.abs(change) < 0.05 ? '그대로' : (change > 0 ? '+' : '') + dec(change) + '%'
}

function sentence(f: Forecast, diff: number) {
  const now = f.before.songs[0]
  const next = f.after.songs[0]
  const share = (side: Side) => Math.round(side.unlockedShare * 100)
  if (next == null) return `이 수치로는 ${f.hours}시간 안에 첫 곡을 해금하는 플레이어가 절반이 안 됩니다 (지금 ${share(f.before)}%, 패치 ${share(f.after)}%).`
  const target = next < 60 ? '목표(60~90분)보다 빠릅니다' : next > 90 ? '목표(60~90분)보다 느립니다' : '목표(60~90분) 안에 있습니다'
  if (now == null) return `첫 해금 중앙값은 ${next}분으로 ${target}. 지금 수치로는 절반이 첫 곡을 해금하지 못합니다.`
  const move = Math.abs(diff) < 2 ? '첫 해금 시간은 거의 바뀌지 않고' : `첫 해금이 ${Math.abs(diff)}분 ${diff < 0 ? '빨라지고' : '느려지고'}`
  return `${move}, 중앙값 ${next}분은 ${target}.`
}
