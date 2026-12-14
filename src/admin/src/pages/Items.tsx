import { useEffect, useState, type FormEvent } from 'react'
import { api, ApiError, can, type Item, type Role } from '../api'

/** Item definitions (D-44): for now only granted and revoked by operators. */
export default function Items({ role }: { role: Role }) {
  const [items, setItems] = useState<Item[]>([])
  const [code, setCode] = useState('')
  const [name, setName] = useState('')
  const [type, setType] = useState('')
  const [note, setNote] = useState('')

  const load = () => api.items().then(setItems, (err) => setNote(message(err)))
  useEffect(() => {
    void load()
  }, [])

  async function create(e: FormEvent) {
    e.preventDefault()
    try {
      await api.createItem(code.trim().toUpperCase(), name, type)
      setNote(`${name} 아이템을 만들었습니다.`)
      setCode('')
      setName('')
      setType('')
      void load()
    } catch (err) {
      setNote(message(err))
    }
  }

  return (
    <div>
      <p className="muted">
        이번 범위에서 아이템은 운영자 지급 · 회수용입니다. 게임 안 쓰임새(시간 단축권 등)는 다음 범위에서 정합니다.
      </p>
      {can.operate(role) && (
        <form className="row" onSubmit={create}>
          <input placeholder="코드 (영문 대문자 · 숫자 · _)" value={code} onChange={(e) => setCode(e.target.value)} />
          <input placeholder="이름" value={name} onChange={(e) => setName(e.target.value)} />
          <input placeholder="분류 (선택)" value={type} onChange={(e) => setType(e.target.value)} />
          <button className="primary">아이템 추가</button>
        </form>
      )}
      {note && <p className="note">{note}</p>}
      <table>
        <thead>
          <tr>
            <th>번호</th>
            <th>코드</th>
            <th>이름</th>
            <th>분류</th>
          </tr>
        </thead>
        <tbody>
          {items.map((i) => (
            <tr key={i.id}>
              <td>{i.id}</td>
              <td>{i.code}</td>
              <td>{i.name}</td>
              <td>{i.type ?? '—'}</td>
            </tr>
          ))}
          {items.length === 0 && (
            <tr>
              <td colSpan={4} className="muted">
                아직 아이템이 없습니다.
              </td>
            </tr>
          )}
        </tbody>
      </table>
    </div>
  )
}

function message(err: unknown) {
  return err instanceof ApiError ? err.message : '서버에 연결할 수 없습니다.'
}
