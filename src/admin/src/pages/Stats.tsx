import { useEffect, useState } from 'react'
import { api, ApiError, fmt, type Stats as StatsData } from '../api'

export default function Stats() {
  const [days, setDays] = useState(7)
  const [data, setData] = useState<StatsData | null>(null)
  const [error, setError] = useState('')

  useEffect(() => {
    setError('')
    api.stats(days).then(setData, (err) => setError(err instanceof ApiError ? err.message : '서버에 연결할 수 없습니다.'))
  }, [days])

  if (error) return <p className="error">{error}</p>
  if (!data) return <p className="muted">불러오는 중…</p>
  const peak = Math.max(1, ...data.days.map((d) => d.dau))

  return (
    <div>
      <div className="row">
        <span>
          전체 유저 <strong>{fmt.number(data.totalUsers)}</strong> · 기획사 <strong>{fmt.number(data.totalAgencies)}</strong>
        </span>
        <span className="spacer" />
        {[7, 14, 30].map((n) => (
          <button key={n} className={days === n ? 'tab active' : 'tab'} onClick={() => setDays(n)}>
            {n}일
          </button>
        ))}
      </div>

      <h3>DAU (하루 1번 남기는 로그인 기록 기준)</h3>
      <div className="bars">
        {data.days.map((d) => (
          <div key={d.date} className="bar" title={`${d.date} DAU ${d.dau}`}>
            <div className="fill" style={{ height: `${(d.dau / peak) * 100}%` }} />
            <span>{d.date.slice(5)}</span>
          </div>
        ))}
      </div>

      <table>
        <thead>
          <tr>
            <th>날짜</th>
            <th className="num">DAU</th>
            <th className="num">신규 가입</th>
            <th className="num">발매</th>
            <th className="num">재화 발행</th>
            <th className="num">재화 소모</th>
            <th className="num">경매 낙찰</th>
            <th className="num">평균 낙찰가</th>
            <th className="num">최고 낙찰가</th>
          </tr>
        </thead>
        <tbody>
          {[...data.days].reverse().map((d) => (
            <tr key={d.date}>
              <td>{d.date}</td>
              <td className="num">{fmt.number(d.dau)}</td>
              <td className="num">{fmt.number(d.newUsers)}</td>
              <td className="num">{fmt.number(d.releases)}</td>
              <td className="num plus">{fmt.number(d.currencyIssued)}</td>
              <td className="num minus">{fmt.number(d.currencySpent)}</td>
              <td className="num">{fmt.number(d.auctionsWon)}</td>
              <td className="num">{fmt.number(d.auctionAveragePrice)}</td>
              <td className="num">{fmt.number(d.auctionTopPrice)}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <p className="muted">재화 발행은 원장의 + 합계 (발매 수익 · 우편 수령 · 일감 보수 등), 소모는 − 합계 (제작비 · 입찰 묶음 · 회수 등)입니다.</p>
    </div>
  )
}
