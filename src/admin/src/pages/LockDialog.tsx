import { useState } from 'react'
import { put } from '../lib/api'
import { queryClient } from '../lib/query'
import type { Control } from '../lib/types'
import { ActionDialog, Field, toast } from '../ui/kit'

/** Locks or unlocks one channel of the game. */
export default function LockDialog({ channel, onClose }: { channel: { id: string; label: string; locks?: string; locked: boolean }; onClose: () => void }) {
  const [message, setMessage] = useState('')
  return (
    <ActionDialog
      title={channel.locked ? `${channel.label} 잠금 풀기` : `${channel.label} 잠그기`}
      action={channel.locked ? '잠금 풀기' : '잠그기'}
      danger={!channel.locked}
      onClose={onClose}
      run={async () => {
        const control = await put<Control>('/ops/control/channels/' + channel.id, { locked: !channel.locked, message })
        queryClient.setQueryData(['control'], control)
        toast(channel.locked ? `${channel.label} 채널을 다시 열었습니다.` : `${channel.label} 채널을 잠갔습니다.`, channel.locked ? 'good' : 'warn')
      }}
    >
      {channel.locked ? (
        <p>유저가 다시 {channel.locks} 기능을 쓸 수 있습니다.</p>
      ) : (
        <>
          <p>
            모든 유저의 <b>{channel.locks}</b> 요청을 바로 거절합니다. 화면 조회와 이미 진행 중인 작업은 그대로 이어집니다.
          </p>
          <Field label="유저에게 보일 안내" hint="비워 두면 기본 안내가 나갑니다.">
            <input value={message} maxLength={200} onChange={(e) => setMessage(e.target.value)} placeholder="예: 오류를 고치고 있습니다. 20시에 다시 열립니다." />
          </Field>
        </>
      )}
    </ActionDialog>
  )
}
