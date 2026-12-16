import { useQuery } from '@tanstack/react-query'
import { useMemo, useState } from 'react'
import { get } from '../lib/api'
import { clock, countdown, dateTime, day, dec, hhmm, num, percent } from '../lib/format'
import { useLive } from '../lib/live'
import type { Auctions as AuctionData, AuctionLot, PriceStep } from '../lib/types'
import { bars, Figure, SERIES, timeLines } from '../ui/charts'
import { useDays } from '../ui/Days'
import { Measure } from '../ui/gauges'
import { Load, Module, Page, Stat, Stats, Table, Tag, useNow } from '../ui/kit'

const lotStatus = { OPEN: '진행 중', SOLD: '낙찰', UNSOLD: '유찰' }

export default function Auctions() {
  const [days, control] = useDays(7)
  const [picked, setPicked] = useState<number | null>(null)
  const { snapshot } = useLive()
  const open = snapshot?.game.auction?.status === 'OPEN' ? snapshot.game.auction : undefined
  const now = useNow()
  const data = useQuery({ queryKey: ['auctions', days], queryFn: () => get<AuctionData>('/ops/auctions?days=' + days), refetchInterval: open ? 3_000 : 30_000 })
  return (
    <Page title="경매" about="모든 유저가 같은 매물을 두고 입찰합니다. 열려 있는 회차는 3초마다 새로 읽습니다." tools={control}>
      <Load query={data}>
        {(a) => {
          const round = a.rounds.find((r) => r.id === picked) ?? a.rounds.find((r) => r.status === 'OPEN') ?? a.rounds.find((r) => r.bids) ?? a.rounds.find((r) => r.lots.length)
          const multiples = a.rounds.map(multiple)
          const best = Math.max(...multiples.map((m) => m ?? 0), 1)
          const busiest = Math.max(...a.rounds.map((r) => r.bids), 1)
          return (
            <>
            <Summary a={a} />
            <div className="grid">
              <div className="c7 stack">
              <Module
                title={round ? `${round.id}회차` : '회차'}
                about={round && `${dateTime(round.opensAt)} 개장 · 입찰 ${num(round.bids)}번 · 참여 ${num(round.bidders)}곳 · 연장 ${round.extendCount}번`}
                lit={round?.status === 'OPEN'}
                tools={round?.status === 'OPEN' && <Tag tone="lit">마감까지 {countdown(open?.roundId === round.id ? open.closesAt : round.closesAt, now)}</Tag>}
                flush
              >
                <Table<AuctionLot>
                  rows={round?.lots ?? []}
                  rowKey={(l) => l.id}
                  empty="이 기간에 열린 회차가 없습니다."
                  columns={[
                    { head: '등급', cell: (l) => <Tag tone={l.grade === 'S' ? 'lit' : 'plain'}>{l.grade}</Tag> },
                    { head: '아티스트', cell: (l) => l.artist },
                    { head: '주력', cell: (l) => l.session },
                    { head: '시작가', num: true, cell: (l) => num(l.startPrice) },
                    { head: '현재가', num: true, width: 130, cell: (l) => <Measure share={l.price / Math.max(...round!.lots.map((x) => x.price), 1)}>{num(l.price)} <span className="small muted">×{dec(l.price / Math.max(1, l.startPrice))}</span></Measure> },
                    { head: '입찰', num: true, cell: (l) => num(l.bids) },
                    { head: '최고 입찰', cell: (l) => l.leader ?? '—' },
                    { head: '상태', cell: (l) => (l.status === 'OPEN' && round?.status !== 'OPEN' ? '개장 전' : lotStatus[l.status]) },
                  ]}
                />
              </Module>
              {round && <Prices round={round} live={round.status === 'OPEN'} />}
              </div>
              <Module span="c5" title="최근 입찰" flush>
                <Table
                  tall
                  rows={a.bids}
                  rowKey={(b) => b.id}
                  empty="아직 입찰이 없습니다."
                  columns={[
                    { head: '시각', cell: (b) => <span className="mono nowrap">{day(b.at)} {hhmm(b.at)}</span> },
                    { head: '기획사', cell: (b) => b.agency },
                    { head: '매물', cell: (b) => b.artist },
                    { head: '금액', num: true, cell: (b) => num(b.amount) },
                  ]}
                />
              </Module>
              <Rounds a={a} onPick={setPicked} />
              <Figure
                span="c5"
                title="등급별 시작가와 낙찰가"
                about="평균"
                legend={[{ name: '시작가', color: SERIES[0]!, box: true }, { name: '낙찰가', color: SERIES[1]!, box: true }]}
                option={bars(
                  a.grades.map((g) => g.grade + '등급'),
                  [
                    { name: '시작가', color: SERIES[0]!, values: a.grades.map((g) => g.averageStart) },
                    { name: '낙찰가', color: SERIES[1]!, values: a.grades.map((g) => g.averagePrice) },
                  ],
                  { side: true, labels: true },
                )}
                empty={!a.grades.length && '이 기간에 나온 매물이 없습니다.'}
                table={() => ({ heads: ['등급', '출품', '낙찰', '평균 시작가', '평균 낙찰가', '최고가'], rows: a.grades.map((g) => [g.grade, g.offered, g.sold, g.averageStart, g.averagePrice, g.topPrice]) })}
              >
                {a.grades.length > 0 && (
                  <p className="small soft" style={{ padding: '0 16px 14px' }}>
                    낙찰률 {a.grades.map((g) => `${g.grade} ${percent(g.sold, g.offered)}`).join(' · ')}
                  </p>
                )}
              </Figure>
              <Module span="c12" title="모든 회차" flush>
                <Table
                  tall
                  rows={a.rounds}
                  rowKey={(r) => r.id}
                  onPick={(r) => setPicked(r.id)}
                  picked={(r) => r.id === round?.id}
                  columns={[
                    { head: '회차', cell: (r) => <span className="mono">{r.id}</span> },
                    { head: '개장', cell: (r) => dateTime(r.opensAt) },
                    { head: '낙찰', num: true, cell: (r) => `${r.lots.filter((l) => l.status === 'SOLD').length}/${r.lots.length}` },
                    { head: '참여', num: true, cell: (r) => num(r.bidders) },
                    { head: '입찰', num: true, width: 110, cell: (r) => <Measure share={r.bids / busiest}>{num(r.bids)}</Measure> },
                    { head: '연장', num: true, cell: (r) => r.extendCount },
                    {
                      head: '시작가 대비',
                      num: true,
                      width: 120,
                      cell: (r) => {
                        const m = multiple(r)
                        return m === null ? '—' : <Measure share={m / best}>×{dec(m)}</Measure>
                      },
                    },
                  ]}
                />
              </Module>
            </div>
            </>
          )
        }}
      </Load>
    </Page>
  )
}

type Round = AuctionData['rounds'][number]

/** What the sold lots of a round brought in, against where they started. */
function multiple(r: Round) {
  const sold = r.lots.filter((l) => l.status === 'SOLD')
  const start = sold.reduce((s, l) => s + l.startPrice, 0)
  return start ? sold.reduce((s, l) => s + l.price, 0) / start : null
}

function Summary({ a }: { a: AuctionData }) {
  const done = a.rounds.filter((r) => r.lots.length && r.lots.every((l) => l.status !== 'OPEN'))
  const lots = done.flatMap((r) => r.lots)
  const sold = lots.filter((l) => l.status === 'SOLD')
  const average = (pick: (r: Round) => number) => (done.length ? done.reduce((s, r) => s + pick(r), 0) / done.length : 0)
  return (
    <Stats>
      <Stat label="끝난 회차" value={num(done.length)} unit="회" note={`입찰이 없던 회차 ${num(done.filter((r) => !r.bids).length)}회`} />
      <Stat label="낙찰률" value={percent(sold.length, lots.length)} note={`매물 ${num(lots.length)}명 중 ${num(sold.length)}명`} />
      <Stat label="회차당 참여" value={dec(average((r) => r.bidders))} unit="곳" note={`입찰 ${dec(average((r) => r.bids))}번`} />
      <Stat label="낙찰로 나간 재화" value={num(sold.reduce((s, l) => s + l.price, 0))} note={`시작가의 ×${dec(sold.reduce((s, l) => s + l.price, 0) / Math.max(1, sold.reduce((s, l) => s + l.startPrice, 0)))}`} />
    </Stats>
  )
}

/** Prices hold until the next bid, so the lines are steps. */
function Prices({ round, live }: { round: Round; live: boolean }) {
  const query = useQuery({ queryKey: ['prices', round.id], queryFn: () => get<PriceStep[]>(`/ops/auctions/${round.id}/prices`), refetchInterval: live ? 3_000 : false })
  const steps = query.data ?? []
  const lots = round.lots
  const { times, lines } = useMemo(() => {
    const times = [round.opensAt, ...steps.map((s) => s.at), ...(live ? [new Date().toISOString()] : [round.closesAt])]
    const lines = lots.map((lot, i) => {
      let price = lot.startPrice
      return {
        name: `${lot.artist} (${lot.grade})`,
        color: SERIES[i]!,
        values: [price, ...steps.map((s) => (s.lotId === lot.id ? (price = s.amount) : price)), price],
      }
    })
    return { times, lines }
  }, [steps, round, live])
  return (
    <Figure
      title={`${round.id}회차 가격이 오른 길`}
      about="입찰 한 번에 눈금 하나"
      height={312}
      legend={lines}
      empty={query.isSuccess && !steps.length && '이 회차에는 입찰이 없습니다.'}
      option={useMemo(() => timeLines(times.map((t) => hhmm(t)), lines, { stamp: 'plain', exact: num, step: true }), [times, lines])}
      table={() => ({ heads: ['시각', '매물', '기획사', '금액'], rows: steps.map((s) => [clock(s.at), lots.find((l) => l.id === s.lotId)?.artist ?? '', s.agency, num(s.amount)]).reverse() })}
    />
  )
}

function Rounds({ a, onPick }: { a: AuctionData; onPick: (id: number) => void }) {
  const rounds = useMemo(() => a.rounds.filter((r) => r.status !== 'SCHEDULED').reverse(), [a])
  const names = rounds.map((r) => `${day(r.opensAt)} ${hhmm(r.opensAt)}`)
  const series = [
    { name: '참여한 기획사', color: SERIES[0]!, values: rounds.map((r) => r.bidders) },
    { name: '입찰', color: SERIES[1]!, values: rounds.map((r) => r.bids) },
  ]
  return (
    <Figure
      span="c7"
      title="회차별 참여"
      about="막대를 누르면 그 회차를 봅니다"
      height={240}
      legend={series.map((s) => ({ ...s, box: true }))}
      empty={!rounds.length && '이 기간에 열린 회차가 없습니다.'}
      option={useMemo(() => bars(names, series, { side: true }), [rounds])}
      onPick={(p) => onPick(rounds[p.dataIndex]!.id)}
      table={() => ({ heads: ['개장', '참여', '입찰'], rows: rounds.map((r, i) => [names[i]!, r.bidders, r.bids]).reverse() })}
    />
  )
}
