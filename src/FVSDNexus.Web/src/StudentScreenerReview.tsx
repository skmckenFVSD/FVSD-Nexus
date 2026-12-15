import { useEffect, useId, useRef, useState } from 'react'
import type { ComponentProps } from 'react'
import { X } from 'lucide-react'
import { Button, Notice } from './components/ui'
import { StudentAssessmentPanel } from './AssessmentWorkspace'
import { ContextHelpButton } from './ContextHelpButton'
import { helpTopics } from './helpTopics'
import './StudentScreenerReview.css'

type HistoryProps = ComponentProps<typeof StudentAssessmentPanel>
export type ScreenerReviewSection = NonNullable<HistoryProps['teacherSection']>
export type ScreenerReviewSubject = {
  studentId: string; displayName: string; teacherSection: ScreenerReviewSection; schoolYear: string; periodLabel: string
  assessmentType?: string; historyFocus?: string
}
type Props = {
  subject: ScreenerReviewSubject; role: string; studentDisplayMode: HistoryProps['studentDisplayMode']
  onClose: () => void; onAssessmentChanged: () => void
}

export function StudentScreenerReview({ subject, role, studentDisplayMode, onClose, onAssessmentChanged }: Props) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  const [student, setStudent] = useState<HistoryProps['student'] | null>(null)
  const [error, setError] = useState('')
  const [retry, setRetry] = useState(0)
  useEffect(() => {
    const dialog = dialogRef.current
    dialog?.showModal()
    return () => { if (dialog?.open) dialog.close() }
  }, [])
  useEffect(() => {
    const controller = new AbortController()
    setStudent(null); setError('')
    void (async () => {
      try {
        const response = await fetch(`/api/assessments/teacher-sections/${encodeURIComponent(subject.teacherSection.id)}/students`,
          { credentials: 'include', cache: 'no-store', signal: controller.signal })
        if (!response.headers.get('content-type')?.includes('json')) throw new Error('Reconnect your Microsoft session to review this student.')
        const result = await response.json()
        if (!response.ok) throw new Error(result.title ?? 'The student could not be loaded.')
        const selected = (result as HistoryProps['student'][]).find(row => row.id === subject.studentId)
        if (!selected) throw new Error('This student is no longer assigned to this class. Refresh Student Screeners and try again.')
        if (!controller.signal.aborted) setStudent(selected)
      } catch (reason) {
        if (!controller.signal.aborted) setError(reason instanceof Error ? reason.message : 'The student could not be loaded.')
      }
    })()
    return () => controller.abort()
  }, [subject.studentId, subject.teacherSection.id, retry])
  return <dialog ref={dialogRef} className="ui-dialog ui-dialog--native student-screener-review" aria-labelledby={titleId}
    data-help-topic={helpTopics.screeners} onCancel={event => {
      if (event.target !== event.currentTarget) return
      event.preventDefault(); onClose()
    }}>
    <header className="ui-dialog__header">
      <div><h2 id={titleId}>Student review</h2><p>{subject.displayName}{subject.assessmentType ? ` · ${subject.assessmentType}` : ''} · {subject.periodLabel} · {subject.schoolYear}</p></div>
      <div className="ui-dialog__header-actions">
        <ContextHelpButton topic={helpTopics.screeners} label="Help with student review" iconOnly />
        <Button variant="ghost" size="small" aria-label="Close student review" icon={<X aria-hidden="true" />} onClick={onClose} />
      </div>
    </header>
    <div className="ui-dialog__body">
      <p className="student-screener-review__context">{subject.teacherSection.schoolName} · {subject.teacherSection.courseName} · {subject.teacherSection.teacherName}</p>
      {error ? <Notice tone="danger" action={<Button variant="secondary" size="small" onClick={() => setRetry(value => value + 1)}>Try again</Button>}>{error}</Notice>
        : !student ? <p role="status">Loading student…</p>
          : <StudentAssessmentPanel student={student} studentDisplayMode={studentDisplayMode} currentSchoolYear={subject.schoolYear}
            focusArea={subject.historyFocus ?? subject.teacherSection.sectionGroup} teacherSectionId={subject.teacherSection.id} teacherSection={subject.teacherSection}
            initialAssessmentType={subject.assessmentType}
            role={role} onAssessmentChanged={onAssessmentChanged} />}
    </div>
    <footer className="ui-dialog__footer"><Button onClick={onClose}>Close review</Button></footer>
  </dialog>
}
