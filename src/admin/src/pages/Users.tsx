import { useEffect, useState, type FormEvent } from 'react'
import { api, ApiError, can, fmt, label, type Detail, type Item, type Role, type Sanction, type UserRow } from '../api'

export default function Users({ role }: { role: Role }) {
  const [query, setQuery] = useState('')
  const [rows, setRows] = useState<UserRow[]>([])
  const [selected, setSelected] = useState<number | null>(null)
  const [error, setError] = useState('')

  async function search(e?: FormEvent) {
    e?.preventDefault()
    setError('')
    try {
      setRows(await api.searchUsers(query))
    } catch (err) {
      setError(message(err))
    }
  }

  useEffect(() => {
    void search()
    // first load lists the newest users
  }, [])

  return (
    <div className="split">
      <section>
        <form className="row" onSubmit={search}>
          <input
            placeholder="유저 번호 또는 기획사 이름"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
          />
          <button className="primary">검색</button>
        </form>
        {error && <p className="error">{error}</p>}
        <table>
          <thead>
            <tr>
              <th>유저</th>
              <th>기획사</th>
              <th>상태</th>
              <th className="num">재화</th>
              <th>마지막 접속</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((u) => (
              <tr key={u.userId} className={selected === u.userId ? 'picked' : ''} onClick={() => setSelected(u.userId)}>
                <td>
                  #{u.userId} · {label.provider[u.provider]}
                </td>
                <td>{u.agencyName ?? '—'}</td>
                <td>
                  <span className={'badge ' + u.status}>{label.status[u.status]}</span>
                </td>
                <td className="num">{fmt.number(u.currency)}</td>
                <td>{fmt.time(u.lastLoginAt)}</td>
              </tr>
            ))}
            {rows.length === 0 && (
              <tr>
                <td colSpan={5} className="muted">
                  결과가 없습니다.
                </td>
              </tr>
            )}
          </tbody>
        </table>
      </section>
      <section>
        {selected === null ? (
          <p className="muted">유저를 고르면 상세와 처리 이력이 보입니다.</p>
        ) : (
          <UserDetail key={selected} userId={selected} role={role} onChanged={() => void search()} />
        )}
      </section>
    </div>
  )
}

function UserDetail({ userId, role, onChanged }: { userId: number; role: Role; onChanged: () => void }) {
  const [detail, setDetail] = useState<Detail | null>(null)
  const [error, setError] = useState('')

  async function load() {
    try {
      setDetail(await api.user(userId))
    } catch (err) {
      setError(message(err))
    }
  }

  useEffect(() => {
    void load()
  }, [userId])

  if (error) return <p className="error">{error}</p>
  if (!detail) return <p className="muted">불러오는 중…</p>
  const u = detail.user
  const refresh = () => {
    void load()
    onChanged()
  }

  return (
    <div className="detail">
      <h2>
        #{u.userId} {u.agencyName ?? '(기획사 없음)'} <span className={'badge ' + u.status}>{label.status[u.status]}</span>
      </h2>
      <dl>
        <dt>로그인</dt>
        <dd>{label.provider[u.provider]}</dd>
        <dt>가입 · 마지막 접속</dt>
        <dd>
          {fmt.time(u.createdAt)} · {fmt.time(u.lastLoginAt)}
        </dd>
        <dt>기획사 레벨 · 재화</dt>
        <dd>
          Lv.{u.level ?? '—'} · {fmt.number(u.currency)}
        </dd>
        <dt>아티스트 · 발매 · 해금</dt>
        <dd>
          {detail.artists}명 · {detail.releases}건 · {detail.unlockedSongs}곡
          {detail.trueEndingAt && ` · 진엔딩 ${fmt.time(detail.trueEndingAt)}`}
        </dd>
        <dt>받지 않은 우편</dt>
        <dd>{detail.unclaimedMail}건</dd>
      </dl>

      {can.operate(role) && u.agencyId && <MoneyForm userId={userId} onDone={refresh} />}
      {can.operate(role) && u.agencyId && <ItemForm userId={userId} onDone={refresh} />}

      <h3>보유 아이템</h3>
      {detail.items.length === 0 ? (
        <p className="muted">없음</p>
      ) : (
        <table>
          <tbody>
            {detail.items.map((i) => (
              <tr key={i.itemId}>
                <td>{i.name}</td>
                <td className="muted">{i.code}</td>
                <td className="num">{fmt.number(i.quantity)}개</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      {can.operate(role) && <SanctionForm userId={userId} onDone={refresh} />}

      <h3>지급 · 회수 이력</h3>
      <table>
        <thead>
          <tr>
            <th>시각</th>
            <th>처리</th>
            <th className="num">변동</th>
            <th className="num">전 → 후</th>
            <th>사유</th>
            <th>운영자</th>
          </tr>
        </thead>
        <tbody>
          {detail.audits.map((a) => (
            <tr key={a.id}>
              <td>{fmt.time(a.createdAt)}</td>
              <td>
                {a.action === 'GRANT' ? '지급 (우편)' : '회수'}
                {a.itemName && <span className="muted"> · {a.itemName}</span>}
              </td>
              <td className="num">{a.itemName ? `${a.action === 'GRANT' ? '+' : '−'}${a.itemQty}개` : fmt.number(a.currencyDelta)}</td>
              <td className="num">
                {fmt.number(a.beforeValue)} → {fmt.number(a.afterValue)}
              </td>
              <td>{a.reason}</td>
              <td>{a.adminLoginId}</td>
            </tr>
          ))}
        </tbody>
      </table>

      <h3>제재 이력</h3>
      <table>
        <thead>
          <tr>
            <th>시각</th>
            <th>종류</th>
            <th>끝</th>
            <th>사유</th>
            <th>운영자</th>
          </tr>
        </thead>
        <tbody>
          {detail.sanctions.map((s) => (
            <tr key={s.id}>
              <td>{fmt.time(s.createdAt)}</td>
              <td>{label.sanction[s.kind]}</td>
              <td>{fmt.time(s.endsAt)}</td>
              <td>{s.reason}</td>
              <td>{s.adminLoginId}</td>
            </tr>
          ))}
        </tbody>
      </table>

      <h3>재화 변동 (최근 30건)</h3>
      <table>
        <thead>
          <tr>
            <th>시각</th>
            <th>원인</th>
            <th className="num">변동</th>
            <th className="num">잔액</th>
          </tr>
        </thead>
        <tbody>
          {detail.ledger.map((l) => (
            <tr key={l.id}>
              <td>{fmt.time(l.at)}</td>
              <td>
                {l.reason}
                {l.refType && <span className="muted"> · {l.refType} #{l.refId}</span>}
              </td>
              <td className={'num ' + (l.delta < 0 ? 'minus' : 'plus')}>{fmt.number(l.delta)}</td>
              <td className="num">{fmt.number(l.balanceAfter)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

function MoneyForm({ userId, onDone }: { userId: number; onDone: () => void }) {
  const [amount, setAmount] = useState('')
  const [reason, setReason] = useState('')
  const [note, setNote] = useState('')

  async function run(kind: 'grant' | 'revoke') {
    const value = Number(amount)
    if (!Number.isInteger(value) || value < 1 || !reason.trim()) {
      setNote('금액(1 이상)과 사유를 입력해 주세요.')
      return
    }
    const verb = kind === 'grant' ? '우편으로 지급' : '즉시 회수'
    if (!confirm(`${fmt.number(value)} 재화를 ${verb}합니다. 계속할까요?`)) return
    try {
      const audit = kind === 'grant' ? await api.grant(userId, value, reason) : await api.revoke(userId, value, reason)
      setNote(`${verb} 완료: ${fmt.number(audit.beforeValue)} → ${fmt.number(audit.afterValue)}`)
      setAmount('')
      setReason('')
      onDone()
    } catch (err) {
      setNote(message(err))
    }
  }

  return (
    <fieldset>
      <legend>재화 지급 · 회수</legend>
      <div className="row">
        <input type="number" min={1} placeholder="금액" value={amount} onChange={(e) => setAmount(e.target.value)} />
        <input placeholder="사유 (필수)" value={reason} onChange={(e) => setReason(e.target.value)} maxLength={500} />
        <button onClick={() => void run('grant')}>지급 (우편)</button>
        <button className="danger" onClick={() => void run('revoke')}>
          회수 (즉시)
        </button>
      </div>
      {note && <p className="note">{note}</p>}
    </fieldset>
  )
}

function ItemForm({ userId, onDone }: { userId: number; onDone: () => void }) {
  const [items, setItems] = useState<Item[]>([])
  const [itemId, setItemId] = useState('')
  const [quantity, setQuantity] = useState('1')
  const [reason, setReason] = useState('')
  const [note, setNote] = useState('')

  useEffect(() => {
    api.items().then(setItems, (err) => setNote(message(err)))
  }, [])

  async function run(kind: 'grant' | 'revoke') {
    const id = Number(itemId)
    const qty = Number(quantity)
    if (!id || !Number.isInteger(qty) || qty < 1 || !reason.trim()) {
      setNote('아이템 · 수량(1 이상) · 사유를 입력해 주세요.')
      return
    }
    const verb = kind === 'grant' ? '우편으로 지급' : '즉시 회수'
    if (!confirm(`아이템 ${qty}개를 ${verb}합니다. 계속할까요?`)) return
    try {
      const audit = kind === 'grant' ? await api.grantItem(userId, id, qty, reason) : await api.revokeItem(userId, id, qty, reason)
      setNote(`${verb} 완료: ${audit.itemName} ${audit.beforeValue} → ${audit.afterValue}개`)
      setReason('')
      onDone()
    } catch (err) {
      setNote(message(err))
    }
  }

  return (
    <fieldset>
      <legend>아이템 지급 · 회수</legend>
      {items.length === 0 ? (
        <p className="muted">등록된 아이템이 없습니다. 아이템 탭에서 먼저 만드세요.</p>
      ) : (
        <div className="row">
          <select value={itemId} onChange={(e) => setItemId(e.target.value)}>
            <option value="">아이템 선택</option>
            {items.map((i) => (
              <option key={i.id} value={i.id}>
                {i.name} ({i.code})
              </option>
            ))}
          </select>
          <input type="number" min={1} value={quantity} onChange={(e) => setQuantity(e.target.value)} title="수량" />
          <input placeholder="사유 (필수)" value={reason} onChange={(e) => setReason(e.target.value)} maxLength={500} />
          <button onClick={() => void run('grant')}>지급 (우편)</button>
          <button className="danger" onClick={() => void run('revoke')}>
            회수 (즉시)
          </button>
        </div>
      )}
      {note && <p className="note">{note}</p>}
    </fieldset>
  )
}

function SanctionForm({ userId, onDone }: { userId: number; onDone: () => void }) {
  const [kind, setKind] = useState<Sanction['kind']>('WARNING')
  const [days, setDays] = useState('3')
  const [reason, setReason] = useState('')
  const [note, setNote] = useState('')

  async function run() {
    if (!reason.trim()) {
      setNote('사유를 입력해 주세요.')
      return
    }
    if (!confirm(`${label.sanction[kind]} 처리합니다. 계속할까요?`)) return
    try {
      await api.sanction(userId, kind, reason, kind === 'SUSPEND' ? Number(days) : undefined)
      setNote(`${label.sanction[kind]} 처리했습니다.`)
      setReason('')
      onDone()
    } catch (err) {
      setNote(message(err))
    }
  }

  return (
    <fieldset>
      <legend>제재</legend>
      <div className="row">
        <select value={kind} onChange={(e) => setKind(e.target.value as Sanction['kind'])}>
          {(['WARNING', 'SUSPEND', 'BAN', 'LIFT'] as const).map((k) => (
            <option key={k} value={k}>
              {label.sanction[k]}
            </option>
          ))}
        </select>
        {kind === 'SUSPEND' && (
          <input type="number" min={1} max={3650} value={days} onChange={(e) => setDays(e.target.value)} title="일" />
        )}
        <input placeholder="사유 (필수)" value={reason} onChange={(e) => setReason(e.target.value)} maxLength={500} />
        <button className={kind === 'LIFT' ? '' : 'danger'} onClick={() => void run()}>
          처리
        </button>
      </div>
      {note && <p className="note">{note}</p>}
    </fieldset>
  )
}

function message(err: unknown) {
  return err instanceof ApiError ? err.message : '서버에 연결할 수 없습니다.'
}
