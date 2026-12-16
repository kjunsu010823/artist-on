import type { BalanceSpec } from './types'

/** The server's rules for one value (BalanceCatalog.problem), repeated here so mistakes show while typing. */
export function problemOf(spec: BalanceSpec, value: string): string | null {
  const parts = value.split(',')
  if (spec.size > 0 && parts.length !== spec.size) return `값이 ${spec.size}개여야 합니다.`
  const pattern = spec.decimal ? /^\d{1,6}(\.\d{1,4})?$/ : /^\d{1,9}$/
  let previous = -Infinity
  for (const part of parts) {
    if (!pattern.test(part)) return spec.decimal ? '숫자(소수 4자리까지)만 쓸 수 있습니다.' : '0 이상의 정수만 쓸 수 있습니다.'
    const n = Number(part)
    if (n < spec.min || n > spec.max) return `${spec.min.toLocaleString()} ~ ${spec.max.toLocaleString()} 사이여야 합니다.`
    if (spec.increasing && n < previous) return '뒤로 갈수록 작아질 수 없습니다.'
    previous = n
  }
  if (spec.target === 'config:auction.grade.weights' && parts.reduce((s, p) => s + Number(p), 0) !== 100) return '합이 100이어야 합니다.'
  return null
}

/** Same number written differently ("0.10" and "0.1") is not a change. */
export const sameValue = (a: string, b: string) => {
  const x = a.split(',').map(Number)
  const y = b.split(',').map(Number)
  return x.length === y.length && x.every((v, i) => v === y[i])
}
