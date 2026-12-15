export type AssessmentHistoryRecord = {
  id: string; assessmentType: string; recordName: string; schoolYear: string; period: string; periodSortOrder: number
  assessmentDate?: string; gradeAtAssessment?: string; chronologicalAge?: string; curriculum?: string
  schoolAtAssessment?: string; courseNumber?: string; courseName?: string; teacherAtAssessment?: string; sectionNumber?: string
  totalCorrect?: number; totalError?: number; rawScore?: number; standardScore?: number; percentileRank?: string
  descriptiveTerm: string; descriptiveTermFill?: string; descriptiveTermFont?: string; exempt: boolean; exemptReason?: string
  eTag?: string; form?: string
}
export type AssessmentHistoryGroup = {
  assessmentType: string; contextLabel: 'Period' | 'Month' | 'Form'; scoreLabel: string
  scoreField: 'standardScore' | 'rawScore'; records: AssessmentHistoryRecord[]
}
export type StudentAssessmentHistoryResponse = { groups: AssessmentHistoryGroup[] }

// Section-group routing uses Numeracy; saved curriculum remains Mathematics.
export function assessmentHistoryFocus(value: string): 'Literacy' | 'Numeracy' | 'Foundations' | null {
  switch (value.trim().toLowerCase()) {
    case 'literacy': return 'Literacy'
    case 'numeracy': case 'mathematics': return 'Numeracy'
    case 'foundations': return 'Foundations'
    default: return null
  }
}

export function visibleAssessmentGroups(groups: AssessmentHistoryGroup[], schoolYear: string | undefined, view: 'current' | 'previous') {
  const normalized = (value: string | undefined) => (value ?? '').replace(/\s/g, '')
  return groups.map(group => ({ ...group, records: group.records.filter(record =>
    (normalized(record.schoolYear) === normalized(schoolYear)) === (view === 'current')) })).filter(group => group.records.length > 0)
}

export function assessmentContextValue(group: AssessmentHistoryGroup, record: AssessmentHistoryRecord) {
  if (group.contextLabel === 'Form') return record.form || 'Not recorded'
  if (group.contextLabel === 'Month') {
    // Assessment dates are calendar dates: retain the stored day/month without
    // shifting midnight across time zones on the viewing device.
    const date = record.assessmentDate ? new Date(`${record.assessmentDate.slice(0, 10)}T12:00:00Z`) : null
    return date && !Number.isNaN(date.getTime()) ? new Intl.DateTimeFormat('en-CA', { month: 'short', timeZone: 'UTC' }).format(date) : 'Not recorded'
  }
  return record.period
}
