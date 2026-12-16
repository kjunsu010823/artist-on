import { useQuery } from '@tanstack/react-query'
import { Plus } from 'lucide-react'
import { useState } from 'react'
import { get, post } from '../lib/api'
import { queryClient } from '../lib/query'
import type { Item } from '../lib/types'
import { ActionDialog, Field, Load, Module, Page, Table, toast, useCan } from '../ui/kit'

export default function Items() {
  const canOperate = useCan('OPERATOR')
  const [adding, setAdding] = useState(false)
  const items = useQuery({ queryKey: ['items'], queryFn: () => get<Item[]>('/items') })
  return (
    <Page
      title="아이템"
      about="우편이나 유저 화면에서 지급할 아이템을 등록합니다."
      tools={
        canOperate && (
          <button className="btn main" onClick={() => setAdding(true)}>
            <Plus /> 아이템 등록
          </button>
        )
      }
    >
      <Module flush>
        <Load query={items}>
          {(rows) => (
            <Table
              rows={rows}
              rowKey={(i) => i.id}
              empty="등록한 아이템이 없습니다."
              columns={[
                { head: '번호', cell: (i) => <span className="mono">{i.id}</span> },
                { head: '이름', cell: (i) => i.name },
                { head: '코드', cell: (i) => <span className="mono">{i.code}</span> },
                { head: '종류', cell: (i) => i.type ?? '—' },
              ]}
            />
          )}
        </Load>
      </Module>
      {adding && <AddDialog onClose={() => setAdding(false)} />}
    </Page>
  )
}

function AddDialog({ onClose }: { onClose: () => void }) {
  const [code, setCode] = useState('')
  const [name, setName] = useState('')
  const [type, setType] = useState('')
  return (
    <ActionDialog
      title="아이템 등록"
      action="등록"
      onClose={onClose}
      run={async () => {
        await post('/items', { code, name, type: type || undefined })
        await queryClient.invalidateQueries({ queryKey: ['items'] })
        toast('아이템을 등록했습니다.')
      }}
    >
      <Field label="코드" hint="대문자, 숫자, 밑줄. 등록한 뒤에는 바꿀 수 없습니다.">
        <input className="mono" required pattern="[A-Z0-9_]{2,64}" value={code} onChange={(e) => setCode(e.target.value.toUpperCase())} />
      </Field>
      <Field label="이름">
        <input required maxLength={100} value={name} onChange={(e) => setName(e.target.value)} />
      </Field>
      <Field label="종류">
        <input maxLength={40} value={type} onChange={(e) => setType(e.target.value)} />
      </Field>
    </ActionDialog>
  )
}
