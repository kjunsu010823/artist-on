import type { BalanceValue } from '../lib/types'
import { readParams } from './engine'
import { forecast, type Forecast } from './forecast'

export interface Job {
  values: BalanceValue[]
  changes: Record<string, string>
  players: number
  hours: number
}
export type Answer = { progress: number } | { result: Forecast } | { error: string }

self.onmessage = (e: MessageEvent<Job>) => {
  const { values, changes, players, hours } = e.data
  const reply = (answer: Answer) => self.postMessage(answer)
  try {
    const result = forecast(readParams(values), readParams(values, changes), { players, hours }, (progress) => reply({ progress }))
    reply({ result })
  } catch (error) {
    reply({ error: error instanceof Error ? error.message : String(error) })
  }
}
