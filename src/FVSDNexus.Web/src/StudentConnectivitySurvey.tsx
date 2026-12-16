import { useEffect, useId, useState } from 'react'
import { CircleCheck, CircleX } from 'lucide-react'
import { Badge, Button, Dialog, Field, Notice } from './components/ui'
import { helpTopics } from './helpTopics'
import { connectivityBesTone, connectivityDate as surveyDate, connectivityPeriodLabel as periodLabel, connectivityStudentName as studentName, getConnectivityJson as getJson } from './studentConnectivity'
import type { ConnectivitySubject as Subject, ConnectivitySurvey as Survey } from './studentConnectivity'
import './StudentConnectivitySurvey.css'

export function ConnectivitySurveyViewer({ subject, obfuscated, onClose }: { subject: Subject; obfuscated: boolean; onClose: () => void }) {
  const [surveys, setSurveys] = useState<Survey[]>([])
  const [selectedId, setSelectedId] = useState(subject.surveyId ?? '')
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [retry, setRetry] = useState(0)
  const fieldId = useId()
  useEffect(() => {
    const controller = new AbortController()
    setLoading(true); setError(''); setSurveys([])
    getJson<Survey[]>(`/api/connectivity/teacher-sections/${encodeURIComponent(subject.student.teacherSection!.id)}/students/${encodeURIComponent(subject.student.id)}/surveys`, controller.signal)
      .then(value => { if (!controller.signal.aborted) { setSurveys(value); setSelectedId(value.some(item => item.id === subject.surveyId) ? subject.surveyId! : value[0]?.id ?? '') } })
      .catch((failure: Error) => { if (!controller.signal.aborted) setError(failure.message) })
      .finally(() => { if (!controller.signal.aborted) setLoading(false) })
    return () => controller.abort()
  }, [subject, retry])
  const survey = surveys.find(item => item.id === selectedId)
  const questionGroups = survey ? [1, 6, 11].map(start => ({ start,
    answers: survey.answers.filter(answer => answer.number >= start && answer.number < start + 5),
  })).filter(group => group.answers.length > 0) : []
  return <Dialog open title="View survey" description={`${studentName(subject.student, obfuscated)} · Student Connectivity`}
    className="connectivity-survey-dialog" helpTopic={helpTopics.connectivitySurvey} onClose={onClose}
    footer={<Button variant="secondary" onClick={onClose}>Close</Button>}>
    {loading ? <Notice tone="info" role="status">Loading saved surveys…</Notice> : error ? <Notice tone="danger" role="alert">{error} <Button variant="secondary" onClick={() => setRetry(value => value + 1)}>Retry</Button></Notice>
      : surveys.length === 0 ? <Notice tone="info">No saved Fall or Spring surveys are available for this student.</Notice> : <>
        <Field id={fieldId} label="Saved survey"><select id={fieldId} value={selectedId} onChange={event => setSelectedId(event.target.value)}>
          {surveys.map(item => <option key={item.id} value={item.id}>{item.schoolYear} · {periodLabel(item.period)} · {surveyDate(item.surveyDate)}</option>)}
        </select></Field>
        {survey ? <><div className="connectivity-survey__summary"><dl className="connectivity-survey__details">
          <div><dt>School year</dt><dd>{survey.schoolYear}</dd></div><div><dt>Period</dt><dd>{periodLabel(survey.period)}</dd></div>
          <div><dt>Survey date</dt><dd>{surveyDate(survey.surveyDate)}</dd></div><div><dt>Grade at survey</dt><dd>{survey.gradeAtSurvey || 'Not recorded'}</dd></div>
          <div><dt>School at survey</dt><dd>{survey.schoolAtSurvey || 'Not recorded'}</dd></div><div><dt>Teacher at survey</dt><dd>{survey.teacherAtSurvey || 'Not recorded'}</dd></div>
        </dl>{survey.bes ? <section className="connectivity-survey__bes" aria-label="Benevolent Experiences Scale">
          <h3>Benevolent Experiences Scale (BES)</h3>
          <div><div><span>BES score</span><strong>{survey.bes.value} / {survey.bes.maximum}</strong></div>
            <div><span>BES concern</span><Badge tone={connectivityBesTone(survey.bes.risk)}>{survey.bes.risk}</Badge></div></div>
          <p>Calculated from YES answers to Questions 1–{survey.bes.maximum}. Unanswered and other responses count as zero.</p>
        </section> : null}</div><p className="connectivity-survey__read-only">Saved survey responses · Read only</p>
        <div className={`connectivity-survey__question-columns connectivity-survey__question-columns--${questionGroups.length}`}>
          {questionGroups.map(group => <section className="connectivity-survey__question-group" key={group.start}
            aria-label={group.start === 11 ? 'Optional questions 11–12' : `Questions ${group.start}–${group.start + 4}`}>
            <h3>{group.start === 11 ? 'Optional questions 11–12' : `Questions ${group.start}–${group.start + 4}`}</h3>
            <ol className="connectivity-survey__answers" start={group.start}>{group.answers.map(answer => {
              const response = answer.answer?.trim().toUpperCase()
              const binary = response === 'YES' || response === 'NO'
              const AnswerIcon = response === 'YES' ? CircleCheck : CircleX
              return <li key={answer.number} value={answer.number} className={binary ? 'connectivity-survey__answer--binary' : undefined}>
                <span className="connectivity-survey__question-number" aria-hidden="true">{answer.number}.</span>
                <h4>{answer.question}</h4>{binary ? <span className={`connectivity-survey__answer-icon connectivity-survey__answer-icon--${response === 'YES' ? 'yes' : 'no'}`}
                  role="img" aria-label={response === 'YES' ? 'Yes' : 'No'} title={response === 'YES' ? 'Yes' : 'No'}><AnswerIcon size={21} aria-hidden="true" /></span>
                  : <p>{answer.answer?.trim() ? answer.answer : 'Not recorded'}</p>}
              </li>
            })}</ol>
          </section>)}
        </div>{survey.answers.length === 0 ? <Notice tone="info">This saved survey has no recorded questions or responses.</Notice> : null}</> : null}
      </>}
  </Dialog>
}
