// The confirmed numbers of docs/02-game-design/economy.md in the shape GET /ops/balance returns. Used by tests.
import type { BalanceValue } from '../lib/types'
import { SESSIONS } from './engine'

const config: Record<string, string> = {
  'agency.start.currency': '600',
  'production.tutorial.seconds': '10',
  'production.cost': '100,180,250,320',
  'production.minutes': '3,4,5,6',
  'score.base': '15',
  'score.rank.bonus': '0,3,6,10',
  'revenue.per.point': '10',
  'agency.revenue.step': '0.05',
  'streak.window.minutes': '20',
  'streak.step': '0.10',
  'streak.max': '0.30',
  'release.artist.exp': '20',
  'artist.rank.exp': '0,120,480,1200',
  'agency.level.exp': '0,100,300,600,1000',
  'training.seconds': '300',
  'training.cost': '50',
  'training.exp': '80',
  'facility.office.capacity': '3,4,6',
  'facility.office.cost': '0,600,1800',
  'facility.office.requiredLevel': '1,2,3',
  'facility.practice.seats': '2,3,4',
  'facility.practice.efficiency': '1.0,1.25,1.5',
  'facility.practice.cost': '0,900,2200',
  'facility.practice.requiredLevel': '1,3,4',
  'facility.studio.booths': '1,1,2',
  'facility.studio.time': '1.0,0.8,0.6',
  'facility.studio.cost': '0,1000,2500',
  'facility.studio.requiredLevel': '1,3,4',
  'artist.first.exp': '210',
  'artist.first.rerolls': '3',
  'artist.recruit.minutes': '30',
  'artist.recruit.refresh.cost': '50',
  'artist.recruit.b.level': '2',
  'artist.recruit.c.exp': '60',
  'artist.recruit.b.exp': '120',
  'artist.recruit.c.cost': '250,300,350,400,400',
  'artist.recruit.b.cost': '450,500,550,600,600',
  'gig.agency.exp': '10',
}

const value = (target: string, label: string, v: string | number): BalanceValue => ({
  spec: { target, group: '', label, unit: '', size: 1, decimal: false, min: 0, max: 1e9, increasing: false, labels: [] },
  value: String(v),
})

export const CONFIRMED: BalanceValue[] = [
  ...Object.entries(config).map(([key, v]) => value('config:' + key, key, v)),
  ...['발라드', 'R&B'].flatMap((genre, g) =>
    [
      [66, 650],
      [78, 900],
      [90, 1050],
    ].flatMap(([score, revenue], i) => [
      value(`song:${g * 3 + i + 1}:required_score`, `${genre} ${i + 1} · 곡 평점`, score!),
      value(`song:${g * 3 + i + 1}:required_revenue`, `${genre} ${i + 1} · 곡 매출`, revenue!),
    ]),
  ),
  value('gig:1:minutes', '알바 시간', 10),
  value('gig:1:pay', '알바 보수', 80),
  ...SESSIONS.flatMap((s, i) =>
    (
      [
        ['행사 대타', 20, 260, 30],
        ['파트 납품', 15, 150, 30],
        ['상위 납품', 25, 480, 60],
      ] as const
    ).flatMap(([name, minutes, pay, exp], k) => {
      const id = 2 + i * 3 + k
      return [
        value(`gig:${id}:minutes`, `${s} ${name} 시간`, minutes),
        value(`gig:${id}:pay`, `${s} ${name} 보수`, pay),
        value(`gig:${id}:exp_gain`, `${s} ${name} 경험치`, exp),
      ]
    }),
  ),
]
