import { useQuery } from '@tanstack/react-query'
import { ChevronLeft, ChevronRight } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useNavigate, useSearchParams } from 'react-router'
import { get } from '../lib/api'
import { accountStatus, ago, dateTime, num, provider } from '../lib/format'
import type { FoundPlayer } from '../lib/types'
import { Load, Module, Page, Table, Tag } from '../ui/kit'

export const StatusTag = ({ status }: { status: string }) => (
  <Tag tone={status === 'ACTIVE' ? 'good' : status === 'BANNED' ? 'crit' : 'warn'}>{accountStatus(status)}</Tag>
)

export default function Users() {
  const navigate = useNavigate()
  const [params, setParams] = useSearchParams()
  const [text, setText] = useState(params.get('query') ?? '')
  const page = Number(params.get('page') ?? 0)
  const set = (key: string, value: string) =>
    setParams(
      (p) => {
        if (value) p.set(key, value)
        else p.delete(key)
        if (key !== 'page') p.delete('page')
        return p
      },
      { replace: true },
    )
  useEffect(() => {
    const timer = setTimeout(() => text !== (params.get('query') ?? '') && set('query', text), 250)
    return () => clearTimeout(timer)
  }, [text])
  const q = new URLSearchParams(params).toString()
  const found = useQuery({ queryKey: ['search', q], queryFn: () => get<{ total: number; rows: FoundPlayer[] }>('/ops/search?' + q) })
  return (
    <Page title="유저 검색" about="유저 번호, 기획사 번호, 기획사 이름으로 찾습니다.">
      <div className="row" style={{ marginBottom: 14 }}>
        <input style={{ width: 300 }} type="search" autoFocus value={text} placeholder="번호 또는 기획사 이름" aria-label="검색어" onChange={(e) => setText(e.target.value)} />
        <select style={{ width: 'auto' }} aria-label="계정 상태" value={params.get('status') ?? ''} onChange={(e) => set('status', e.target.value)}>
          <option value="">모든 상태</option>
          {['ACTIVE', 'SUSPENDED', 'BANNED'].map((s) => (
            <option key={s} value={s}>
              {accountStatus(s)}
            </option>
          ))}
        </select>
        <select style={{ width: 'auto' }} aria-label="로그인 방식" value={params.get('provider') ?? ''} onChange={(e) => set('provider', e.target.value)}>
          <option value="">모든 로그인</option>
          <option value="GUEST">게스트</option>
          <option value="GOOGLE">Google</option>
        </select>
        <select style={{ width: 'auto' }} aria-label="정렬" value={params.get('sort') ?? 'recent'} onChange={(e) => set('sort', e.target.value)}>
          <option value="recent">최근 가입 순</option>
          <option value="login">최근 로그인 순</option>
          <option value="currency">재화 많은 순</option>
          <option value="level">레벨 높은 순</option>
          <option value="risk">이상 행위 많은 순</option>
        </select>
      </div>
      <Load query={found}>
        {(f) => (
          <Module
            title={`${num(f.total)}명`}
            flush
            tools={
              f.total > 30 && (
                <>
                  <button className="btn tiny" disabled={!page} onClick={() => set('page', String(page - 1 || ''))} aria-label="앞 쪽">
                    <ChevronLeft />
                  </button>
                  <span className="small mono">
                    {page + 1} / {Math.ceil(f.total / 30)}
                  </span>
                  <button className="btn tiny" disabled={(page + 1) * 30 >= f.total} onClick={() => set('page', String(page + 1))} aria-label="뒤 쪽">
                    <ChevronRight />
                  </button>
                </>
              )
            }
          >
            <Table
              rows={f.rows}
              rowKey={(u) => u.userId}
              empty="조건에 맞는 유저가 없습니다."
              onPick={(u) => void navigate('/users/' + u.userId)}
              columns={[
                { head: '유저', cell: (u) => <span className="mono">{u.userId}</span> },
                { head: '기획사', cell: (u) => u.agencyName ?? <span className="muted">아직 없음</span> },
                { head: '상태', cell: (u) => <span className="row"><StatusTag status={u.status} />{u.openRisks > 0 && <Tag tone="warn">이상 행위 {u.openRisks}</Tag>}</span> },
                { head: '로그인', cell: (u) => provider(u.provider) },
                { head: '레벨', num: true, cell: (u) => u.level ?? '—' },
                { head: '재화', num: true, cell: (u) => num(u.currency) },
                { head: '발매', num: true, cell: (u) => num(u.releases) },
                { head: '해금', num: true, cell: (u) => `${u.unlocked}/6` },
                { head: '가입', num: true, cell: (u) => dateTime(u.createdAt) },
                { head: '마지막 활동', num: true, cell: (u) => ago(u.lastSeenAt ?? u.lastLoginAt) },
              ]}
            />
          </Module>
        )}
      </Load>
    </Page>
  )
}
