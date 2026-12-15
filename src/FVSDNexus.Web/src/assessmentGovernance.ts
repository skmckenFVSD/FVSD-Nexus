// Keep in step with AssessmentAccessPolicy and AssessmentGovernance in the API.
export function assessmentPeriodForDate(value: string): number | null {
  const [year, month, day] = value.slice(0, 10).split('-').map(Number)
  const date = new Date(Date.UTC(year, month - 1, day))
  if (!year || date.getUTCFullYear() !== year || date.getUTCMonth() !== month - 1 || date.getUTCDate() !== day) return null
  if (month >= 9 && month <= 12) return 1
  if (month >= 1 && month <= 3) return 2
  if (month >= 4 && month <= 6) return 3
  return null
}

export function currentAssessmentPeriod(now = new Date()): number | null {
  return assessmentPeriodForDate(new Intl.DateTimeFormat('en-CA', {
    timeZone: 'America/Edmonton', year: 'numeric', month: '2-digit', day: '2-digit',
  }).format(now))
}

// Display timing follows the approved period months within the schedule's school year.
export function assessmentWindowStatus(schoolYear: string, period: number, now = new Date()): 'upcoming' | 'current' | 'closed' | null {
  const years = schoolYear.split('/').map(part => Number(part.trim()))
  if (years.length !== 2 || !Number.isInteger(years[0]) || years[0] < 1000 || years[1] !== years[0] + 1 || ![1, 2, 3].includes(period)) return null
  const today = new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Edmonton', year: 'numeric', month: '2-digit', day: '2-digit' }).format(now)
  const starts = [`${years[0]}-09-01`, `${years[1]}-01-01`, `${years[1]}-04-01`]
  const ends = [`${years[1]}-01-01`, `${years[1]}-04-01`, `${years[1]}-07-01`]
  return today < starts[period - 1] ? 'upcoming' : today >= ends[period - 1] ? 'closed' : 'current'
}

export function assessmentDateInSchoolYear(value: string, schoolYear: string): boolean {
  const years = schoolYear.split('/').map(part => Number(part.trim()))
  const [year, month] = value.slice(0, 10).split('-').map(Number)
  return assessmentPeriodForDate(value) !== null && years.length === 2 && years[1] === years[0] + 1
    && year === (month >= 9 ? years[0] : years[1])
}

function assessmentRole(role: string) {
  switch (role.trim().toLowerCase()) {
    case 'school administration': case 'administrator': case 'school administrator': return 'school administrator'
    case 'data analyst': case 'data analyst (administrator)': case 'data administrator': return 'data administrator'
    default: return role.trim().toLowerCase()
  }
}

export function assessmentPermissions(role: string, recordYear: string | undefined, currentYear: string,
  recordPeriod: number | null | undefined, currentPeriod = currentAssessmentPeriod()) {
  const normalizedRole = assessmentRole(role)
  const sameYear = Boolean(recordYear?.trim() && currentYear.trim()
    && recordYear.replaceAll(' ', '') === currentYear.replaceAll(' ', ''))
  const dataAdmin = normalizedRole === 'data administrator'
  const schoolAdmin = normalizedRole === 'school administrator'
  return {
    canDelete: sameYear && (dataAdmin || schoolAdmin),
    canEdit: sameYear && [1, 2, 3].includes(recordPeriod ?? 0)
      && (dataAdmin || ((schoolAdmin || normalizedRole === 'teacher') && currentPeriod !== null && recordPeriod === currentPeriod)),
  }
}
