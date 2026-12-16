import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { get } from '../lib/api'
import { ago, dateTime, day, dec, ms, num, percent } from '../lib/format'
import type { ClientHealth as Data } from '../lib/types'
import { bars, Figure, OTHER, SERIES, timeLines } from '../ui/charts'
import { Measure } from '../ui/gauges'
import { Load, Module, Note, Page, Segmented, Stat, Stats, Table, Tag } from '../ui/kit'

/** Below this share of sessions without a crash the alert "무사고 세션 비율 낮음" opens. */
const GOAL = 98

export default function ClientHealth() {
  const [days, setDays] = useState(7)
  const health = useQuery({ queryKey: ['client', days], queryFn: () => get<Data>('/ops/client?days=' + days), staleTime: 60_000 })
  return (
    <Page
      title="앱 상태"
      about="서버가 아니라 유저의 휴대폰에서 본 게임입니다. 꺼짐, 끊김, 기다린 시간을 버전과 기기로 나눠 봅니다."
      tools={<Segmented label="기간" value={days} options={[[1, '오늘'], [7, '7일'], [14, '14일'], [30, '30일']]} onChange={setDays} />}
    >
      <Load query={health}>{(h) => (h.sessions ? <Body h={h} /> : <Note>이 기간에 앱이 보낸 기록이 없습니다.</Note>)}</Load>
    </Page>
  )
}

function Body({ h }: { h: Data }) {
  const stable = h.days.map((d) => (d.sessions ? d.crashFree : null))
  const out = [...new Set(h.days.flatMap((d) => Object.keys(d.versions)))].sort()
  const series = out.slice(0, 6).map((v, i) => ({ name: v, color: SERIES[i]!, values: h.days.map((d) => d.versions[v] ?? 0) }))
  if (out.length > 6) series.push({ name: '나머지', color: OTHER, values: h.days.map((d) => out.slice(6).reduce((s, v) => s + (d.versions[v] ?? 0), 0)) })
  return (
    <>
      <Stats>
        <Stat label="무사고 세션" value={<span className={h.crashFree < GOAL ? 'down' : undefined}>{dec(h.crashFree)}</span>} unit="%" note={`목표 ${GOAL}% · 강제 종료 ${num(h.crashes)}번`} />
        <Stat label="앱 예외" value={num(h.exceptions)} unit="번" note={`세션 100번에 ${dec((100 * h.exceptions) / h.sessions)}번`} />
        <Stat label="초당 프레임" value={dec(h.fpsMedian)} unit="장" note={`느린 10%는 ${dec(h.fpsLow)}장 이하`} />
        <Stat label="화면이 얼어붙음" value={dec(h.frozenShare)} unit="%" note="1분씩 쟀을 때 0.7초 넘게 멈춘 비율" />
        <Stat label="켜지는 시간" value={dec(h.startMedian)} unit="초" note={`느린 10%는 ${dec(h.start90)}초 이상`} />
        <Stat label="유저가 기다린 시간" value={ms(h.playerMs)} note={`그중 서버 ${ms(h.serverMs)}, 나머지는 통신`} />
      </Stats>
      <div className="grid">
        <Module span="c7" title="앱에서 난 예외" about="많이 겪은 순서" flush>
          {h.problems.length ? (
            <ul className="problems">
              {h.problems.map((p) => (
                <li key={p.name}>
                  <div>
                    <b>{p.name}</b>
                    <p className="small soft">
                      {p.screens.join(', ')} · {p.versions.join(', ')} · {ago(p.last)}까지
                    </p>
                    {p.detail && (
                      <details>
                        <summary className="small">발생 위치</summary>
                        <pre className="mono small">{p.detail}</pre>
                      </details>
                    )}
                  </div>
                  <span className="num">
                    <b>{num(p.count)}</b>번<span className="small muted"> · {num(p.users)}명</span>
                  </span>
                  <Link className="btn tiny" to={'/sessions/' + p.sampleSession}>
                    겪은 세션 보기
                  </Link>
                </li>
              ))}
            </ul>
          ) : (
            <div className="empty">이 기간에 앱에서 난 예외가 없습니다.</div>
          )}
        </Module>
        <Figure
          span="c5"
          title="무사고 세션"
          about={`강제 종료가 없던 세션의 비율, 목표 ${GOAL}%`}
          height={236}
          option={{
            ...timeLines(h.days.map((d) => d.date), [{ name: '무사고', color: SERIES[0]!, values: stable }, { name: '목표', color: OTHER, values: h.days.map(() => GOAL), dashed: true }], { stamp: 'day', format: (v) => dec(v) + '%', exact: (v) => dec(v) + '%', max: 100 }),
            yAxis: percentAxis(Math.min(GOAL, ...stable.filter((v) => v !== null))),
          }}
          legend={[{ name: '무사고 세션', color: SERIES[0]! }, { name: '목표', color: OTHER }]}
          table={() => ({ heads: ['날짜', '세션', '무사고'], rows: h.days.map((d) => [day(d.date), num(d.sessions), d.sessions ? dec(d.crashFree) + '%' : '—']).reverse() })}
        />
        <Figure
          span="c6"
          title="쓰는 앱 버전"
          about="하루에 접속한 유저 수 · 새 버전이 얼마나 퍼졌는지"
          height={250}
          legend={series.map((s) => ({ ...s, box: true }))}
          option={bars(h.days.map((d) => day(d.date)), series, { exact: (v) => num(v) + '명' })}
          table={() => ({ heads: ['날짜', ...series.map((s) => s.name)], rows: h.days.map((d, i) => [day(d.date), ...series.map((s) => s.values[i]!)]).reverse() })}
        />
        <Figure
          span="c6"
          title="누른 뒤 기다린 시간"
          about="유저가 잰 시간과 서버가 쓴 시간 · 사이의 틈이 통신"
          height={250}
          empty={!h.latency.some((l) => l.player) && '앱이 아직 응답 시간을 보내지 않았습니다.'}
          legend={[{ name: '유저가 기다림', color: SERIES[1]! }, { name: '서버가 씀', color: SERIES[0]! }]}
          option={timeLines(h.latency.map((l) => l.at), [
            { name: '유저가 기다림', color: SERIES[1]!, values: h.latency.map((l) => l.player ?? null) },
            { name: '서버가 씀', color: SERIES[0]!, values: h.latency.map((l) => l.server ?? null), area: true },
          ], { format: ms, exact: ms })}
          table={() => ({ heads: ['시각', '유저 ms', '서버 ms'], rows: h.latency.map((l) => [dateTime(l.at), l.player ?? '—', l.server ?? '—']).reverse() })}
        />
        <Module span="c7" title="화면마다 부드러운 정도" about="띠는 느린 10%부터 빠른 10%까지, 흰 선은 중앙값 · 붉은 쪽은 초당 30장 아래">
          <ul className="ranges">
            {h.screens.map((s) => (
              <li key={s.screen}>
                <span>{s.label}</span>
                <div className="scale-line" role="img" aria-label={`느릴 때 ${dec(s.low)}, 보통 ${dec(s.median)}, 빠를 때 ${dec(s.high)}`} title={`느릴 때 ${dec(s.low)} · 보통 ${dec(s.median)} · 빠를 때 ${dec(s.high)} · ${num(s.samples)}번 잼`}>
                  <i style={{ left: fps(s.low), width: `calc(${fps(s.high)} - ${fps(s.low)})` }} />
                  <u style={{ left: fps(s.median) }} />
                </div>
                <span className="num">
                  {dec(s.median)} <span className={'small ' + (s.frozen > 1.5 * h.frozenShare ? 'down' : 'muted')}>멈춤 {dec(s.frozen)}%</span>
                </span>
              </li>
            ))}
            <li aria-hidden className="small muted">
              <span />
              <div className="row" style={{ justifyContent: 'space-between' }}>
                <span>0</span>
                <span>30</span>
                <span>60</span>
              </div>
              <span />
            </li>
          </ul>
        </Module>
        <div className="c5 stack">
        <Figure
          title="초당 프레임 분포"
          about="화면마다 길어야 1분씩 나눠 잰 평균"
          height={224}
          option={bars(h.fps.map((b) => b.label), [{ name: '잰 횟수', color: SERIES[0]!, values: h.fps.map((b) => b.count) }], { labels: true })}
          table={() => ({ heads: ['초당 프레임', '횟수'], rows: h.fps.map((b) => [b.label, num(b.count)]) })}
        />
        <Module title="버전 비교" flush>
          <Table
            rows={h.versions}
            rowKey={(v) => v.name}
            columns={[
              { head: '버전', cell: (v) => <span className="nowrap">{v.name}</span> },
              { head: '세션', num: true, cell: (v) => num(v.sessions) },
              { head: '무사고', num: true, cell: (v) => <span className={v.crashFree < GOAL ? 'down' : undefined}>{dec(v.crashFree)}%</span> },
              { head: '예외/100', num: true, cell: (v) => dec(v.exceptionsPer100) },
              { head: 'fps', num: true, cell: (v) => dec(v.fps) },
              { head: '켜짐', num: true, cell: (v) => dec(v.startSeconds) + '초' },
            ]}
          />
        </Module>
        </div>
        <Module span="c6" title="기기" flush>
          <Table
            rows={h.devices}
            rowKey={(d) => d.name}
            columns={[
              { head: '기기', cell: (d) => <>{d.name} <span className="small muted nowrap">{d.os}</span></> },
              { head: '세션', num: true, cell: (d) => <Measure share={d.sessions / Math.max(...h.devices.map((x) => x.sessions))}>{num(d.sessions)}</Measure> },
              { head: 'fps', num: true, cell: (d) => <span className={d.fps < 40 ? 'down' : undefined}>{dec(d.fps)}</span> },
              { head: '느린 10%', num: true, cell: (d) => dec(d.fpsLow) },
              { head: '메모리', num: true, cell: (d) => num(d.memoryMb) + 'MB' },
              { head: '강제 종료', num: true, cell: (d) => (d.crashes ? `${num(d.crashes)} (${percent(d.crashes, d.sessions)})` : '0') },
            ]}
          />
        </Module>
        <Module span="c6" title="앱이 받은 실패 응답" about="서버 기록에 남지 않는 연결 실패까지" flush>
          <Table
            rows={h.apiProblems}
            rowKey={(p) => p.route + p.status + p.code}
            empty="실패한 요청이 없습니다."
            columns={[
              { head: '요청', cell: (p) => <span className="mono small">{p.route.replace('/api/v1', '')}</span> },
              { head: '결과', cell: (p) => (p.status === 0 ? <Tag tone="warn">연결 안 됨</Tag> : <Tag tone={p.status >= 500 ? 'crit' : 'plain'}>{p.status}</Tag>) },
              { head: '코드', cell: (p) => <span className="mono small">{p.code}</span> },
              { head: '횟수', num: true, cell: (p) => <Measure share={p.count / Math.max(...h.apiProblems.map((x) => x.count))}>{num(p.count)}</Measure> },
              { head: '유저', num: true, cell: (p) => num(p.users) },
              { head: '기다린 시간', num: true, cell: (p) => ms(p.waitedMs) },
            ]}
          />
        </Module>
      </div>
    </>
  )
}

const fps = (v: number) => Math.max(0, Math.min(100, (100 * v) / 60)) + '%'
/** A crash-free rate lives between 90 and 100; starting at zero would hide every change. */
const percentAxis = (lowest: number) => ({
  type: 'value',
  min: Math.max(0, Math.floor(lowest / 2) * 2 - 2),
  max: 100,
  interval: lowest >= 90 ? 2 : 5,
  axisLabel: { color: '#8a979c', fontSize: 11, formatter: (v: number) => v + '%' },
  splitLine: { lineStyle: { color: '#2d3a42' } },
})
