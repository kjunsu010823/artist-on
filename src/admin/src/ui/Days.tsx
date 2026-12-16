import { useState } from 'react'
import { Segmented } from './kit'

/** The one filter of the analytics pages: how many days back. Every chart on the page uses it. */
export function useDays(initial = 14) {
  const [days, setDays] = useState(initial)
  const control = (
    <Segmented
      label="기간"
      value={days}
      options={[
        [7, '7일'],
        [14, '14일'],
        [30, '30일'],
        [90, '90일'],
      ]}
      onChange={setDays}
    />
  )
  return [days, control] as const
}
