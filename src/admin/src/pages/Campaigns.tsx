import { useQuery } from '@tanstack/react-query'
import { Plus } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useSearchParams } from 'react-router'
import { get, post } from '../lib/api'
import { campaignStatus, dateTime, num, percent, provider, toInstant } from '../lib/format'
import { queryClient } from '../lib/query'
import type { Campaign, Item, Segment } from '../lib/types'
import { Measure } from '../ui/gauges'
import { ActionDialog, Dialog, Field, Load, Module, Note, Page, Stat, Stats, Table, Tag, toast, useCan } from '../ui/kit'

export default function Campaigns() {
  const canOperate = useCan('OPERATOR')
  const [params, setParams] = useSearchParams()
  // Other pages hand over who to write to, such as the players who stopped coming.
  const [chosen] = useState(() => (params.get('agencies') ?? '').split(',').filter((x) => /^\d+$/.test(x)).map(Number))
  const [writing, setWriting] = useState(canOperate && chosen.length > 0)
  const [picked, setPicked] = useState<Campaign | null>(null)
  const campaigns = useQuery({
    queryKey: ['campaigns'],
    queryFn: () => get<Campaign[]>('/ops/campaigns'),
    refetchInterval: (q) => (q.state.data?.some((c) => c.status === 'SENDING' || c.status === 'SCHEDULED') ? 3_000 : 60_000),
  })
  return (
    <Page
      title="우편·공지"
      about="조건에 맞는 모든 유저에게 선물 우편이나 알림을 보냅니다. 정해진 시각에 나눠서 보내고, 한 사람에게 두 번 가지 않습니다."
      tools={
        canOperate && (
          <button className="btn main" onClick={() => setWriting(true)}>
            <Plus /> 새로 보내기
          </button>
        )
      }
    >
      {campaigns.data && <Summary rows={campaigns.data} />}
      <Module title="보낸 것과 예약한 것" flush>
        <Load query={campaigns}>
          {(rows) => (
            <Table<Campaign>
              rows={rows}
              rowKey={(c) => c.id}
              empty="아직 보낸 우편이나 공지가 없습니다."
              onPick={setPicked}
              columns={[
                { head: '상태', cell: (c) => <Tag tone={c.status === 'DONE' ? 'good' : c.status === 'SENDING' ? 'lit' : 'plain'}>{campaignStatus(c.status)}</Tag> },
                { head: '종류', cell: (c) => (c.kind === 'MAIL' ? '우편' : '공지') },
                { head: '제목', cell: (c) => c.title },
                { head: '선물', cell: gift },
                { head: '받는 사람', cell: (c) => describeSegment(c.segment) },
                { head: '보냄', num: true, width: 130, cell: (c) => <Measure share={c.sentCount / Math.max(1, c.targetCount)}>{num(c.sentCount)} / {num(c.targetCount)}</Measure> },
                { head: '수령', num: true, width: 130, cell: (c) => (c.claimedCount === undefined ? '—' : <Measure share={c.claimedCount / Math.max(1, c.sentCount)}>{num(c.claimedCount)} ({percent(c.claimedCount, c.sentCount)})</Measure>) },
                { head: '보내는 시각', num: true, cell: (c) => dateTime(c.sendAt) },
                { head: '운영자', cell: (c) => c.author },
              ]}
            />
          )}
        </Load>
      </Module>
      {writing && (
        <WriteDialog
          agencyIds={params.has('agencies') ? chosen : []}
          onClose={() => {
            setWriting(false)
            setParams({}, { replace: true })
          }}
        />
      )}
      {picked && <Detail campaign={campaigns.data?.find((c) => c.id === picked.id) ?? picked} onClose={() => setPicked(null)} />}
    </Page>
  )
}

function Summary({ rows }: { rows: Campaign[] }) {
  const mails = rows.filter((c) => c.kind === 'MAIL')
  const sent = mails.reduce((s, c) => s + c.sentCount, 0)
  const claimed = mails.reduce((s, c) => s + (c.claimedCount ?? 0), 0)
  const next = rows.filter((c) => c.status === 'SCHEDULED').sort((a, b) => a.sendAt.localeCompare(b.sendAt))[0]
  return (
    <Stats>
      <Stat label="보낸 우편" value={num(sent)} unit="통" note={`발송 ${num(mails.filter((c) => c.sentCount).length)}건`} />
      <Stat label="수령한 비율" value={percent(claimed, sent)} note={`${num(claimed)}통 수령`} />
      <Stat label="나눠 준 재화" value={num(mails.reduce((s, c) => s + c.currencyAmount * (c.claimedCount ?? 0), 0))} note="수령한 우편 기준" />
      <Stat label="예약" value={num(rows.filter((c) => c.status === 'SCHEDULED').length)} unit="건" note={next ? `다음 ${dateTime(next.sendAt)}` : '기다리는 발송이 없습니다'} />
    </Stats>
  )
}

const gift = (c: Campaign) =>
  [c.currencyAmount > 0 && `재화 ${num(c.currencyAmount)}`, c.itemName && `${c.itemName} ${num(c.itemQty)}개`].filter(Boolean).join(' · ') || '—'

function describeSegment(json: string) {
  const s = JSON.parse(json || '{}') as Segment
  const parts = [
    s.agencyIds?.length && `기획사 ${s.agencyIds.length}곳`,
    (s.minLevel || s.maxLevel) && `Lv.${s.minLevel ?? 1}~${s.maxLevel ?? 5}`,
    s.provider && provider(s.provider),
    s.activeDays && `${s.activeDays}일 안에 접속`,
    s.inactiveDays && `${s.inactiveDays}일 넘게 안 옴`,
    s.ending !== undefined && s.ending !== null && (s.ending ? '엔딩 봄' : '엔딩 전'),
  ].filter(Boolean)
  return parts.length ? parts.join(', ') : '모두'
}

function Detail({ campaign: c, onClose }: { campaign: Campaign; onClose: () => void }) {
  const canOperate = useCan('OPERATOR')
  const [cancelling, setCancelling] = useState(false)
  if (cancelling)
    return (
      <ActionDialog
        title="예약 취소"
        action="예약 취소"
        danger
        onClose={onClose}
        run={async () => {
          await post(`/ops/campaigns/${c.id}/cancel`)
          await queryClient.invalidateQueries({ queryKey: ['campaigns'] })
          toast('예약을 취소했습니다.')
        }}
      >
        <p>「{c.title}」을 보내지 않습니다.</p>
      </ActionDialog>
    )
  return (
    <Dialog title={c.title} onClose={onClose}>
      <p style={{ whiteSpace: 'pre-wrap' }}>{c.body || <span className="muted">본문 없음</span>}</p>
      <dl className="defs">
        <dt>상태</dt>
        <dd>
          {campaignStatus(c.status)} · {num(c.sentCount)} / {num(c.targetCount)}명
        </dd>
        <dt>선물</dt>
        <dd>{gift(c)}</dd>
        <dt>받는 사람</dt>
        <dd>{describeSegment(c.segment)}</dd>
        <dt>보내는 시각</dt>
        <dd>{dateTime(c.sendAt)}</dd>
        <dt>끝난 시각</dt>
        <dd>{dateTime(c.finishedAt)}</dd>
        <dt>사유</dt>
        <dd>
          {c.reason} <span className="muted">({c.author})</span>
        </dd>
      </dl>
      {c.status === 'SCHEDULED' && canOperate && (
        <div className="row end">
          <button className="btn danger" onClick={() => setCancelling(true)}>
            예약 취소
          </button>
        </div>
      )}
    </Dialog>
  )
}

interface Preview {
  count: number
  sample: string[]
  totalCurrency: number
}

function WriteDialog({ agencyIds, onClose }: { agencyIds: number[]; onClose: () => void }) {
  const items = useQuery({ queryKey: ['items'], queryFn: () => get<Item[]>('/items') })
  const [kind, setKind] = useState<'MAIL' | 'NOTICE'>('MAIL')
  const [title, setTitle] = useState('')
  const [body, setBody] = useState('')
  const [currency, setCurrency] = useState('')
  const [itemId, setItemId] = useState('')
  const [itemQty, setItemQty] = useState('1')
  const [why, setWhy] = useState('')
  const [sendAt, setSendAt] = useState('')
  const [who, setWho] = useState<Segment>(agencyIds.length ? { agencyIds } : {})
  const [sure, setSure] = useState(false)
  const mail = kind === 'MAIL'
  const amount = mail ? Number(currency || 0) : 0

  const [late, setLate] = useState({ segment: who, currencyAmount: amount })
  useEffect(() => {
    const timer = setTimeout(() => setLate({ segment: who, currencyAmount: amount }), 300)
    return () => clearTimeout(timer)
  }, [who, amount])
  const preview = useQuery({ queryKey: ['preview', late], queryFn: () => post<Preview>('/ops/campaigns/preview', late) })
  const set = (next: Segment) => {
    setSure(false)
    setWho({ ...who, ...next })
  }
  const number = (v: string) => (v ? Number(v) : undefined)

  return (
    <ActionDialog
      wide
      title="우편·공지 보내기"
      action={sendAt ? '예약' : `${num(preview.data?.count)}명에게 보내기`}
      disabled={!sure || !preview.data?.count}
      onClose={onClose}
      run={async () => {
        await post('/ops/campaigns', {
          kind,
          title,
          body,
          currencyAmount: amount,
          itemId: mail && itemId ? Number(itemId) : undefined,
          itemQty: mail && itemId ? Number(itemQty) : 0,
          segment: who,
          reason: why,
          sendAt: toInstant(sendAt),
        })
        await queryClient.invalidateQueries({ queryKey: ['campaigns'] })
        toast(sendAt ? '예약했습니다.' : '보내기 시작했습니다.')
      }}
    >
      <div className="row">
        {(['MAIL', 'NOTICE'] as const).map((k) => (
          <label className="check" key={k}>
            <input type="radio" name="kind" checked={kind === k} onChange={() => setKind(k)} /> {k === 'MAIL' ? '선물 우편' : '공지 (알림함에 글만)'}
          </label>
        ))}
      </div>
      <Field label="제목">
        <input required maxLength={100} value={title} onChange={(e) => setTitle(e.target.value)} />
      </Field>
      <Field label="내용" hint={`${body.length} / 380자`}>
        <textarea maxLength={380} value={body} onChange={(e) => setBody(e.target.value)} />
      </Field>
      {mail && (
        <div className="two">
          <Field label="재화 (한 사람)">
            <input type="number" min={0} max={1_000_000} value={currency} placeholder="0" onChange={(e) => (setCurrency(e.target.value), setSure(false))} />
          </Field>
          <Field label="아이템">
            <div className="row" style={{ flexWrap: 'nowrap' }}>
              <select value={itemId} onChange={(e) => setItemId(e.target.value)}>
                <option value="">없음</option>
                {items.data?.map((i) => (
                  <option key={i.id} value={i.id}>
                    {i.name}
                  </option>
                ))}
              </select>
              <input style={{ width: 90 }} type="number" min={1} max={10_000} disabled={!itemId} aria-label="아이템 수량" value={itemQty} onChange={(e) => setItemQty(e.target.value)} />
            </div>
          </Field>
        </div>
      )}
      <fieldset style={{ border: '1px solid var(--line)', borderRadius: 6, padding: '10px 14px 14px', margin: 0, display: 'grid', gap: 12 }}>
        <legend className="small soft">받는 사람 (비워 두면 모두, 정지된 계정은 빠짐)</legend>
        <div className="two">
          <Field label="기획사 레벨">
            <div className="row" style={{ flexWrap: 'nowrap' }}>
              <input type="number" min={1} max={5} aria-label="최소 레벨" placeholder="1" onChange={(e) => set({ minLevel: number(e.target.value) })} />
              ~
              <input type="number" min={1} max={5} aria-label="최대 레벨" placeholder="5" onChange={(e) => set({ maxLevel: number(e.target.value) })} />
            </div>
          </Field>
          <Field label="로그인 방식">
            <select onChange={(e) => set({ provider: e.target.value || undefined })}>
              <option value="">모두</option>
              <option value="GUEST">게스트</option>
              <option value="GOOGLE">Google</option>
            </select>
          </Field>
          <Field label="며칠 안에 접속한 유저">
            <input type="number" min={1} max={365} onChange={(e) => set({ activeDays: number(e.target.value) })} />
          </Field>
          <Field label="며칠 넘게 안 온 유저">
            <input type="number" min={1} max={365} onChange={(e) => set({ inactiveDays: number(e.target.value) })} />
          </Field>
          <Field label="트루 엔딩">
            <select onChange={(e) => set({ ending: e.target.value ? e.target.value === 'y' : undefined })}>
              <option value="">모두</option>
              <option value="y">본 유저</option>
              <option value="n">아직인 유저</option>
            </select>
          </Field>
          <Field label="기획사 번호로 고르기" hint="쉼표로 나눠 적습니다.">
            <input
              placeholder="12, 35"
              defaultValue={agencyIds.join(', ')}
              onChange={(e) => {
                const ids = e.target.value.split(/[\s,]+/).filter((x) => /^\d+$/.test(x)).map(Number)
                set({ agencyIds: ids.length ? ids : undefined })
              }}
            />
          </Field>
        </div>
      </fieldset>
      <div className="two">
        <Field label="보내는 시각" hint="비워 두면 바로 보냅니다.">
          <input type="datetime-local" value={sendAt} onChange={(e) => setSendAt(e.target.value)} />
        </Field>
        <Field label="사유" hint="감사 로그에 남습니다.">
          <input required maxLength={500} value={why} onChange={(e) => setWhy(e.target.value)} />
        </Field>
      </div>
      <Note tone={amount > 0 ? 'warn' : 'plain'}>
        {preview.data ? (
          <>
            지금 조건이면 <b>{num(preview.data.count)}명</b>이 받습니다.
            {preview.data.sample.length > 0 && ` ${preview.data.sample.join(', ')}${preview.data.count > preview.data.sample.length ? ' 등' : ''}.`}
            {preview.data.totalCurrency > 0 && (
              <>
                {' '}
                모두 받으면 게임에 재화 <b>{num(preview.data.totalCurrency)}</b>이 새로 풀립니다.
              </>
            )}
          </>
        ) : (
          '받을 사람을 세는 중…'
        )}
      </Note>
      <label className="check">
        <input type="checkbox" checked={sure} onChange={(e) => setSure(e.target.checked)} /> 받는 사람과 내용을 확인했습니다. 보낸 뒤에는 되돌릴 수 없습니다.
      </label>
    </ActionDialog>
  )
}
