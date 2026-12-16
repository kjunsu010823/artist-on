// The game app as the operations console sees it: screens, the ways between them, phones and versions.
// history.mjs makes whole sessions from it, play.mjs reports live ones the way PlayTracker does in the real client.

/** [share, model, os, frames per second, memory in MB] */
export const PHONES = [
  [18, 'samsung SM-S916N', 'Android OS 16', 59, 420],
  [14, 'samsung SM-S921N', 'Android OS 16', 60, 430],
  [13, 'samsung SM-A546S', 'Android OS 15', 48, 390],
  [11, 'samsung SM-A156S', 'Android OS 14', 33, 360],
  [7, 'samsung SM-G991N', 'Android OS 14', 56, 400],
  [5, 'Xiaomi 23053RN02A', 'Android OS 14', 27, 350],
  [12, 'iPhone16,1', 'iOS 19.1', 60, 380],
  [9, 'iPhone14,5', 'iOS 19.0', 59, 370],
  [4, 'iPhone12,1', 'iOS 18.6', 52, 350],
]

/** [days before now, version]: newer versions take over within about a week. */
export const VERSIONS = [
  [400, '0.9'],
  [16, '1.0'],
  [5, '1.1'],
]

/** Where a player goes next: [weight, screen]. */
const WAYS = {
  Login: [[1, 'Hub']],
  Summary: [[1, 'Hub']],
  Hub: [[34, 'Room.Studio'], [14, 'Room.Office'], [13, 'Room.Practice'], [10, 'Room.Lounge'], [10, 'Mail'], [7, 'Auction'], [6, 'Showcase'], [4, 'Notification'], [2, 'Settings'], [6, 'Facilities']],
  'Room.Studio': [[82, 'Production'], [18, 'Hub']],
  Production: [[58, 'Room.Studio'], [34, 'Hub'], [8, 'Reward']],
  Reward: [[70, 'Production'], [30, 'Showcase']],
  'Room.Office': [[45, 'PaidRecruit'], [38, 'Gig'], [17, 'Hub']],
  PaidRecruit: [[70, 'Room.Office'], [30, 'Hub']],
  Recruit: [[1, 'Room.Studio']],
  Gig: [[60, 'Room.Office'], [40, 'Hub']],
  'Room.Practice': [[70, 'Training'], [12, 'Gig'], [18, 'Hub']],
  Training: [[65, 'Room.Practice'], [35, 'Hub']],
  'Room.Lounge': [[60, 'Artist'], [15, 'Gig'], [25, 'Hub']],
  Artist: [[55, 'Room.Lounge'], [25, 'Gig'], [20, 'Hub']],
  Facilities: [[1, 'Hub']],
  Auction: [[1, 'Hub']],
  Showcase: [[1, 'Hub']],
  Mail: [[1, 'Hub']],
  Notification: [[55, 'Hub'], [25, 'Production'], [20, 'Mail']],
  Settings: [[1, 'Hub']],
}

/** Typical seconds on a screen, and its buttons: [weight, name, caption]. */
const SCREENS = {
  Login: [9, [[6, '게스트로 시작', '게스트로 시작'], [3, 'Google로 시작', 'Google로 시작']]],
  Summary: [7, [[1, 'Continue', '확인']]],
  Hub: [14, [[6, 'Production room', ''], [3, 'Recruit room', ''], [3, 'Training room', ''], [2, 'Artist room', ''], [2, 'Mail', ''], [2, 'Goal', ''], [1, 'BGM', '']]],
  'Room.Studio': [6, [[1, 'Room action', '곡 제작']]],
  'Room.Office': [6, [[2, 'Room action', '영입'], [1, 'Gigs', '일감']]],
  'Room.Practice': [6, [[1, 'Room action', '훈련']]],
  'Room.Lounge': [8, [[1, 'Room action', '아티스트 명단']]],
  Production: [46, [[8, '+ 아티스트 투입', '아티스트 투입'], [5, '추천 배치', '추천 배치'], [4, '제작', '제작'], [4, '발매', '발매'], [2, '발라드', '발라드'], [1, 'R&B', 'R&B'], [1, '제작 취소', '제작 취소']]],
  Reward: [16, [[1, 'Continue', '계속하기']]],
  Recruit: [38, [[2, '다시 굴리기   회 남음', '다시 굴리기   회 남음'], [3, '번으로 무료 영입', '번으로 무료 영입']]],
  PaidRecruit: [27, [[4, 'Candidate', ''], [2, 'Recruit', '영입'], [1, 'Refresh', '후보 교체'], [1, 'Sort', '']]],
  Gig: [22, [[4, 'Artist', ''], [5, 'Assign', '일감 배정'], [1, 'Collect', '']]],
  Training: [24, [[4, 'Artist', ''], [4, 'Train', '훈련 시작']]],
  Artist: [19, [[3, 'Artist', ''], [1, 'Detail', '']]],
  Facilities: [13, [[2, 'Upgrade', '시설 개선'], [1, 'Confirm', '개선하기']]],
  Auction: [41, [[4, 'Lot', ''], [3, 'Bid', '입찰하기'], [1, 'Amount', '']]],
  Showcase: [21, [[3, 'Play', '재생'], [2, 'Use as BGM', '사옥 음악으로']]],
  Mail: [11, [[3, 'Claim all', '모두 받기'], [2, 'Claim', '받기']]],
  Notification: [8, [[2, 'Notification', ''], [1, '모두 읽음', '']]],
  Settings: [12, [[1, 'Music', ''], [1, 'Effects', ''], [1, 'Logout', '로그아웃']]],
}

export const buttonsOf = (screen) => SCREENS[screen]?.[1] ?? []
export const secondsOn = (screen) => SCREENS[screen]?.[0] ?? 10

export const weigh = (list, random) => {
  let x = random() * list.reduce((sum, [w]) => sum + w, 0)
  return list.find(([w]) => (x -= w) < 0) ?? list[0]
}
export const nextScreen = (screen, random) => weigh(WAYS[screen] ?? [[1, 'Hub']], random)[1]

/** The version a player runs: some update on the first day, some after a week. */
export const versionAt = (daysAgo, patience) =>
  VERSIONS.filter(([released]) => daysAgo <= released - patience * 7).at(-1)?.[1] ?? VERSIONS[0][1]

/** Faults planted on purpose, so that the console has something to find: [version, screen, chance, exception, stack]. */
export const FAULTS = [
  ['1.0', 'Auction', 0.1, 'NullReferenceException: Object reference not set to an instance of an object', 'MusicTycoon.Features.Auction.AuctionView.DrawLot (Lot lot)\nMusicTycoon.Features.Auction.AuctionScreen.Refresh ()'],
  ['0.9', 'Showcase', 0.12, 'MissingReferenceException: The object of type AudioSource has been destroyed', 'MusicTycoon.Features.Playback.BgmPlayer.PlayMix (Clip clip)\nMusicTycoon.Features.Unlock.ShowcaseScreen.Toggle ()'],
  ['1.1', 'Reward', 0.04, 'InvalidOperationException: VideoPlayer cannot play clip', 'MusicTycoon.Features.Unlock.RewardOverlay.PlayVideo (VideoClip clip)'],
]

/**
 * One made-up session as PlayTracker would have sent it. Times are milliseconds from its start.
 * @returns {{events: object[], screen: string, playMs: number, crashed: boolean}}
 */
export function walk({ random, phone, version, minutes, first, stuckAtLogin }) {
  const [, , , fps, memory] = phone
  const events = []
  let t = 0
  const add = (kind, name, prev = '', more = {}) => events.push({ seq: events.length + 1, at: t, kind, name, prev, ms: 0, value: 0, extra: 0, detail: null, ...more })
  const around = (middle, spread) => middle * Math.exp((random() + random() + random() - 1.5) * spread)
  const start = Math.round(around(fps > 50 ? 1900 : fps > 35 ? 3100 : 4600, 0.7))
  add('START', '', '', { ms: start })
  let screen = first || random() < 0.2 ? 'Login' : random() < 0.6 ? 'Summary' : 'Hub'
  let came = 0
  add('SCREEN', screen)
  // A new player follows the guide: office, first artist, studio, first song.
  const guide = first && !stuckAtLogin ? ['Hub', 'Room.Office', 'Recruit', 'Room.Studio', 'Production'] : []
  const end = minutes * 60_000
  let sampled = 0
  let crashed = false
  while (t < end) {
    let stay = Math.max(900, around(secondsOn(screen) * 1000, 1.1))
    if (random() < 0.06 && screen !== 'Login') stay = 1200 + random() * 1500 // opened by mistake
    if (stuckAtLogin) stay = end
    const until = Math.min(end, t + stay)
    const taps = Math.round(random() * Math.min(6, 1 + stay / 9000))
    for (let i = 0; i < taps; i++) {
      t = Math.min(until, t + stay / (taps + 1))
      const button = weigh(buttonsOf(screen), random)
      add('TAP', button[1], screen, { detail: button[2] || null })
      // The assign button answers late on slow phones: people hit it again and again.
      if (button[1] === 'Assign' && random() < (fps < 40 ? 0.22 : 0.05))
        for (let k = 0; k < 3; k++) {
          t += 280
          add('TAP', button[1], screen, { detail: button[2] })
        }
    }
    if (random() < 0.012) add('API_ERROR', weigh([[3, 'GET /api/v1/hub/hud'], [2, 'GET /api/v1/auctions'], [2, 'POST /api/v1/productions']], random)[1], screen, { value: 0, ms: 8000, detail: 'NETWORK' })
    if (screen === 'PaidRecruit' && random() < 0.12) add('API_ERROR', 'POST /api/v1/artists/recruit/confirm', screen, { value: 409, ms: Math.round(around(90, 0.8)), detail: 'INSUFFICIENT_CURRENCY' })
    if (screen === 'Auction' && random() < 0.16) add('API_ERROR', 'POST /api/v1/auctions/bids', screen, { value: 409, ms: Math.round(around(110, 0.8)), detail: 'OUTBID' })
    const fault = FAULTS.find(([v, s, chance]) => v === version && s === screen && random() < chance)
    t = Math.max(t, until)
    if (fault) {
      add('EXCEPTION', fault[3], screen, { detail: fault[4] })
      if (random() < 0.3) {
        crashed = true
        break
      }
    }
    if (t - sampled > 45_000) {
      sampled = t
      const heavy = { Production: 0.9, Auction: 0.78, Hub: 0.88, Reward: 0.72 }[screen] ?? 1
      const now = Math.min(60, around(fps * heavy, 0.16))
      add('PERF', screen, '', { value: Math.round(now * 10) / 10, ms: Math.round(random() < 0.04 + (60 - now) / 400 ? 700 + random() * 900 : around(1000 / now, 0.9) * 2), extra: Math.round(around(memory, 0.2)) })
      add('NET', 'api', screen, { value: 2 + Math.floor(random() * 9), ms: Math.round(around(fps > 50 ? 74 : 112, 0.9)) })
    }
    if (t >= end) break
    const next = guide.length ? guide.shift() : nextScreen(screen, random)
    add('SCREEN', next, screen, { ms: Math.round(t - came) })
    if (first && ['Hub', 'Recruit', 'Room.Studio', 'Production'].includes(next) && guide.length) {
      const step = 5 - guide.length
      add('GUIDE', String(step), step > 1 ? String(step - 1) : '', { ms: Math.round(t - came) })
    }
    screen = next
    came = t
  }
  if (!crashed) add('PAUSE', '', screen)
  return { events: events.map((e) => ({ ...e, at: Math.round(e.at) })), screen, playMs: Math.round(t), crashed, start }
}

/** A live app: reports like PlayTracker, every 15 seconds and when it goes to the background. */
export class LiveApp {
  constructor(send, random = Math.random) {
    this.send = send
    this.random = random
    this.phone = weigh(PHONES, random)
    this.version = versionAt(0, random())
    this.header = (this.phone[2].startsWith('iOS') ? 'ios/' : 'android/') + this.version
    this.begin()
  }

  begin() {
    this.key = crypto.randomUUID().replaceAll('-', '')
    this.started = Date.now()
    this.queue = []
    this.seq = 0
    this.screen = ''
    this.calls = this.waited = 0
    this.add('START', '', '', { ms: Math.round(1500 + this.random() * (this.phone[3] > 40 ? 1800 : 4500)) })
  }

  add(kind, name, prev = '', more = {}) {
    if (this.queue.length < 400) this.queue.push({ seq: ++this.seq, time: Date.now(), kind, name, prev, ms: 0, value: 0, extra: 0, detail: '', ...more })
  }

  open(screen) {
    if (screen === this.screen) return
    this.add('SCREEN', screen, this.screen, { ms: this.came ? Date.now() - this.came : 0 })
    this.came = Date.now()
    this.screen = screen
    const fault = FAULTS.find(([v, s, chance]) => v === this.version && s === screen && this.random() < chance / 4)
    if (fault) this.add('EXCEPTION', fault[3], screen, { detail: fault[4] })
  }

  tap() {
    const button = weigh(buttonsOf(this.screen), this.random)
    if (button) this.add('TAP', button[1], this.screen, { detail: button[2] })
  }

  answered(method, path, status, ms, code) {
    if (status >= 200 && status < 300) {
      this.calls++
      this.waited += ms
    } else if (status !== 401) this.add('API_ERROR', `${method} /api/v1${path.split('?')[0].replace(/\/\d+/g, '/{id}')}`, this.screen, { value: status, ms: Math.round(ms), detail: code })
  }

  async report(foreground = true) {
    if (this.calls) {
      const [, , , fps, memory] = this.phone
      this.add('NET', 'api', this.screen, { value: this.calls, ms: Math.round(this.waited / this.calls + 35 + this.random() * 90) })
      this.add('PERF', this.screen, '', { value: Math.round(Math.min(60, fps * (0.85 + this.random() * 0.2)) * 10) / 10, ms: Math.round(this.random() < 0.05 ? 900 : 40 + this.random() * 90), extra: Math.round(memory * (0.9 + this.random() * 0.2)) })
      this.calls = this.waited = 0
    }
    const batch = this.queue.slice(0, 60)
    const now = Date.now()
    const ok = await this.send({
      session: this.key, playMs: now - this.started, foreground, screen: this.screen, device: this.phone[1], os: this.phone[2],
      events: batch.map(({ time, ...e }) => ({ ...e, ago: now - time })),
    })
    if (ok) this.queue.splice(0, batch.length)
  }

  async leave() {
    this.add('PAUSE', '', this.screen)
    await this.report(false)
  }
}
