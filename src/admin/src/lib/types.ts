// Shapes of /admin/api answers. The server leaves out null fields, so those are optional here.

export type Role = 'VIEWER' | 'OPERATOR' | 'ADMIN'

export interface Session {
  adminId: number
  loginId: string
  role: Role
  accessToken: string
  expiresAt: string
}

// ---- live ----
export interface Channel {
  id: string
  label: string
  locks?: string
  rps: number
  p95: number
  count: number
  errorRate: number
  clientErrors: number
  serverErrors: number
  locked: boolean
}

export interface ServerState {
  instance: string
  uptimeSeconds: number
  heapUsedMb: number
  heapMaxMb: number
  cpu: number
  threads: number
  gcMs: number
  dbActive: number
  dbIdle: number
  dbMax: number
  dbWaiting: number
}

export interface GameState {
  productions: number
  waitingReleases: number
  trainings: number
  gigs: number
  overdueSeconds: number
  auction?: {
    roundId: number
    status: 'OPEN' | 'SCHEDULED' | 'SETTLING'
    opensAt: string
    closesAt: string
    extendCount: number
    bids: number
    topPrice: number
  }
  newUsersToday: number
  activeToday: number
  releasesToday: number
  unlocksToday: number
  issuedToday: number
  spentToday: number
  supply: number
}

export interface Snapshot {
  at: string
  onlineNow: number
  online5m: number
  http: { rps: number; p50: number; p95: number; p99: number; errorRate: number; clientErrorRate: number; sqlPerRequest: number }
  channels: Channel[]
  server: ServerState
  game: GameState
  maintenance: boolean
  /** the server could not read the database just now; game counts are the last known ones */
  databaseSilent: boolean
  present: Present[]
}

export type RoomId = 'STUDIO' | 'OFFICE' | 'LOUNGE' | 'PRACTICE' | 'HUB' | 'OUTSIDE'
export interface Present {
  screen: string
  label: string
  room: RoomId
  players: number
}

export interface GameEvent {
  key: string
  kind: 'SIGN_UP' | 'AGENCY' | 'MONEY' | 'RELEASE' | 'UNLOCK' | 'BID' | 'SANCTION'
  at: string
  userId?: number
  agency?: string
  text?: string
  amount?: number
  score?: number
}

export interface Incident {
  id: number
  ruleId: number
  title: string
  metric: string
  severity: 'INFO' | 'WARN' | 'CRIT'
  status: 'OPEN' | 'ACK' | 'RESOLVED'
  threshold: number
  openedValue: number
  peakValue: number
  openedAt: string
  ackedAt?: string
  ackedBy?: string
  resolvedAt?: string
}

export interface MetricDef {
  key: string
  label: string
  unit: string
  help: string
}

export interface Rule {
  id: number
  name: string
  metric: string
  comparator: 'GT' | 'LT'
  threshold: number
  forSeconds: number
  severity: 'INFO' | 'WARN' | 'CRIT'
  enabled: boolean
}

export interface RuleStatus {
  rule: Rule
  metric?: MetricDef
  value?: number
  breachedSince?: string
}

export interface HistoryPoint {
  at: string
  rps: number
  p50: number
  p95: number
  p99: number
  clientErrors: number
  serverErrors: number
  sql: number
  online: number
  heapMb: number
  cpu: number
  dbActive: number
}

// ---- performance ----
export interface RouteStat {
  method: string
  route: string
  domain: string
  count: number
  perMinute: number
  p50: number
  p95: number
  p99: number
  clientErrorRate: number
  serverErrorRate: number
  sqlPerRequest: number
  sqlMs: number
  bytesOut: number
}

export interface Apm {
  routes: RouteStat[]
  latencyEdges: number[]
  latency: number[]
  server: ServerState
}

export interface Trace {
  id: string
  at: string
  method: string
  route: string
  domain: string
  status: number
  ms: number
  sqlCount: number
  sqlMs: number
  userId?: number
  errorCode?: string
  spans: { atMs: number; ms: number; sql: string; failed: boolean }[]
}

export interface SqlStat {
  sql: string
  count: number
  totalMs: number
  averageMs: number
  maxMs: number
  failures: number
  lastRoute?: string
}

export interface Jobs {
  game: { name: string; runs: number; averageMs: number; maxMs: number; failures: number }[]
  console: {
    name: string
    everySeconds: number
    lastRunAt?: string
    lastMs: number
    runs: number
    failures: number
    lastError?: string
  }[]
}

export interface Database {
  version: string
  tables: { name: string; rows: number; dataMb: number; indexMb: number }[]
  status: Record<string, number>
  lastMigration?: { version: string; description: string; installedOn: string; success: boolean }
}

export interface Problem {
  id: string
  level: 'WARN' | 'ERROR'
  title: string
  where: string
  count: number
  firstAt: string
  lastAt: string
  recent: { at: string; requestId?: string; message: string }[]
  stack?: string
  perMinute: number[]
}

// ---- analytics ----
export interface Bucket {
  label: string
  count: number
}

export interface Economy {
  supply: number
  agencies: number
  median: number
  average: number
  gini: number
  top10Share: number
  flows: { reason: string; issued: number; spent: number; count: number }[]
  days: { date: string; issued: number; spent: number; supply: number; byReason: Record<string, number> }[]
  balances: Bucket[]
  richest: { userId: number; agencyId: number; name: string; level: number; currency: number; issued30d: number }[]
  mismatches: { agencyId: number; name: string; currency: number; ledger: number }[]
  /** share of all money held by the poorest 0%, 5%, … 100% */
  lorenz: number[]
}

export interface PlayerStats {
  days: { date: string; dau: number; wau: number; mau: number; newUsers: number }[]
  cohorts: { date: string; size: number; returned: number[] }[]
  funnel: { id: string; label: string; count: number }[]
  loginHours: number[][]
  levels: Bucket[]
  firstUnlockMinutes: Bucket[]
  guests: number
  google: number
  /** the last seven days, counted on every day */
  growth: { date: string; joined: number; stayed: number; returned: number; left: number }[]
  leavers: Leaver[]
}

/** Played on at least three days, then stopped. */
export interface Leaver {
  userId: number
  agencyId?: number
  agency?: string
  level: number
  currency: number
  lastLogin: string
  loginDays: number
  releases: number
  lastScreen?: string
}

export interface AuctionLot {
  id: number
  artist: string
  grade: string
  session: string
  startPrice: number
  price: number
  status: 'OPEN' | 'SOLD' | 'UNSOLD'
  leader?: string
  bids: number
}

export interface Auctions {
  rounds: {
    id: number
    opensAt: string
    closesAt: string
    status: string
    extendCount: number
    bidders: number
    bids: number
    lots: AuctionLot[]
  }[]
  grades: { grade: string; offered: number; sold: number; averageStart: number; averagePrice: number; topPrice: number }[]
  bids: { id: number; agency: string; artist: string; amount: number; status: string; at: string }[]
}

export interface Content {
  songs: {
    id: number
    genre: string
    title: string
    order: number
    requiredScore: number
    requiredRevenue: number
    unlocked: number
    attempts: number
    passed: number
  }[]
  releases: { date: string; genre: string; count: number }[]
  scores: number[]
  parts: Bucket[]
  gigs: { kind: string; count: number; paid: number }[]
  rooms: { type: string; level: number; count: number }[]
  grades: Bucket[]
  agencies: number
  endings: number
}

// ---- players ----
export type AccountStatus = 'ACTIVE' | 'SUSPENDED' | 'BANNED'

export interface FoundPlayer {
  userId: number
  provider: string
  status: AccountStatus
  createdAt: string
  lastLoginAt?: string
  agencyId?: number
  agencyName?: string
  level?: number
  currency?: number
  releases: number
  unlocked: number
  openRisks: number
  lastSeenAt?: string
}

export interface Sanction {
  id: number
  kind: 'WARNING' | 'SUSPEND' | 'BAN' | 'LIFT'
  reason: string
  startsAt: string
  endsAt?: string
  adminLoginId: string
  createdAt: string
}

export interface GrantLog {
  id: number
  action: 'GRANT' | 'REVOKE'
  currencyDelta: number
  itemName?: string
  itemQty: number
  reason: string
  beforeValue: number
  afterValue: number
  adminLoginId: string
  createdAt: string
}

export interface PlayerDetail {
  user: {
    userId: number
    provider: string
    status: AccountStatus
    createdAt: string
    lastLoginAt?: string
    agencyId?: number
    agencyName?: string
    level?: number
    currency?: number
  }
  artists: number
  releases: number
  unlockedSongs: number
  trueEndingAt?: string
  unclaimedMail: number
  ledger: { id: number; delta: number; balanceAfter: number; reason: string; at: string }[]
  sanctions: Sanction[]
  audits: GrantLog[]
  items: { itemId: number; code: string; name: string; quantity: number }[]
}

export interface Dossier {
  userId: number
  lastSeenAt?: string
  gameStartedAt?: string
  endingAt?: string
  exp: number
  artists: {
    id: number
    name: string
    grade: string
    origin: string
    status: string
    skills: { session: string; exp: number; rank: number; limitRank: number }[]
  }[]
  rooms: { type: string; level: number }[]
  balances: { at: string; balance: number; delta: number; reason: string }[]
  timeline: { at: string; kind: string; title?: string; amount?: number; detail?: string }[]
  loginDays: string[]
  risks: RiskCase[]
  earned: number
  spent: number
}

export interface RiskCase {
  id: number
  userId: number
  agency?: string
  provider: string
  accountStatus: AccountStatus
  kind: string
  label: string
  normal: string
  score: number
  evidence: string
  status: 'OPEN' | 'DISMISSED' | 'SANCTIONED'
  hits: number
  firstSeenAt: string
  lastSeenAt: string
  closedAt?: string
  closedBy?: string
  closeNote?: string
}

// ---- operations ----
export interface Control {
  maintenance: { enabled: boolean; startsAt?: string; endsAt?: string; message: string; allowUserIds: number[] }
  active: boolean
  channels: { id: string; label: string; locks: string; locked: boolean; message?: string }[]
}

export interface BalanceSpec {
  target: string
  group: string
  label: string
  unit: string
  size: number
  decimal: boolean
  min: number
  max: number
  increasing: boolean
  labels: string[]
  lock?: string
}

export interface BalanceValue {
  spec: BalanceSpec
  value: string
}

export type PatchStatus = 'DRAFT' | 'REVIEW' | 'REJECTED' | 'SCHEDULED' | 'APPLIED' | 'ROLLED_BACK' | 'FAILED' | 'CANCELLED'

export interface Patch {
  id: number
  title: string
  note: string
  status: PatchStatus
  author: string
  authorId: number
  reviewer?: string
  reviewNote?: string
  reviewedAt?: string
  applyAt?: string
  appliedAt?: string
  rollbackOf?: number
  failure?: string
  createdAt: string
  changes: { target: string; oldValue: string; newValue: string }[]
  forecast?: string
}

export interface ImpactWindow {
  activeAgencies: number
  releases: number
  averageScore: number
  averageRevenue: number
  unlocks: number
  issued: number
  spent: number
  trainings: number
  gigs: number
}

export interface Impact {
  appliedAt: string
  hours: number
  before: ImpactWindow
  after: ImpactWindow
}

export interface Segment {
  minLevel?: number
  maxLevel?: number
  provider?: string
  activeDays?: number
  inactiveDays?: number
  ending?: boolean
  agencyIds?: number[]
}

export interface Campaign {
  id: number
  kind: 'MAIL' | 'NOTICE'
  title: string
  body: string
  currencyAmount: number
  itemId?: number
  itemName?: string
  itemQty: number
  segment: string
  reason: string
  status: 'SCHEDULED' | 'SENDING' | 'DONE' | 'CANCELLED'
  sendAt: string
  targetCount: number
  sentCount: number
  claimedCount?: number
  author: string
  finishedAt?: string
  createdAt: string
}

export interface Item {
  id: number
  code: string
  name: string
  type?: string
}

export interface Operator {
  id: number
  loginId: string
  role: Role
  enabled: boolean
  lastLoginAt?: string
  createdAt: string
}

export interface AuditEntry {
  id: number
  at: string
  adminId?: number
  adminLoginId?: string
  action: string
  targetType: string
  targetId: string
  summary: string
  detail: string
  prevHash: string
  hash: string
}

export interface Verification {
  intact: boolean
  checked: number
  brokenAt?: number
  lastHash: string
}

/** The last hour, one value per finished minute. */
export interface Timeline {
  at: string[]
  channels: { id: string; label: string; count: number[]; p95: number[]; clientErrors: number[]; serverErrors: number[] }[]
  latencyEdges: number[]
  latency: number[][]
}

export interface GameMinute {
  at: string
  issued: number
  spent: number
  byReason: Record<string, number>
}

export interface PriceStep {
  lotId: number
  agency: string
  amount: number
  at: string
}

export interface AuditDay {
  date: string
  adminLoginId?: string
  action: string
  count: number
}

// ---- traffic, flows, sessions and the app itself ----
export interface TrafficLine {
  rps: (number | null)[]
  p95: (number | null)[]
  errorRate: (number | null)[]
  online: (number | null)[]
}
export interface TrafficPart {
  name: string
  label: string
  total: number
  errorRate: number
  p95: number
  requests: number[]
}
export interface TrafficSummary {
  requests: number
  averageRps: number
  rps?: { at: string; value: number }
  online?: { at: string; value: number }
  errorRate: number
  p95: number
  bytesIn: number
  bytesOut: number
}
export interface Traffic {
  hours: number
  stepSeconds: number
  at: string[]
  line: TrafficLine
  compared: TrafficLine
  now: TrafficSummary
  before: TrafficSummary
  channels: TrafficPart[]
  clients: TrafficPart[]
  statuses: TrafficPart[]
  bytesIn: number[]
  bytesOut: number[]
  /** [requests per second, p95] */
  minutes: [number, number][]
  load: { rpsFrom: number; rpsTo: number; p95: number; worst: number }[]
  talkers: { userId: number; requests: number; peakPerMinute: number; refused: number; lastSeenAt: string }[]
}
export interface TrafficWeek {
  cells: { weekday: number; hour: number; rps: number; online: number }[]
  quiet?: { weekday: number; hour: number; hours: number; rps: number; online: number; shareOfPeak: number }
  weeks: number
}

export interface ScreenStat {
  id: string
  label: string
  room: RoomId
  visits: number
  sessions: number
  dwell: number
  dwell90: number
  exits: number
  bounces: number
  taps: number
  apiErrors: number
  exceptions: number
  fps?: number
}
export interface TapStat {
  screen: string
  name: string
  /** the text on the button, or what it is for */
  caption: string
  taps: number
  sessions: number
  rage: number
}
export interface Flows {
  sessions: number
  allSessions: number
  names: { id: string; label: string; room: RoomId }[]
  screens: ScreenStat[]
  moves: { from: string; to: string; count: number }[]
  buttons: TapStat[]
  platforms: string[]
  versions: string[]
}
export interface FlowPath {
  start: string
  forward: boolean
  sessions: number
  nodes: { step: number; id: string; label: string; count: number }[]
  links: { step: number; from: string; to: string; count: number }[]
}
export interface FunnelStep {
  key: string
  label: string
  sessions: number
  medianSeconds?: number
  lostAt: { from: string; to: string; count: number }[]
}
export interface PlaySession {
  id: number
  userId: number
  agency?: string
  platform: string
  version: string
  device: string
  os: string
  startedAt: string
  lastAt: string
  playMs: number
  live: boolean
  screen: string
  screens: number
  taps: number
  apiErrors: number
  exceptions: number
  crashed: boolean
  startMs?: number
}
export interface PlayEvent {
  seq: number
  at: string
  kind: 'SCREEN' | 'TAP' | 'API_ERROR' | 'EXCEPTION' | 'PERF' | 'NET' | 'GUIDE' | 'START' | 'PAUSE' | 'RESUME' | 'END' | 'CRASH'
  name: string
  label: string
  prev: string
  ms?: number
  value?: number
  extra?: number
  detail?: string
}
export interface Replay {
  session: PlaySession
  events: PlayEvent[]
  money: { at: string; delta: number; balance: number; reason: string }[]
  cut: boolean
}
export interface SessionStats {
  days: { date: string; sessions: number; users: number; median: number; p90: number; perUser: number }[]
  lengths: { label: string; count: number }[]
  sessions: number
  users: number
  median: number
  p90: number
  screensPerSession: number
  endings: { label: string; count: number }[]
}
export interface ClientHealth {
  sessions: number
  crashes: number
  crashFree: number
  exceptions: number
  fpsMedian: number
  fpsLow: number
  frozenShare: number
  startMedian: number
  start90: number
  playerMs: number
  serverMs: number
  days: { date: string; sessions: number; crashFree: number; versions: Record<string, number> }[]
  versions: { name: string; sessions: number; users: number; crashFree: number; exceptionsPer100: number; fps?: number; startSeconds?: number }[]
  devices: { name: string; os: string; sessions: number; users: number; fps: number; fpsLow: number; frozen: number; memoryMb: number; crashes: number }[]
  screens: { screen: string; label: string; samples: number; low: number; median: number; high: number; frozen: number }[]
  fps: { label: string; count: number }[]
  problems: { name: string; count: number; sessions: number; users: number; versions: string[]; screens: string[]; first: string; last: string; detail?: string; sampleSession: number }[]
  apiProblems: { route: string; status: number; code: string; count: number; users: number; waitedMs: number }[]
  latency: { at: string; player?: number; server?: number }[]
}
