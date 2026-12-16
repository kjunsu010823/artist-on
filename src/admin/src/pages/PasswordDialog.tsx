import { useState } from 'react'
import { post } from '../lib/api'
import { ActionDialog, Field, toast } from '../ui/kit'

export default function PasswordDialog({ onClose }: { onClose: () => void }) {
  const [current, setCurrent] = useState('')
  const [next, setNext] = useState('')
  return (
    <ActionDialog
      title="내 비밀번호 바꾸기"
      action="바꾸기"
      onClose={onClose}
      run={async () => {
        await post('/auth/password', { current, next })
        toast('비밀번호를 바꿨습니다.')
      }}
    >
      <Field label="지금 비밀번호">
        <input type="password" required autoComplete="current-password" value={current} onChange={(e) => setCurrent(e.target.value)} />
      </Field>
      <Field label="새 비밀번호" hint="10자 이상">
        <input type="password" required minLength={10} autoComplete="new-password" value={next} onChange={(e) => setNext(e.target.value)} />
      </Field>
    </ActionDialog>
  )
}
