import {
  Activity, AudioLines, BellRing, Bug, ChartSpline, Coins, Gavel, History, KeyRound, ListMusic, Mails, Package, PanelsTopLeft,
  Route, ScrollText, Search, ShieldAlert, SlidersVertical, Smartphone, UsersRound, type LucideIcon,
} from 'lucide-react'

export interface Place {
  path: string
  label: string
  icon: LucideIcon
  /** extra words the command palette finds it by */
  words: string
  admin?: boolean
}

export const NAV: { title: string; places: Place[] }[] = [
  {
    title: '관제',
    places: [
      { path: '/', label: '컨트롤 룸', icon: AudioLines, words: '실시간 모니터링 live' },
      { path: '/traffic', label: '트래픽', icon: ChartSpline, words: 'rps 동시 접속 전송량 요일 점검 시간 부하' },
      { path: '/server', label: '서버 성능', icon: Activity, words: 'apm 응답 시간 sql 추적 db 작업' },
      { path: '/client', label: '앱 상태', icon: Smartphone, words: 'fps 크래시 예외 버전 기기 프레임' },
      { path: '/errors', label: '서버 오류', icon: Bug, words: 'exception 로그' },
      { path: '/alerts', label: '경보·인시던트', icon: BellRing, words: 'alert 규칙 장애' },
    ],
  },
  {
    title: '유저',
    places: [
      { path: '/flows', label: '화면 흐름', icon: Route, words: '경로 이탈 퍼널 버튼 체류 동선' },
      { path: '/sessions', label: '세션', icon: History, words: '접속 중 다시 보기 재생 플레이 시간' },
      { path: '/players', label: '성장·잔존', icon: UsersRound, words: 'dau 리텐션 퍼널 복귀 이탈 위험' },
    ],
  },
  {
    title: '게임',
    places: [
      { path: '/economy', label: '경제', icon: Coins, words: '재화 인플레이션 지니' },
      { path: '/auctions', label: '경매', icon: Gavel, words: '입찰 낙찰' },
      { path: '/content', label: '곡·콘텐츠', icon: ListMusic, words: '해금 발매 평점' },
    ],
  },
  {
    title: '운영',
    places: [
      { path: '/users', label: '유저 검색', icon: Search, words: '지급 회수 제재 정지' },
      { path: '/risks', label: '제재 센터', icon: ShieldAlert, words: '이상 행위 어뷰징 밴' },
      { path: '/campaigns', label: '우편·공지', icon: Mails, words: '전체 발송 보상 예약' },
      { path: '/balance', label: '밸런스 패치', icon: SlidersVertical, words: '시뮬레이션 롤백 수치' },
      { path: '/switches', label: '점검·기능 스위치', icon: PanelsTopLeft, words: 'maintenance 잠금 mute' },
    ],
  },
  {
    title: '관리',
    places: [
      { path: '/items', label: '아이템', icon: Package, words: '등록 코드' },
      { path: '/operators', label: '운영자 계정', icon: KeyRound, words: '권한 비밀번호', admin: true },
      { path: '/audit', label: '감사 로그', icon: ScrollText, words: '이력 해시 검증' },
    ],
  },
]
