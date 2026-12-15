import { Button, Dialog } from './components/ui'
import { assessmentHelpTopic } from './helpTopics'
import { assessmentContextValue } from './assessmentHistory'
import type { AssessmentHistoryGroup, AssessmentHistoryRecord } from './assessmentHistory'

export function AssessmentHistoryDetails({ record, group, studentName, onClose }: {
  record: AssessmentHistoryRecord; group: AssessmentHistoryGroup; studentName: string; onClose: () => void
}) {
  const details: [string, string | number | undefined][] = [
    ['School year', record.schoolYear], [group.contextLabel, assessmentContextValue(group, record)],
    ['Assessment date', record.assessmentDate?.slice(0, 10)], ['Grade at assessment', record.gradeAtAssessment],
    [group.scoreLabel, record.exempt ? 'Exempt' : record[group.scoreField]], ['Descriptive term', record.exempt ? 'Exempt' : record.descriptiveTerm],
    ['Percentile rank', record.exempt ? undefined : record.percentileRank], ['Chronological age', record.chronologicalAge],
    ['School at assessment', record.schoolAtAssessment], ['Course', record.courseName || record.courseNumber],
    ['Teacher at assessment', record.teacherAtAssessment], ['Curriculum', record.curriculum],
  ]
  if (record.exempt) details.push(['Exempt reason', record.exemptReason])
  return <Dialog open title={`View ${record.assessmentType} Assessment`} description={studentName} helpTopic={assessmentHelpTopic(record.assessmentType)}
    className="assessment-history-details" onClose={onClose} footer={<Button variant="secondary" size="small" onClick={onClose}>Close</Button>}>
    <dl>{details.map(([label, value]) => <div key={label}><dt>{label}</dt><dd>{value ?? 'Not recorded'}</dd></div>)}</dl>
  </Dialog>
}
