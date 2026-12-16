// The live connection. EventSource cannot send an Authorization header, so the stream is read with fetch.
import { useSyncExternalStore } from 'react'
import { expire, loadSession } from './api'
import { queryClient } from './query'
import type { GameEvent, Incident, RiskCase, Snapshot } from './types'

export interface SseMessage {
  event: string
  data: string
}

/** Splits a text/event-stream into messages. Keeps the unfinished tail for the next chunk. */
export function parseSse(buffer: string): { messages: SseMessage[]; rest: string } {
  const blocks = buffer.replace(/\r\n/g, '\n').split('\n\n')
  const rest = blocks.pop() ?? ''
  const messages: SseMessage[] = []
  for (const block of blocks) {
    let event = 'message'
    const data: string[] = []
    for (const line of block.split('\n')) {
      if (line.startsWith('event:')) event = line.slice(6).trim()
      else if (line.startsWith('data:')) data.push(line.slice(line[5] === ' ' ? 6 : 5))
    }
    if (data.length) messages.push({ event, data: data.join('\n') })
  }
  return { messages, rest }
}

export interface Beat {
  t: number
  rps: number
  p95: number
  online: number
}

export interface LiveState {
  status: 'connecting' | 'live' | 'lost'
  snapshot: Snapshot | null
  events: GameEvent[]
  beats: Beat[]
  /** incidents and risk cases that arrived while the page was open, newest first */
  news: ({ type: 'incident'; item: Incident } | { type: 'risk'; item: RiskCase })[]
}

const MAX_EVENTS = 250
const MAX_BEATS = 150

let state: LiveState = { status: 'connecting', snapshot: null, events: [], beats: [], news: [] }
const listeners = new Set<() => void>()
let abort: AbortController | null = null

function set(next: Partial<LiveState>) {
  state = { ...state, ...next }
  listeners.forEach((l) => l())
}

function beat(s: Snapshot): Beat[] {
  const next = { t: new Date(s.at).getTime(), rps: s.http.rps, p95: s.http.p95, online: s.online5m }
  return [...state.beats, next].slice(-MAX_BEATS)
}

function handle({ event, data }: SseMessage) {
  const body = JSON.parse(data)
  switch (event) {
    case 'hello':
      set({ status: 'live', snapshot: body.snapshot, events: [...body.events].reverse(), beats: beat(body.snapshot) })
      break
    case 'snapshot':
      set({ status: 'live', snapshot: body, beats: beat(body) })
      break
    case 'events':
      set({ events: [...(body as GameEvent[]).reverse(), ...state.events].slice(0, MAX_EVENTS) })
      break
    case 'incident':
      set({ news: [{ type: 'incident' as const, item: body }, ...state.news].slice(0, 20) })
      void queryClient.invalidateQueries({ queryKey: ['incidents'] })
      void queryClient.invalidateQueries({ queryKey: ['alerts'] })
      break
    case 'risk':
      set({ news: [{ type: 'risk' as const, item: body }, ...state.news].slice(0, 20) })
      void queryClient.invalidateQueries({ queryKey: ['risks'] })
      break
    case 'control':
      queryClient.setQueryData(['control'], body)
      break
    case 'patch':
      void queryClient.invalidateQueries({ queryKey: ['patches'] })
      void queryClient.invalidateQueries({ queryKey: ['balance'] })
      break
    case 'campaign':
      void queryClient.invalidateQueries({ queryKey: ['campaigns'] })
      break
  }
}

const wait = (ms: number) => new Promise((done) => setTimeout(done, ms))

export async function connect() {
  disconnect()
  const mine = new AbortController()
  abort = mine
  let failures = 0
  while (!mine.signal.aborted) {
    const session = loadSession()
    if (!session) return expire()
    const stalled = new AbortController()
    let watchdog = 0
    const alive = () => {
      clearTimeout(watchdog)
      // Snapshots come every 2 seconds. Ten seconds of silence means the line is dead even if it looks open.
      watchdog = window.setTimeout(() => stalled.abort(), 10_000)
    }
    try {
      alive()
      const response = await fetch('/admin/api/ops/live', {
        headers: { Accept: 'text/event-stream', Authorization: 'Bearer ' + session.accessToken },
        signal: AbortSignal.any([mine.signal, stalled.signal]),
      })
      if (response.status === 401) return expire()
      if (!response.ok || !response.body) throw new Error('stream ' + response.status)
      const reader = response.body.pipeThrough(new TextDecoderStream()).getReader()
      let buffer = ''
      for (;;) {
        const { value, done } = await reader.read()
        if (done) break
        alive()
        failures = 0
        const parsed = parseSse(buffer + value)
        buffer = parsed.rest
        parsed.messages.forEach(handle)
      }
    } catch {
      if (mine.signal.aborted) return
      failures++
    } finally {
      clearTimeout(watchdog)
    }
    if (failures > 0) set({ status: 'lost' })
    await wait(Math.min(15_000, 500 * 2 ** failures))
  }
}

export function disconnect() {
  abort?.abort()
  abort = null
}

/**
 * A browser allows six connections to one HTTP/1.1 server, shared by all tabs, and keeps a left page (and its stream)
 * alive for the back button. So a page that is gone or hidden for a while lets go of its line.
 */
export function keepLive() {
  let idle = 0
  const resume = () => {
    clearTimeout(idle)
    if (!abort) void connect()
  }
  const onVisible = () => {
    if (document.visibilityState === 'visible') resume()
    else idle = window.setTimeout(disconnect, 30_000)
  }
  void connect()
  document.addEventListener('visibilitychange', onVisible)
  window.addEventListener('pagehide', disconnect)
  window.addEventListener('pageshow', resume)
  return () => {
    clearTimeout(idle)
    document.removeEventListener('visibilitychange', onVisible)
    window.removeEventListener('pagehide', disconnect)
    window.removeEventListener('pageshow', resume)
    disconnect()
  }
}

export function useLive(): LiveState {
  return useSyncExternalStore(
    (l) => {
      listeners.add(l)
      return () => listeners.delete(l)
    },
    () => state,
  )
}
