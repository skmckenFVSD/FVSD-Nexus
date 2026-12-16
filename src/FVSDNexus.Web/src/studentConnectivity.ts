export type ConnectivityBes = { value: number; maximum: number; risk: string; questionBank: string }
export type ConnectivityStudent = { id: string; name: string; obfuscatedName?: string; asn?: string; obfuscatedAsn?: string; grade?: string;
  teacherSection?: { id: string; teacherName?: string } }
export type ConnectivitySubject = { student: ConnectivityStudent; surveyId?: string }
export type ConnectivityHistoryRecord = { id: string; schoolYear: string; period: number; surveyDate?: string; gradeAtSurvey?: string; bes: ConnectivityBes }
export type ConnectivitySurvey = ConnectivityHistoryRecord & { schoolAtSurvey?: string; teacherAtSurvey?: string;
  answers: { number: number; question: string; answer?: string }[] }

export class ConnectivityRequestError extends Error {
  readonly status: number
  constructor(message: string, status: number) { super(message); this.status = status }
}
export async function getConnectivityJson<T>(url: string, signal: AbortSignal): Promise<T> {
  const response = await fetch(url, { credentials: 'include', cache: 'no-store', signal })
  if (!response.ok) {
    const problem = await response.json().catch(() => null)
    throw new ConnectivityRequestError(problem?.title ?? `Connectivity could not be loaded (${response.status}).`, response.status)
  }
  return response.json()
}
export const connectivityPeriodLabel = (period: number) => period === 1 ? 'Fall' : 'Spring'
export const connectivityStudentName = (student: ConnectivityStudent, obfuscated: boolean) => obfuscated ? student.obfuscatedName || 'Student (masked)' : student.name
export function connectivityDate(value?: string) {
  if (!value) return 'Date not recorded'
  const date = new Date(/^\d{4}-\d{2}-\d{2}$/.test(value) ? `${value}T12:00:00-07:00` : value)
  return Number.isNaN(date.valueOf()) ? 'Date not recorded' : date.toLocaleDateString('en-CA', { timeZone: 'America/Edmonton', year: 'numeric', month: 'short', day: 'numeric' })
}
export function connectivityBesTone(risk: string): 'success' | 'warning' | 'danger' | 'neutral' {
  return risk === 'Low Concern' ? 'success' : risk === 'Moderate Concern' ? 'warning' : risk === 'High Concern' ? 'danger' : 'neutral'
}
export function connectivityHistoryVisible(group: string) {
  return ['homeroom', 'foundations'].includes(group.trim().toLowerCase())
}
export function visibleConnectivityHistory(records: ConnectivityHistoryRecord[], currentSchoolYear: string, view: 'current' | 'previous') {
  const normalize = (value: string) => value.replace(/\D/g, '')
  return records.filter(record => (normalize(record.schoolYear) === normalize(currentSchoolYear)) === (view === 'current'))
    .sort((left, right) => normalize(right.schoolYear).localeCompare(normalize(left.schoolYear)) || right.period - left.period || (right.surveyDate ?? '').localeCompare(left.surveyDate ?? '') || left.id.localeCompare(right.id))
}
