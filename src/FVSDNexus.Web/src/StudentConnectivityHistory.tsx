import { useEffect, useId, useState } from 'react'
import { Eye, RefreshCw } from 'lucide-react'
import { Badge, Button, Notice } from './components/ui'
import { ContextHelpButton } from './ContextHelpButton'
import { helpTopics } from './helpTopics'
import { ConnectivitySurveyViewer } from './StudentConnectivitySurvey'
import { connectivityBesTone, connectivityDate, connectivityPeriodLabel, ConnectivityRequestError, getConnectivityJson, visibleConnectivityHistory } from './studentConnectivity'
import type { ConnectivityHistoryRecord, ConnectivityStudent, ConnectivitySubject } from './studentConnectivity'
import './AssessmentHistory.css'

export function StudentConnectivityHistory({ student, teacherSectionId, currentSchoolYear, studentDisplayMode }: {
  student: ConnectivityStudent; teacherSectionId: string; currentSchoolYear: string; studentDisplayMode: 'real' | 'obfuscated'
}) {
  const headingId = useId()
  const [yearView, setYearView] = useState<'current' | 'previous'>('current')
  const [records, setRecords] = useState<ConnectivityHistoryRecord[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [reconnect, setReconnect] = useState(false)
  const [refresh, setRefresh] = useState(0)
  const [subject, setSubject] = useState<ConnectivitySubject | null>(null)
  useEffect(() => { setYearView('current'); setSubject(null) }, [student.id, teacherSectionId])
  useEffect(() => {
    const controller = new AbortController()
    setLoading(true); setError(''); setReconnect(false); setRecords([])
    getConnectivityJson<ConnectivityHistoryRecord[]>(`/api/connectivity/teacher-sections/${encodeURIComponent(teacherSectionId)}/students/${encodeURIComponent(student.id)}/history`, controller.signal)
      .then(value => { if (!controller.signal.aborted) setRecords(value) })
      .catch((failure: Error) => { if (!controller.signal.aborted) { setError(failure.message); setReconnect(failure instanceof ConnectivityRequestError && failure.status === 401) } })
      .finally(() => { if (!controller.signal.aborted) setLoading(false) })
    return () => controller.abort()
  }, [student.id, teacherSectionId, refresh])
  const visible = visibleConnectivityHistory(records, currentSchoolYear, yearView)
  return <section className="student-assessment-panel assessment-history-panel connectivity-history-panel card" aria-labelledby={headingId} data-help-topic={helpTopics.connectivityHistory}>
    <header className="student-assessment-heading"><div><h2 id={headingId}>Student Connectivity History</h2><p>Saved wellness surveys and calculated BES results.</p></div>
      <div className="student-assessment-actions"><ContextHelpButton topic={helpTopics.connectivityHistory} label="Help with Connectivity history" iconOnly />
        <Button variant="secondary" size="small" icon={<RefreshCw aria-hidden="true" />} disabled={loading} onClick={() => setRefresh(value => value + 1)}>Refresh</Button></div>
    </header>
    <div className="assessment-history-body"><div className="assessment-history-toolbar"><div className="assessment-year-tabs" role="group" aria-label="Connectivity school years">
      <Button size="small" variant={yearView === 'current' ? 'primary' : 'ghost'} aria-pressed={yearView === 'current'} onClick={() => setYearView('current')}>Current Year</Button>
      <Button size="small" variant={yearView === 'previous' ? 'primary' : 'ghost'} aria-pressed={yearView === 'previous'} onClick={() => setYearView('previous')}>Previous Years</Button>
    </div></div>
      {loading ? <div className="assessment-history-loading" role="status">Loading Connectivity history…</div> : reconnect ? <Notice tone="info" title="Reconnect Microsoft services">Refresh your Microsoft connection to load Connectivity history. <a href="/api/auth/signin">Reconnect</a></Notice>
        : error ? <Notice tone="danger">{error} <Button variant="secondary" size="small" onClick={() => setRefresh(value => value + 1)}>Retry</Button></Notice>
        : visible.length ? <div className="assessment-history-list">{visible.map(record => <article className="assessment-history-record connectivity-history-record" key={record.id}>
          <div><span>School year</span><strong>{record.schoolYear}</strong></div><div><span>Period</span><strong>{connectivityPeriodLabel(record.period)}</strong></div>
          <div><span>Survey date</span><strong>{connectivityDate(record.surveyDate)}</strong></div>
          <div><span>BES score</span><strong>{record.bes.value} / {record.bes.maximum}</strong></div>
          <div><span>BES concern</span><Badge tone={connectivityBesTone(record.bes.risk)}>{record.bes.risk}</Badge></div>
          <Button variant="secondary" size="small" icon={<Eye aria-hidden="true" />} aria-label={`View ${record.schoolYear} ${connectivityPeriodLabel(record.period)} Connectivity survey`}
            onClick={() => setSubject({ student: { ...student, teacherSection: { id: teacherSectionId } }, surveyId: record.id })}>View</Button>
        </article>)}</div> : <Notice tone="info">No Connectivity surveys were found for {yearView === 'current' ? currentSchoolYear : 'previous school years'}.</Notice>}
    </div>
    {subject ? <ConnectivitySurveyViewer subject={subject} obfuscated={studentDisplayMode === 'obfuscated'} onClose={() => setSubject(null)} /> : null}
  </section>
}
