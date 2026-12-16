import { useQuery } from '@tanstack/react-query'
import { Award, Ban, Disc3, Dumbbell, Gavel, Hammer, HandCoins, LogIn, Mail, Music, Wallet, type LucideIcon } from 'lucide-react'
import { useMemo, useState } from 'react'
import { useParams } from 'react-router'
import { RiskRow } from './Risks'
import SanctionDialog from './SanctionDialog'
import { SessionTable } from './Sessions'
import { StatusTag } from './Users'
import { get, post } from '../lib/api'
import { ago, artistStatus, dateTime, num, provider, RANKS, reason, room, sanctionKind, signed } from '../lib/format'
import { queryClient } from '../lib/query'
import type { Dossier, Item, PlayerDetail, PlaySession } from '../lib/types'
import { Figure, SERIES, timeLines } from '../ui/charts'
import { ActionDialog, Field, Load, Module, Page, Stat, Stats, Table, Tag, toast, useCan } from '../ui/kit'

const MOMENT: Record<string, [string, LucideIcon]> = {
  LOGIN: ['접속', LogIn],
  RELEASE: ['발매', Disc3],
  UNLOCK: ['해금', Music],
  ENDING: ['엔딩', Award],
  GIG: ['일감', HandCoins],
  TRAINING: ['훈련', Dumbbell],
  FACILITY: ['시설', Hammer],
  AUCTION_WON: ['낙찰', Gavel],
  SANCTION: ['제재', Ban],
  GRANT: ['지급·회수', Wallet],
  MAIL: ['우편', Mail],
}

export default function User() {
  const { id } = useParams()
  const canOperate = useCan('OPERATOR')
  const [open, setOpen] = useState<'money' | 'item' | 'sanction' | null>(null)
  const detail = useQuery({ queryKey: ['user', id], queryFn: () => get<PlayerDetail>('/users/' + id), refetchInterval: 15_000 })
  const dossier = useQuery({ queryKey: ['dossier', id], queryFn: () => get<Dossier>('/ops/players/' + id), refetchInterval: 15_000 })
  const u = detail.data?.user
  return (
    <Page
      title={u ? (u.agencyName ?? '기획사 없음') : '유저 ' + id}
      about={
        u && (
          <span className="row" style={{ marginTop: 4 }}>
            <StatusTag status={u.status} />
            <span className="mono">유저 {u.userId}</span>
            <span>{provider(u.provider)}</span>
            <span>마지막 활동 {ago(dossier.data?.lastSeenAt ?? u.lastLoginAt)}</span>
          </span>
        )
      }
      tools={
        u &&
        canOperate && (
          <>
            {u.agencyId && (
              <>
                <button className="btn" onClick={() => setOpen('money')}>
                  재화 지급·회수
                </button>
                <button className="btn" onClick={() => setOpen('item')}>
                  아이템 지급·회수
                </button>
              </>
            )}
            <button className="btn danger" onClick={() => setOpen('sanction')}>
              제재
            </button>
          </>
        )
      }
    >
      <Load query={detail}>{(d) => <Load query={dossier}>{(x) => <Body d={d} x={x} />}</Load>}</Load>
      {open === 'money' && u && <MoneyDialog userId={u.userId} balance={u.currency ?? 0} onClose={() => setOpen(null)} />}
      {open === 'item' && u && <ItemDialog userId={u.userId} onClose={() => setOpen(null)} />}
      {open === 'sanction' && u && <SanctionDialog userId={u.userId} name={u.agencyName} status={u.status} onClose={() => setOpen(null)} />}
    </Page>
  )
}

function Body({ d, x }: { d: PlayerDetail; x: Dossier }) {
  const u = d.user
  const balance = useMemo(() => timeLines(x.balances.map((b) => b.at), [{ name: '잔액', color: SERIES[0]!, values: x.balances.map((b) => b.balance), area: true }], { exact: num }), [x])
  return (
    <>
      <Stats>
        <Stat label="재화" value={num(u.currency)} note={`번 돈 ${num(x.earned)} · 쓴 돈 ${num(x.spent)}`} />
        <Stat label="기획사 레벨" value={u.level ?? '—'} note={`경험치 ${num(x.exp)}`} />
        <Stat label="발매" value={num(d.releases)} unit="건" />
        <Stat label="해금" value={d.unlockedSongs + '/6'} note={x.endingAt ? `트루 엔딩 ${dateTime(x.endingAt)}` : '트루 엔딩 전'} />
        <Stat label="시설" value={x.rooms.length ? x.rooms.map((r) => r.level).join('·') : '—'} note={x.rooms.map((r) => room(r.type)).join(' · ')} />
        <Stat label="받지 않은 우편" value={num(d.unclaimedMail)} unit="통" note={`가입 ${dateTime(u.createdAt)}`} />
      </Stats>
      {x.risks.length > 0 && (
        <div className="grid" style={{ marginBottom: 14 }}>
          <Module title="이상 행위" lit={x.risks.some((r) => r.status === 'OPEN')} flush>
            {x.risks.map((r) => (
              <RiskRow key={r.id} risk={r} hideUser />
            ))}
          </Module>
        </div>
      )}
      <div className="grid">
        <Figure
          span="c8"
          title="잔액 변화"
          about="최근 300건"
          option={balance}
          empty={!x.balances.length && '재화 기록이 없습니다.'}
          table={() => ({ heads: ['시각', '사유', '변화', '잔액'], rows: x.balances.map((b) => [dateTime(b.at), reason(b.reason), b.delta, b.balance]).reverse() })}
        />
        <Module span="c4" title="접속한 날" about="최근 17주">
          <LoginDays days={x.loginDays} />
          <p className="small soft" style={{ marginTop: 12 }}>
            {x.loginDays.length}일 접속 · 마지막 {x.loginDays[0] ?? '—'}
          </p>
        </Module>
        <Module span="c12" title="소속 아티스트" about={`${x.artists.length}명 · 진한 파랑은 지금 랭크, 옅은 파랑은 성장 한계`}>
          {x.artists.length ? (
            <div className="artists">
              {x.artists.map((a) => (
                <article className="artist" key={a.id}>
                  <header>
                    <b>{a.name}</b>
                    <Tag tone={a.grade === 'S' ? 'lit' : 'plain'}>{a.grade}</Tag>
                    <span className="small muted" style={{ marginLeft: 'auto' }}>
                      {artistStatus(a.status)}
                    </span>
                  </header>
                  <div>
                    {a.skills.map((s) => (
                      <div className="ranks" key={s.session} title={`${s.session} ${RANKS[s.rank]} (경험치 ${num(s.exp)}, 한계 ${RANKS[s.limitRank]})`}>
                        <span className="soft">{s.session}</span>
                        {[1, 2, 3].map((r) => (
                          <i key={r} className={s.rank >= r ? 'have' : s.limitRank >= r ? 'reach' : undefined} />
                        ))}
                      </div>
                    ))}
                  </div>
                </article>
              ))}
            </div>
          ) : (
            <p className="muted">아직 영입한 아티스트가 없습니다.</p>
          )}
        </Module>
        <RecentSessions userId={u.userId} />
        <Module span="c7" title="있었던 일" flush>
          {x.timeline.length ? (
            <ul className="timeline tall">
              {x.timeline.map((m, i) => {
                const [text, Icon] = MOMENT[m.kind] ?? [m.kind, LogIn]
                return (
                  <li key={i}>
                    <span className="mono small muted">{dateTime(m.at).slice(6)}</span>
                    <Icon aria-hidden />
                    <span>
                      <span className="muted">{text}</span> {m.title} <span className="small muted">{m.detail}</span>
                    </span>
                    <span className={'mono ' + ((m.amount ?? 0) < 0 ? 'down' : 'up')}>{m.amount ? signed(m.amount) : ''}</span>
                  </li>
                )
              })}
            </ul>
          ) : (
            <div className="empty">아직 한 일이 없습니다.</div>
          )}
        </Module>
        <Module span="c5" title="재화 원장" flush>
          <Table
            tall
            rows={d.ledger}
            rowKey={(l) => l.id}
            columns={[
              { head: '시각', cell: (l) => <span className="mono small">{dateTime(l.at).slice(6)}</span> },
              { head: '사유', cell: (l) => reason(l.reason) },
              { head: '변화', num: true, cell: (l) => <span className={l.delta < 0 ? 'down' : 'up'}>{signed(l.delta)}</span> },
              { head: '잔액', num: true, cell: (l) => num(l.balanceAfter) },
            ]}
          />
        </Module>
        <Module span="c7" title="운영자가 한 일" flush>
          <Table
            rows={d.audits}
            rowKey={(a) => a.id}
            empty="지급하거나 회수한 적이 없습니다."
            columns={[
              { head: '시각', cell: (a) => <span className="mono small">{dateTime(a.createdAt)}</span> },
              { head: '처리', cell: (a) => `${a.action === 'GRANT' ? '지급' : '회수'} ${a.itemName ? `${a.itemName} ${num(a.itemQty)}개` : num(Math.abs(a.currencyDelta))}` },
              { head: '전 → 후', num: true, cell: (a) => `${num(a.beforeValue)} → ${num(a.afterValue)}` },
              { head: '사유', cell: (a) => a.reason },
              { head: '운영자', cell: (a) => a.adminLoginId },
            ]}
          />
        </Module>
        <Module span="c5" title="제재 이력" flush>
          <Table
            rows={d.sanctions}
            rowKey={(s) => s.id}
            empty="제재한 적이 없습니다."
            columns={[
              { head: '종류', cell: (s) => sanctionKind(s.kind) },
              { head: '사유', cell: (s) => <>{s.reason}<p className="small muted">{s.adminLoginId} · {dateTime(s.createdAt)}</p></> },
              { head: '끝', num: true, cell: (s) => (s.endsAt ? dateTime(s.endsAt) : '—') },
            ]}
          />
        </Module>
        {d.items.length > 0 && (
          <Module span="c5" title="가진 아이템" flush>
            <Table
              rows={d.items}
              rowKey={(i) => i.itemId}
              columns={[
                { head: '아이템', cell: (i) => i.name },
                { head: '코드', cell: (i) => <span className="mono small">{i.code}</span> },
                { head: '수량', num: true, cell: (i) => num(i.quantity) },
              ]}
            />
          </Module>
        )}
      </div>
    </>
  )
}

/** How the player played lately. Support starts here: what they saw before they wrote in. */
function RecentSessions({ userId }: { userId: number }) {
  const sessions = useQuery({ queryKey: ['sessions', 'user', userId], queryFn: () => get<PlaySession[]>(`/ops/sessions?userId=${userId}&limit=8`), refetchInterval: 15_000 })
  return (
    <Module span="c12" title="최근 플레이" about="줄을 누르면 화면과 버튼을 처음부터 다시 봅니다" flush>
      <Load query={sessions}>{(rows) => <SessionTable rows={rows} hideUser empty="앱이 보낸 플레이 기록이 없습니다." />}</Load>
    </Module>
  )
}

function LoginDays({ days }: { days: string[] }) {
  const on = new Set(days)
  const end = new Date()
  // Columns are weeks starting on Monday; the last column is this week.
  const weekday = (end.getDay() + 6) % 7
  const cells = Array.from({ length: 16 * 7 + weekday + 1 }, (_, i) => {
    const d = new Date(end.getFullYear(), end.getMonth(), end.getDate() - (16 * 7 + weekday) + i)
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
  })
  return (
    <div className="days" role="img" aria-label={`최근 17주 중 ${cells.filter((c) => on.has(c)).length}일 접속`}>
      {cells.map((c) => (
        <i key={c} className={on.has(c) ? 'on' : undefined} title={c + (on.has(c) ? ' 접속' : '')} />
      ))}
    </div>
  )
}

const refresh = () =>
  Promise.all(['user', 'dossier', 'search', 'risks'].map((key) => queryClient.invalidateQueries({ queryKey: [key] })))

function MoneyDialog({ userId, balance, onClose }: { userId: number; balance: number; onClose: () => void }) {
  const [kind, setKind] = useState<'grant' | 'revoke'>('grant')
  const [amount, setAmount] = useState('')
  const [why, setWhy] = useState('')
  const after = balance + (kind === 'grant' ? 1 : -1) * Number(amount || 0)
  return (
    <ActionDialog
      title="재화 지급·회수"
      action={kind === 'grant' ? '지급' : '회수'}
      danger={kind === 'revoke'}
      onClose={onClose}
      run={async () => {
        await post(`/users/${userId}/${kind}`, { amount: Number(amount), reason: why })
        await refresh()
        toast(`${num(Number(amount))} 재화를 ${kind === 'grant' ? '우편으로 지급' : '회수'}했습니다.`)
      }}
    >
      <Direction value={kind} onChange={setKind} />
      <Field label="금액" hint={kind === 'grant' ? `유저가 우편을 받으면 잔액이 ${num(after)}이 됩니다.` : `지금 잔액 ${num(balance)} → ${num(after)}`}>
        <input type="number" min={1} max={1_000_000} required value={amount} onChange={(e) => setAmount(e.target.value)} />
      </Field>
      <Field label="사유" hint="감사 로그에 남습니다.">
        <input maxLength={500} required value={why} onChange={(e) => setWhy(e.target.value)} />
      </Field>
    </ActionDialog>
  )
}

function Direction({ value, onChange }: { value: 'grant' | 'revoke'; onChange: (v: 'grant' | 'revoke') => void }) {
  return (
    <div className="row">
      {(['grant', 'revoke'] as const).map((k) => (
        <label className="check" key={k}>
          <input type="radio" name="direction" checked={value === k} onChange={() => onChange(k)} /> {k === 'grant' ? '지급' : '회수'}
        </label>
      ))}
    </div>
  )
}

function ItemDialog({ userId, onClose }: { userId: number; onClose: () => void }) {
  const items = useQuery({ queryKey: ['items'], queryFn: () => get<Item[]>('/items') })
  const [kind, setKind] = useState<'grant' | 'revoke'>('grant')
  const [itemId, setItemId] = useState('')
  const [quantity, setQuantity] = useState('1')
  const [why, setWhy] = useState('')
  return (
    <ActionDialog
      title="아이템 지급·회수"
      action={kind === 'grant' ? '지급' : '회수'}
      danger={kind === 'revoke'}
      onClose={onClose}
      run={async () => {
        await post(`/users/${userId}/${kind}-item`, { itemId: Number(itemId), quantity: Number(quantity), reason: why })
        await refresh()
        toast(`아이템을 ${kind === 'grant' ? '지급' : '회수'}했습니다.`)
      }}
    >
      <Direction value={kind} onChange={setKind} />
      <Field label="아이템" hint={items.data?.length === 0 && '등록된 아이템이 없습니다. 아이템 화면에서 먼저 등록하세요.'}>
        <select required value={itemId} onChange={(e) => setItemId(e.target.value)}>
          <option value="">고르세요</option>
          {items.data?.map((i) => (
            <option key={i.id} value={i.id}>
              {i.name} ({i.code})
            </option>
          ))}
        </select>
      </Field>
      <Field label="수량">
        <input type="number" min={1} max={10_000} required value={quantity} onChange={(e) => setQuantity(e.target.value)} />
      </Field>
      <Field label="사유" hint="감사 로그에 남습니다.">
        <input maxLength={500} required value={why} onChange={(e) => setWhy(e.target.value)} />
      </Field>
    </ActionDialog>
  )
}
