export type PlanMonthRange = { startMonth: number; endMonth: number }
export const fullPlanMonthRange: PlanMonthRange = { startMonth: 0, endMonth: 9 }
const monthNames = ['September', 'October', 'November', 'December', 'January', 'February', 'March', 'April', 'May', 'June']
const monthAbbreviations = ['Sep', 'Oct', 'Nov', 'Dec', 'Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun']

export function schoolYearMonths(schoolYear: string) {
  const match = /^\s*(\d{4})\s*[/\-–]\s*(\d{4})\s*$/.exec(schoolYear)
  if (!match) return null
  const first = Number(match[1])
  if (first < 1 || first > 9998 || Number(match[2]) !== first + 1) return null
  return monthNames.map((name, index) => ({ name, shortName: monthAbbreviations[index], year: index < 4 ? first : first + 1 }))
}

export function movePlanMonthBoundary(current: PlanMonthRange, boundary: 'start' | 'end', value: number): PlanMonthRange {
  if (!Number.isFinite(value)) return current
  const month = Math.max(0, Math.min(9, Math.round(value)))
  return boundary === 'start' ? { ...current, startMonth: Math.min(month, current.endMonth) }
    : { ...current, endMonth: Math.max(month, current.startMonth) }
}
