import { useEffect, useState } from 'react'
import { Button, Dialog, Notice } from './components/ui'
import './AssessmentTestingSchedule.css'

type PeriodRule = { period: number; label: string; required: boolean; grades: number[]; completeByDate: string | null }
type TestingRule = { id: string; assessmentType: string; curriculum: string; schoolSpecificId: string | null; periods: PeriodRule[] }
type TestingSchedule = { schoolId: string; schoolYear: string; rules: TestingRule[] }
type Props = { open: boolean; schoolId: string; schoolName: string; onClose: () => void }
const periods = ['Fall', 'Winter', 'Spring']

function gradeLabels(grades: number[]) {
  const sorted = [...new Set(grades)].sort((a, b) => a - b)
  const labels: string[] = sorted.includes(0) ? ['Kindergarten'] : []
  const numbered = sorted.filter(grade => grade >= 1 && grade <= 12)
  for (let index = 0; index < numbered.length; index++) {
    const start = numbered[index]
    let end = start
    while (numbered[index + 1] === end + 1) end = numbered[++index]
    labels.push(start === end ? `Grade ${start}` : `Grades ${start}–${end}`)
  }
  if (sorted.includes(13)) labels.push('Collegiate')
  if (sorted.includes(14)) labels.push('Graduated')
  return labels.join(', ')
}
function deadline(value: string | null) {
  return value ? new Intl.DateTimeFormat('en-CA', { month: 'long', day: 'numeric', year: 'numeric', timeZone: 'UTC' })
    .format(new Date(`${value.slice(0, 10)}T00:00:00Z`)) : 'Deadline not set'
}

export function AssessmentTestingSchedule({ open, schoolId, schoolName, onClose }: Props) {
  const [data, setData] = useState<TestingSchedule | null>(null)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const [retry, setRetry] = useState(0)
  useEffect(() => {
    setData(null); setError('')
    if (!open || !schoolId) { setLoading(false); return }
    const controller = new AbortController()
    setLoading(true)
    void (async () => {
      try {
        const response = await fetch(`/api/assessments/testing-matrix/${encodeURIComponent(schoolId)}`,
          { credentials: 'include', cache: 'no-store', signal: controller.signal })
        if (!response.headers.get('content-type')?.includes('json')) throw new Error('Reconnect your Microsoft session to load the testing schedule.')
        const result = await response.json()
        if (!response.ok) throw new Error(result.title ?? 'The testing schedule could not be loaded.')
        if (!controller.signal.aborted) setData(result as TestingSchedule)
      } catch (reason) {
        if (!controller.signal.aborted) setError(reason instanceof Error ? reason.message : 'The testing schedule could not be loaded.')
      } finally { if (!controller.signal.aborted) setLoading(false) }
    })()
    return () => controller.abort()
  }, [open, schoolId, retry])
  const curricula = [...new Set(data?.rules.map(rule => rule.curriculum) ?? [])]
  return <Dialog open={open} title="Testing schedule" description={schoolName ? `${schoolName}${data ? ` · ${data.schoolYear}` : ''}` : undefined}
    className="assessment-testing-schedule" closeLabel="Close testing schedule" onClose={onClose}
    footer={<Button onClick={onClose}>Close</Button>}>
    {!schoolId ? <Notice tone="info">Select a school in Filters to view its testing schedule.</Notice> : null}
    {loading ? <p role="status">Loading testing schedule…</p> : null}
    {error ? <Notice tone="danger" action={<Button variant="secondary" size="small" onClick={() => setRetry(value => value + 1)}>Try again</Button>}>{error}</Notice> : null}
    {data ? <>
      <p className="assessment-testing-schedule__intro">Requirements for all curricula and periods in this school year, including any school-specific changes.</p>
      {data.rules.length === 0 ? <Notice tone="info">No testing schedule has been published for this school and school year.</Notice> : null}
      {curricula.map(curriculum => <section key={curriculum} aria-label={`${curriculum} testing schedule`}>
        <h3>{curriculum}</h3>
        <div className="assessment-testing-schedule__table" tabIndex={0} role="region" aria-label={`${curriculum} requirements`}>
          <table className="ui-table">
            <caption className="sr-only">{curriculum} assessments by period</caption>
            <thead><tr><th scope="col">Assessment</th>{periods.map(period => <th scope="col" key={period}>{period}</th>)}</tr></thead>
            <tbody>{data.rules.filter(rule => rule.curriculum === curriculum).map(rule => <tr key={rule.id}>
              <th scope="row"><strong>{rule.assessmentType}</strong><small>{rule.schoolSpecificId ? 'School schedule' : 'Division schedule'}</small></th>
              {periods.map((label, index) => {
                const period = rule.periods.find(item => item.period === index + 1)
                return <td key={label}>{period?.required ? <>
                  <strong>Required</strong><span>{gradeLabels(period.grades)}</span>
                  <span className="assessment-testing-schedule__deadline">{period.completeByDate ? 'Complete by ' : ''}{deadline(period.completeByDate)}</span>
                </> : <span className="assessment-testing-schedule__not-required">Not required</span>}</td>
              })}
            </tr>)}</tbody>
          </table>
        </div>
      </section>)}
    </> : null}
  </Dialog>
}
