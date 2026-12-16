import { useInfiniteQuery, useQuery } from '@tanstack/react-query'
import { ShieldCheck } from 'lucide-react'
import { useEffect, useMemo, useState } from 'react'
import { get, messageOf } from '../lib/api'
import { dateTime, day, num } from '../lib/format'
import type { AuditDay, AuditEntry, Verification } from '../lib/types'
import { bars, Figure, ranking, SERIES } from '../ui/charts'
import { Dialog, Module, Note, Page, Table } from '../ui/kit'

const ACTIONS: Record<string, string> = {
  GRANT: '지급', REVOKE: '회수',
  SANCTION_WARNING: '경고', SANCTION_SUSPEND: '기간 정지', SANCTION_BAN: '영구 정지', SANCTION_LIFT: '정지 해제',
  CHANNEL_LOCK: '기능 잠금', CHANNEL_UNLOCK: '잠금 해제', MAINTENANCE_ON: '점검 설정', MAINTENANCE_OFF: '점검 해제',
  PATCH_CREATE: '패치 초안', PATCH_EDIT: '패치 수정', PATCH_SUBMIT: '검토 요청', PATCH_APPROVE: '패치 승인', PATCH_APPROVE_SOLO: '단독 승인',
  PATCH_REJECT: '패치 반려', PATCH_APPLY: '패치 적용', PATCH_FAIL: '적용 실패', PATCH_CANCEL: '패치 취소', PATCH_ROLLBACK: '패치 롤백',
  CAMPAIGN_CREATE: '우편·공지 등록', CAMPAIGN_DONE: '발송 완료', CAMPAIGN_CANCEL: '발송 취소',
  RULE_CREATE: '경보 규칙 추가', RULE_UPDATE: '경보 규칙 수정', INCIDENT_ACK: '인시던트 확인', RISK_DISMISS: '이상 행위 문제없음', RISK_SANCTIONED: '이상 행위 제재',
  ADMIN_CREATE: '운영자 추가', ADMIN_ROLE: '권한 변경', ADMIN_ENABLE: '운영자 켜기', ADMIN_DISABLE: '운영자 끄기', PASSWORD_CHANGE: '비밀번호 변경', ITEM_CREATE: '아이템 등록',
}

/** What each action belongs to, in the order of the chart colors. */
const GROUPS: [string, RegExp][] = [
  ['지급·회수', /^(GRANT|REVOKE)$/],
  ['제재', /^(SANCTION|RISK)_/],
  ['점검·잠금', /^(CHANNEL|MAINTENANCE)_/],
  ['밸런스 패치', /^PATCH_/],
  ['우편·공지', /^CAMPAIGN_/],
  ['경보', /^(RULE|INCIDENT)_/],
  ['계정·아이템', /./],
]
const groupOf = (action: string) => GROUPS.findIndex(([, is]) => is.test(action))

const DAYS = 30

/** Who changed what over the last month. An unusually busy day, or an unexpected name, is where a review starts. */
function Activity() {
  const query = useQuery({ queryKey: ['audit', 'activity'], queryFn: () => get<AuditDay[]>(`/ops/audit/activity?days=${DAYS}`) })
  const rows = query.data ?? []
  const { days, series, people } = useMemo(() => {
    const days = Array.from({ length: DAYS }, (_, i) => day(Date.now() - (DAYS - 1 - i) * 86_400_000))
    const series = GROUPS.map(([name], g) => ({ name, color: SERIES[g]!, values: days.map(() => 0) }))
    const people = new Map<string, number>()
    for (const r of rows) {
      const at = days.indexOf(day(r.date + 'T00:00:00+09:00'))
      if (at >= 0) series[groupOf(r.action)]!.values[at]! += r.count
      const who = r.adminLoginId ?? '자동'
      people.set(who, (people.get(who) ?? 0) + r.count)
    }
    return { days, series, people: [...people].sort((a, b) => b[1] - a[1]).slice(0, 8) }
  }, [rows])
  const empty = query.isSuccess && !rows.length && '최근 30일에 바꾼 것이 없습니다.'
  return (
    <div className="grid" style={{ marginBottom: 14 }}>
      <Figure
        span="c8"
        title="날마다 바꾼 것"
        about="최근 30일"
        height={170}
        empty={empty}
        legend={series.map((s) => ({ ...s, box: true }))}
        option={useMemo(() => bars(days, series, { format: num }), [days, series])}
        table={() => ({ heads: ['날짜', ...series.map((s) => s.name)], rows: days.map((d, i) => [d, ...series.map((s) => s.values[i]!)]).reverse() })}
      />
      <Figure
        span="c4"
        title="운영자별"
        about="최근 30일"
        height={193}
        empty={empty}
        option={useMemo(() => ranking(people.map((p) => p[0]), people.map((p) => p[1]), { exact: (v) => num(v) + '건' }), [people])}
        table={() => ({ heads: ['운영자', '건수'], rows: people })}
      />
    </div>
  )
}

export default function Audit() {
  const [text, setText] = useState('')
  const [late, setLate] = useState('')
  const [action, setAction] = useState('')
  const [picked, setPicked] = useState<AuditEntry | null>(null)
  useEffect(() => {
    const timer = setTimeout(() => setLate(text.trim()), 250)
    return () => clearTimeout(timer)
  }, [text])
  const filter = new URLSearchParams({ limit: '100', ...(late && { query: late }), ...(action && { action }) }).toString()
  const log = useInfiniteQuery({
    queryKey: ['audit', filter],
    queryFn: ({ pageParam }) => get<AuditEntry[]>('/ops/audit?' + filter + (pageParam ? '&beforeId=' + pageParam : '')),
    initialPageParam: 0,
    getNextPageParam: (last) => (last.length === 100 ? last[99]!.id : undefined),
  })
  const check = useQuery({ queryKey: ['audit', 'verify'], queryFn: () => get<Verification>('/ops/audit/verify'), enabled: false })
  const v = check.data
  return (
    <Page
      title="감사 로그"
      about="운영자가 바꾼 모든 것이 남습니다. 줄마다 앞줄의 해시를 이어받아서, 나중에 DB에서 몰래 고치거나 지우면 사슬이 끊깁니다."
      tools={
        <button className="btn" disabled={check.isFetching} onClick={() => void check.refetch()}>
          <ShieldCheck /> {check.isFetching ? '검사하는 중…' : '사슬 검사'}
        </button>
      }
    >
      {check.isError && <Note tone="crit">{messageOf(check.error)}</Note>}
      {v && !check.isFetching && (
        <div style={{ marginBottom: 14 }}>
          {v.intact ? (
            <Note tone="good">
              {num(v.checked)}줄이 모두 이어져 있습니다. 마지막 해시 <span className="mono small">{v.lastHash}</span>
            </Note>
          ) : (
            <Note tone="crit">
              {v.brokenAt ? `${num(v.brokenAt)}번 줄부터 사슬이 끊겼습니다. 기록이 고쳐졌거나 지워졌습니다.` : '마지막 줄이 사라졌습니다.'}
            </Note>
          )}
        </div>
      )}
      <Activity />
      <div className="row" style={{ marginBottom: 14 }}>
        <input type="search" style={{ width: 280 }} value={text} placeholder="내용, 대상 번호" aria-label="검색어" onChange={(e) => setText(e.target.value)} />
        <select style={{ width: 'auto' }} value={action} aria-label="한 일" onChange={(e) => setAction(e.target.value)}>
          <option value="">모든 일</option>
          {Object.entries(ACTIONS).map(([k, t]) => (
            <option key={k} value={k}>
              {t}
            </option>
          ))}
        </select>
      </div>
      <Module flush>
        {log.isPending ? (
          <div className="loading">불러오는 중…</div>
        ) : log.isError ? (
          <div className="empty">{messageOf(log.error)}</div>
        ) : (
          <Table<AuditEntry>
            rows={log.data.pages.flat()}
            rowKey={(e) => e.id}
            empty="조건에 맞는 기록이 없습니다."
            onPick={setPicked}
            columns={[
              { head: '번호', cell: (e) => <span className="mono">{e.id}</span> },
              { head: '시각', cell: (e) => <span className="mono small">{dateTime(e.at)}</span> },
              { head: '운영자', cell: (e) => e.adminLoginId ?? <span className="muted">자동</span> },
              { head: '한 일', cell: (e) => ACTIONS[e.action] ?? e.action },
              { head: '내용', cell: (e) => e.summary },
              { head: '해시', cell: (e) => <span className="mono small muted">{e.hash.slice(0, 10)}</span> },
            ]}
          />
        )}
      </Module>
      {log.hasNextPage && (
        <div className="row" style={{ justifyContent: 'center', marginTop: 14 }}>
          <button className="btn" disabled={log.isFetchingNextPage} onClick={() => void log.fetchNextPage()}>
            더 보기
          </button>
        </div>
      )}
      {picked && (
        <Dialog wide title={picked.summary} onClose={() => setPicked(null)}>
          <dl className="defs">
            <dt>한 일</dt>
            <dd>{ACTIONS[picked.action] ?? picked.action}</dd>
            <dt>운영자</dt>
            <dd>{picked.adminLoginId ?? '자동'}</dd>
            <dt>시각</dt>
            <dd>{dateTime(picked.at)}</dd>
            <dt>대상</dt>
            <dd className="mono">
              {picked.targetType} {picked.targetId}
            </dd>
            <dt>앞줄 해시</dt>
            <dd className="mono small">{picked.prevHash}</dd>
            <dt>이 줄 해시</dt>
            <dd className="mono small">{picked.hash}</dd>
          </dl>
          <pre>{pretty(picked.detail)}</pre>
        </Dialog>
      )}
    </Page>
  )
}

function pretty(detail: string) {
  try {
    return JSON.stringify(JSON.parse(detail), null, 2)
  } catch {
    return detail
  }
}
