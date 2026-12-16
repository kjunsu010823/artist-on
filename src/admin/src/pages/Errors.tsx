import { useQuery } from '@tanstack/react-query'
import { useMemo, useState } from 'react'
import { get } from '../lib/api'
import { ago, dateTime, hhmm, num } from '../lib/format'
import type { Problem } from '../lib/types'
import { bars, CRIT, Figure, WARN } from '../ui/charts'
import { Load, Module, Page, Spark, Stat, Stats, Table, Tag } from '../ui/kit'

export default function Errors() {
  const [picked, setPicked] = useState<string | null>(null)
  const errors = useQuery({ queryKey: ['errors'], queryFn: () => get<Problem[]>('/ops/errors'), refetchInterval: 10_000 })
  return (
    <Page title="오류" about="서버 로그의 경고와 오류를 같은 원인끼리 묶었습니다. 요청 번호는 앱이 받은 X-Request-Id와 같습니다.">
      <Load query={errors}>
        {(rows) => {
          const problem = rows.find((p) => p.id === picked) ?? rows[0]
          return (
            <>
              <Summary rows={rows} />
              <div className="grid">
                {rows.length > 0 && <PerMinute rows={rows} />}
                <Module span={problem ? 'c6' : 'c12'} title="원인별 묶음" flush>
                  <Table<Problem>
                    rows={rows}
                    rowKey={(p) => p.id}
                    empty="서버가 켜진 뒤 경고나 오류가 없습니다."
                    onPick={(p) => setPicked(p.id)}
                    picked={(p) => p.id === problem?.id}
                    columns={[
                      { head: '수준', cell: (p) => <Tag tone={p.level === 'ERROR' ? 'crit' : 'warn'}>{p.level === 'ERROR' ? '오류' : '경고'}</Tag> },
                      { head: '내용', cell: (p) => <>{p.title}<p className="mono small muted">{p.where}</p></> },
                      { head: '최근 1시간', width: 110, cell: (p) => <Spark values={p.perMinute} /> },
                      { head: '횟수', num: true, cell: (p) => num(p.count) },
                      { head: '마지막', num: true, cell: (p) => ago(p.lastAt) },
                    ]}
                  />
                </Module>
                {problem && (
                  <Module span="c6" title={problem.title}>
                    <dl className="defs" style={{ marginBottom: 14 }}>
                      <dt>위치</dt>
                      <dd className="mono">{problem.where}</dd>
                      <dt>처음 · 마지막</dt>
                      <dd>
                        {dateTime(problem.firstAt)} · {dateTime(problem.lastAt)}
                      </dd>
                    </dl>
                    {problem.stack && <pre>{problem.stack}</pre>}
                    <h3 style={{ fontSize: 13, margin: '16px 0 6px' }}>최근 발생</h3>
                    <ul style={{ display: 'grid', gap: 8 }}>
                      {problem.recent.map((r, i) => (
                        <li key={i}>
                          <span className="mono small muted">
                            {dateTime(r.at)} {r.requestId}
                          </span>
                          <p>{r.message}</p>
                        </li>
                      ))}
                    </ul>
                  </Module>
                )}
              </div>
            </>
          )
        }}
      </Load>
    </Page>
  )
}

const lastHour = (rows: Problem[], level: Problem['level']) => rows.filter((p) => p.level === level).reduce((s, p) => s + p.perMinute.reduce((a, b) => a + b, 0), 0)

function Summary({ rows }: { rows: Problem[] }) {
  const newest = [...rows].sort((a, b) => b.firstAt.localeCompare(a.firstAt))[0]
  const errors = lastHour(rows, 'ERROR')
  return (
    <Stats>
      <Stat label="1시간 오류" value={<span className={errors ? 'down' : undefined}>{num(errors)}</span>} unit="번" note={`원인 ${rows.filter((p) => p.level === 'ERROR').length}가지`} />
      <Stat label="1시간 경고" value={num(lastHour(rows, 'WARN'))} unit="번" note={`원인 ${rows.filter((p) => p.level === 'WARN').length}가지`} />
      <Stat label="마지막으로 처음 생긴 원인" value={newest ? ago(newest.firstAt) : '—'} note={newest?.title.slice(0, 40)} />
    </Stats>
  )
}

/** Both levels carry their status color here; the legend names them, so the color never stands alone. */
function PerMinute({ rows }: { rows: Problem[] }) {
  const length = rows[0]?.perMinute.length ?? 60
  const { names, series } = useMemo(() => {
    const now = Date.now()
    const sum = (level: Problem['level']) => Array.from({ length }, (_, i) => rows.reduce((s, p) => s + (p.level === level ? (p.perMinute[i] ?? 0) : 0), 0))
    return {
      names: Array.from({ length }, (_, i) => hhmm(now - (length - 1 - i) * 60_000)),
      series: [
        { name: '오류', color: CRIT, values: sum('ERROR') },
        { name: '경고', color: WARN, values: sum('WARN') },
      ],
    }
  }, [rows])
  return (
    <Figure
      span="c12"
      title="분마다 생긴 경고와 오류"
      about="최근 1시간"
      height={170}
      empty={series.every((s) => s.values.every((v) => !v)) && '최근 1시간에 경고나 오류가 없습니다.'}
      legend={series.map((s) => ({ ...s, box: true }))}
      option={useMemo(() => bars(names, series, { dense: true, format: num }), [names, series])}
      table={() => ({ heads: ['시각', '오류', '경고'], rows: names.map((n, i) => [n, series[0]!.values[i]!, series[1]!.values[i]!]).reverse() })}
    />
  )
}
