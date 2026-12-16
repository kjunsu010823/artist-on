import { useQuery } from '@tanstack/react-query'
import { get } from '../lib/api'
import { day, gigKind, num, percent, room } from '../lib/format'
import type { Content as ContentData } from '../lib/types'
import { bars, Figure, RAMP, ranking, SERIES } from '../ui/charts'
import { useDays } from '../ui/Days'
import { Measure } from '../ui/gauges'
import { Load, Module, Page, Stat, Stats, Table, Tag } from '../ui/kit'

export default function Content() {
  const [days, control] = useDays()
  const content = useQuery({ queryKey: ['content', days], queryFn: () => get<ContentData>('/ops/content?days=' + days) })
  return (
    <Page title="곡·콘텐츠" about="어떤 곡이 벽이 되는지, 유저가 무엇을 만드는지 봅니다." tools={control}>
      <Load query={content}>{(c) => <Body c={c} />}</Load>
    </Page>
  )
}

function Body({ c }: { c: ContentData }) {
  const dates = [...new Set(c.releases.map((r) => r.date))]
  const genres = [...new Set(c.songs.map((s) => s.genre))]
  const genreSeries = genres.map((g, i) => ({ name: g, color: SERIES[i]!, values: dates.map((d) => c.releases.find((r) => r.date === d && r.genre === g)?.count ?? 0) }))
  const released = c.releases.reduce((s, r) => s + r.count, 0)
  const bins = c.scores.map((_, i) => `${i * 10}${i === 9 ? '~100' : '대'}`)
  const rooms = ['OFFICE', 'STUDIO', 'PRACTICE']
  const levels = [1, 2, 3].map((lv) => ({ name: 'Lv.' + lv, color: RAMP[lv * 2 - 1]!, values: rooms.map((r) => c.rooms.find((x) => x.type === r && x.level === lv)?.count ?? 0) }))
  const songs = c.songs.map((s) => `${s.genre} ${s.order}`)
  const tries = [
    { name: '도전', color: SERIES[0]!, values: c.songs.map((s) => s.attempts) },
    { name: '통과', color: SERIES[1]!, values: c.songs.map((s) => s.passed) },
  ]
  // Required scores that share a bar of the histogram share one line.
  const walls = [...new Set(c.songs.map((s) => s.requiredScore))].sort((a, b) => a - b)
  const marks = bins.flatMap((_, at) => {
    const inside = walls.filter((w) => Math.min(9, Math.floor(w / 10)) === at)
    return inside.length ? [{ at, text: inside.join(', ') }] : []
  })
  const mostTried = Math.max(1, ...c.songs.map((s) => s.attempts))
  return (
    <>
      <Stats>
        <Stat label="발매" value={num(released)} unit="건" />
        <Stat label="트루 엔딩" value={num(c.endings)} unit="곳" note={`기획사의 ${percent(c.endings, c.agencies)}`} />
        <Stat label="가장 높은 벽" value={hardest(c)?.title ?? '—'} note={hardest(c) ? `도전 ${num(hardest(c)!.attempts)}번 중 ${num(hardest(c)!.passed)}번 통과` : '도전 기록이 없습니다'} />
      </Stats>
      <div className="grid">
        <Figure
          span="c8"
          title="곡마다 얼마나 막히나"
          about="이 기간에 4파트를 채워 낸 발매 · 두 막대의 차이가 벽의 높이"
          height={240}
          legend={tries.map((t) => ({ ...t, box: true }))}
          option={bars(songs, tries, { side: true, labels: true })}
          empty={c.songs.every((s) => !s.attempts) && '이 기간에 4파트로 낸 발매가 없습니다.'}
          table={() => ({ heads: ['곡', '도전', '통과', '통과율'], rows: c.songs.map((s) => [`${s.genre} ${s.order}. ${s.title}`, s.attempts, s.passed, percent(s.passed, s.attempts)]) })}
        />
        <Figure
          span="c4"
          title="해금한 기획사"
          about={`전체 ${num(c.agencies)}곳 중`}
          height={263}
          option={ranking(songs, c.songs.map((s) => s.unlocked), { exact: (v) => `${num(v)}곳` })}
          table={() => ({ heads: ['곡', '기획사', '비율'], rows: c.songs.map((s) => [`${s.genre} ${s.order}. ${s.title}`, s.unlocked, percent(s.unlocked, c.agencies)]) })}
        />
        <Module span="c12" title="곡별 해금" about="도전은 이 기간에 4파트를 채워 그 곡을 목표로 낸 발매입니다" flush>
          <Table
            rows={c.songs}
            rowKey={(s) => s.id}
            columns={[
              { head: '장르', cell: (s) => s.genre },
              { head: '곡', cell: (s) => <>{s.order}. {s.title}</> },
              { head: '기준 평점', num: true, cell: (s) => s.requiredScore },
              { head: '기준 매출', num: true, cell: (s) => num(s.requiredRevenue) },
              { head: '도전', num: true, width: 110, cell: (s) => <Measure share={s.attempts / mostTried}>{num(s.attempts)}</Measure> },
              { head: '통과율', num: true, cell: (s) => (s.attempts >= 10 && s.passed / s.attempts < 0.2 ? <Tag tone="warn">{percent(s.passed, s.attempts)}</Tag> : percent(s.passed, s.attempts)) },
              { head: '해금한 기획사', width: 180, cell: (s) => (
                <div className="row" style={{ flexWrap: 'nowrap' }}>
                  <div className="bar" style={{ flex: 1 }}><i style={{ width: (100 * s.unlocked) / Math.max(1, c.agencies) + '%' }} /></div>
                  <span className="num">{percent(s.unlocked, c.agencies)}</span>
                </div>
              ) },
            ]}
          />
        </Module>
        <Figure
          span="c6"
          title="장르별 발매"
          legend={genreSeries.map((g) => ({ ...g, box: true }))}
          option={bars(dates.map(day), genreSeries)}
          empty={!released && '이 기간에 발매한 곡이 없습니다.'}
          table={() => ({ heads: ['날짜', ...genres], rows: dates.map((d, i) => [day(d), ...genreSeries.map((g) => g.values[i]!)]).reverse() })}
        />
        <Figure
          span="c6"
          title="평점 분포"
          about="점선은 그 구간에 있는 곡의 해금 기준 평점"
          height={247}
          option={bars(bins, [{ name: '발매', color: SERIES[0]!, values: c.scores }], { marks })}
          empty={!released && '이 기간에 발매한 곡이 없습니다.'}
          table={() => ({ heads: ['평점', '발매'], rows: bins.map((b, i) => [b, c.scores[i]!]) })}
        />
        <Figure
          span="c4"
          title="채운 파트 수"
          option={ranking(c.parts.map((p) => p.label), c.parts.map((p) => p.count))}
          height={190}
          empty={!c.parts.length && '이 기간에 발매한 곡이 없습니다.'}
          table={() => ({ heads: ['파트', '발매'], rows: c.parts.map((p) => [p.label, p.count]) })}
        />
        <Figure
          span="c4"
          title="시설 레벨"
          about="기획사 수"
          height={167}
          legend={levels.map((l) => ({ ...l, box: true }))}
          option={bars(rooms.map(room), levels)}
          table={() => ({ heads: ['방', ...levels.map((l) => l.name)], rows: rooms.map((r, i) => [room(r), ...levels.map((l) => l.values[i]!)]) })}
        />
        <Figure
          span="c4"
          title="아티스트 등급"
          about="지금 소속된 사람"
          option={ranking(c.grades.map((g) => g.label), c.grades.map((g) => g.count), { exact: (v) => num(v) + '명' })}
          height={190}
          empty={!c.grades.length && '영입한 아티스트가 없습니다.'}
          table={() => ({ heads: ['등급', '아티스트'], rows: c.grades.map((g) => [g.label, g.count]) })}
        />
        <Figure
          span="c6"
          title="일감 횟수"
          option={ranking(c.gigs.map((g) => gigKind(g.kind)), c.gigs.map((g) => g.count), { exact: (v) => num(v) + '번' })}
          height={130}
          empty={!c.gigs.length && '이 기간에 한 일감이 없습니다.'}
          table={() => ({ heads: ['종류', '횟수', '지급'], rows: c.gigs.map((g) => [gigKind(g.kind), g.count, g.paid]) })}
        />
        <Figure
          span="c6"
          title="일감 한 번의 보수"
          about="평균"
          option={ranking(c.gigs.map((g) => gigKind(g.kind)), c.gigs.map((g) => (g.count ? g.paid / g.count : 0)))}
          height={130}
          empty={!c.gigs.length && '이 기간에 한 일감이 없습니다.'}
          table={() => ({ heads: ['종류', '평균 보수'], rows: c.gigs.map((g) => [gigKind(g.kind), g.count ? g.paid / g.count : 0]) })}
        />
      </div>
    </>
  )
}

const hardest = (c: ContentData) => c.songs.filter((s) => s.attempts >= 5).sort((a, b) => a.passed / a.attempts - b.passed / b.attempts)[0]
