import { useEffect, useId, useRef, useState } from 'react'
import { FileText, Search, SlidersHorizontal } from 'lucide-react'
import { Button, Dialog, Field, Notice } from './components/ui'
import { helpTopics } from './helpTopics'
import { ScreenerReportPdfPreview } from './ScreenerReportPdfPreview'
import { ReportMultipleSelect, ScreenerReportFilters, defaultReportTypes, reportAssessmentGroups } from './ScreenerReportFilters'
import type { ScreenerReportOptions, ScreenerReportFiltersValue, ScreenerReportResults, ScreenerReportStudent } from './ScreenerReportFilters'
import './ClassReportingDialog.css'
import { currentAssessmentPeriod } from './assessmentGovernance'

type CompletionOptions = { assessments: { value: string; label: string; curriculum: string }[] }
type CompletionResults = { schoolYear: string; studentCount: number; periodCount: number; assessments: string[]; resultToken: string }

type Section = {
  id: string; sectionNumber?: string; courseNumber: string; courseName: string; teacherId: string; teacherName: string; studentCount: number; sortOrder: number
}
type Group = { value: string; label: string; sortOrder: number }
export type ClassReportingSelection = { schoolId: string; sectionGroup: string; courseNumber: string; teacherId: string; studentId: string }
type Props = {
  initialSelection: ClassReportingSelection
  initialSectionId: string
  context: { schools: { id: string; name: string }[]; schoolSelectionEnabled: boolean; teacherLockedToSignedInUser: boolean }
  currentSchoolYear?: string
  studentDisplayMode: 'real' | 'obfuscated'
  onClose: () => void
}

async function getOptions<T>(url: string, signal: AbortSignal): Promise<T> {
  const response = await fetch(url, { credentials: 'include', cache: 'no-store', redirect: 'manual', signal })
  if (response.type === 'opaqueredirect' || response.status === 401)
    throw new Error('Reconnect your Microsoft session before loading report filters.')
  if (!response.ok) {
    const problem = await response.json().catch(() => null)
    throw new Error(problem?.title ?? 'Report filters could not be loaded. Please try again.')
  }
  if (!response.headers.get('content-type')?.includes('application/json'))
    throw new Error('Reconnect your Microsoft session before loading report filters.')
  return response.json()
}

const distinct = <T,>(items: T[], key: (item: T) => string) => [...new Map(items.map(item => [key(item), item])).values()]

export function ClassReportingDialog({ initialSelection, initialSectionId, context, currentSchoolYear, studentDisplayMode, onClose }: Props) {
  // This draft belongs to Reporting. It never publishes to the administration filter store.
  const [selection, setSelection] = useState(initialSelection)
  const [reportType, setReportType] = useState('report-card')
  const [teacherSectionId, setTeacherSectionId] = useState(initialSectionId)
  const [reportOptions, setReportOptions] = useState<ScreenerReportOptions | null>(null)
  const [loadingReportOptions, setLoadingReportOptions] = useState(true)
  const [reportFilters, setReportFilters] = useState<ScreenerReportFiltersValue>({ periods: null, groups: null, assessmentTypes: null })
  const [results, setResults] = useState<ScreenerReportResults | null>(null)
  const [completionResults, setCompletionResults] = useState<CompletionResults | null>(null)
  const [completionOptions, setCompletionOptions] = useState<CompletionOptions | null>(null)
  const [completionOptionsError, setCompletionOptionsError] = useState('')
  const [loadingCompletionOptions, setLoadingCompletionOptions] = useState(false)
  const [completionAssessments, setCompletionAssessments] = useState<string[] | null>(null)
  const [completionPeriods, setCompletionPeriods] = useState<string[] | null>(() => {
    const period = currentAssessmentPeriod(); return period ? [String(period)] : null
  })
  const [loadingResults, setLoadingResults] = useState(false)
  const [resultError, setResultError] = useState('')
  const [resultGrades, setResultGrades] = useState<string[] | null>(null)
  const [resultStudentId, setResultStudentId] = useState('')
  const resultsRequest = useRef<AbortController | null>(null)
  const [groups, setGroups] = useState<Group[]>([])
  const [sections, setSections] = useState<Section[]>([])
  const [loadingGroups, setLoadingGroups] = useState(false)
  const [loadingSections, setLoadingSections] = useState(Boolean(initialSelection.schoolId && initialSelection.sectionGroup))
  const [error, setError] = useState('')
  const [retry, setRetry] = useState(0)
  const id = useId()
  const reportTypeRef = useRef<HTMLSelectElement>(null)

  useEffect(() => {
    const controller = new AbortController()
    setLoadingReportOptions(true); setReportOptions(null)
    getOptions<ScreenerReportOptions>(`/api/class-assignments/report-options${selection.schoolId ? `?${new URLSearchParams({ schoolId: selection.schoolId })}` : ''}`, controller.signal)
      .then(options => {
        if (controller.signal.aborted) return
        setReportOptions(options)
        setReportFilters(current => ({ ...current, groups: null, assessmentTypes: defaultReportTypes(options.assessmentTypes) }))
      })
      .catch((failure: Error) => { if (!controller.signal.aborted) setError(failure.message) })
      .finally(() => { if (!controller.signal.aborted) setLoadingReportOptions(false) })
    return () => controller.abort()
  }, [retry, selection.schoolId])

  useEffect(() => {
    const controller = new AbortController()
    setGroups([]); setError(''); setLoadingGroups(Boolean(selection.schoolId))
    if (selection.schoolId) void getOptions<Group[]>(`/api/assessments/section-groups?${new URLSearchParams({ schoolId: selection.schoolId })}`, controller.signal)
      .then(rows => {
        if (controller.signal.aborted) return
        setGroups(rows)
        setSelection(current => current.sectionGroup && !rows.some(row => row.value === current.sectionGroup)
          ? { ...current, sectionGroup: '', courseNumber: '', teacherId: '', studentId: '' } : current)
      })
      .catch((failure: Error) => { if (!controller.signal.aborted) setError(failure.message) })
      .finally(() => { if (!controller.signal.aborted) setLoadingGroups(false) })
    return () => controller.abort()
  }, [selection.schoolId, retry])

  useEffect(() => {
    const controller = new AbortController()
    const ready = Boolean(selection.schoolId && selection.sectionGroup)
    setSections([]); setError(''); setLoadingSections(ready)
    if (ready) void getOptions<Section[]>(`/api/assessments/teacher-sections?${new URLSearchParams({ schoolId: selection.schoolId, sectionGroup: selection.sectionGroup })}`, controller.signal)
      .then(rows => {
        if (controller.signal.aborted) return
        const active = rows.filter(row => row.studentCount > 0).sort((left, right) => left.sortOrder - right.sortOrder || left.courseName.localeCompare(right.courseName))
        setSections(active)
        setSelection(current => {
          const courseNumber = active.some(row => row.courseNumber === current.courseNumber) ? current.courseNumber : ''
          const teachers = distinct(active.filter(row => !courseNumber || row.courseNumber === courseNumber), row => row.teacherId)
          const teacherId = context.teacherLockedToSignedInUser && teachers.length === 1 ? teachers[0].teacherId
            : teachers.some(row => row.teacherId === current.teacherId) ? current.teacherId : ''
          return courseNumber === current.courseNumber && teacherId === current.teacherId ? current : { ...current, courseNumber, teacherId, studentId: '' }
        })
      })
      .catch((failure: Error) => { if (!controller.signal.aborted) setError(failure.message) })
      .finally(() => { if (!controller.signal.aborted) setLoadingSections(false) })
    return () => controller.abort()
  }, [selection.schoolId, selection.sectionGroup, context.teacherLockedToSignedInUser, retry])

  const showCourse = ['literacy', 'numeracy', 'mathematics'].includes(selection.sectionGroup.toLowerCase())
  const courses = distinct(sections, section => section.courseNumber)
  const teachers = distinct(sections.filter(section => !showCourse || !selection.courseNumber || section.courseNumber === selection.courseNumber), section => section.teacherId)
    .sort((left, right) => left.teacherName.localeCompare(right.teacherName))
  const rosterSections = selection.teacherId ? sections.filter(section =>
    (!showCourse || !selection.courseNumber || section.courseNumber === selection.courseNumber) && section.teacherId === selection.teacherId) : []
  const selectedSection = rosterSections.find(section => section.id === teacherSectionId)
  useEffect(() => {
    const controller = new AbortController()
    const ready = reportType === 'completions' && Boolean(selectedSection && !loadingSections && !loadingGroups)
    setCompletionOptions(null); setCompletionOptionsError(''); setCompletionAssessments(null); setLoadingCompletionOptions(ready)
    if (ready) void getOptions<CompletionOptions>(`/api/class-assignments/completions/options?${new URLSearchParams({
      schoolId: selection.schoolId, sectionGroup: selection.sectionGroup, teacherSectionId: selectedSection!.id,
    })}`, controller.signal).then(value => { if (!controller.signal.aborted) setCompletionOptions(value) })
      .catch((failure: Error) => { if (!controller.signal.aborted) setCompletionOptionsError(failure.message) })
      .finally(() => { if (!controller.signal.aborted) setLoadingCompletionOptions(false) })
    return () => controller.abort()
  }, [reportType, selectedSection?.id, selection.schoolId, selection.sectionGroup, loadingSections, loadingGroups, retry])
  const sectionKey = JSON.stringify(rosterSections.map(section => section.id))
  useEffect(() => {
    const ids = JSON.parse(sectionKey) as string[]
    if (loadingSections) return
    setTeacherSectionId(current => ids.includes(current) ? current : ids.length === 1 ? ids[0] : '')
  }, [sectionKey, loadingSections])
  const studentLabel = (student: ScreenerReportStudent) => studentDisplayMode === 'obfuscated' ? student.obfuscatedName || 'Student (masked)' : student.name
  const schoolName = context.schools.find(school => school.id === selection.schoolId)?.name
  const reportLabel = reportType === 'report-card' ? 'Report Card' : 'Completions Report'
  const change = (patch: Partial<ClassReportingSelection>) => {
    setError(''); setSelection(current => ({ ...current, ...patch }))
    if ('schoolId' in patch || 'sectionGroup' in patch || 'courseNumber' in patch || 'teacherId' in patch) setTeacherSectionId('')
  }
  const availableGroups = reportAssessmentGroups.filter(group => reportOptions?.assessmentTypes.some(type => type.group === group))
  const selectedGroups = (reportFilters.groups ?? availableGroups).filter(group => availableGroups.includes(group))
  const selectedTypes = (reportOptions?.assessmentTypes ?? []).filter(type => selectedGroups.includes(type.group)
    && (reportFilters.assessmentTypes === null || reportFilters.assessmentTypes.includes(type.id)))
  const scopeReady = Boolean(selectedSection && !loadingGroups && !loadingSections && !error && currentSchoolYear && (reportType === 'report-card'
    ? !loadingReportOptions && (reportFilters.periods === null || reportFilters.periods.length > 0) && selectedGroups.length && selectedTypes.length
    : !loadingCompletionOptions && !completionOptionsError && completionOptions?.assessments.length
      && (completionPeriods === null || completionPeriods.length > 0) && (completionAssessments === null || completionAssessments.length > 0)))
  const queryKey = JSON.stringify([reportType, selection.schoolId, selection.sectionGroup, selection.courseNumber, selection.teacherId,
    selectedSection?.id, currentSchoolYear, reportFilters, studentDisplayMode, completionPeriods, completionAssessments])
  useEffect(() => {
    resultsRequest.current?.abort(); setResults(null); setCompletionResults(null); setLoadingResults(false); setResultError(''); setResultGrades(null); setResultStudentId('')
    return () => resultsRequest.current?.abort()
  }, [queryKey])
  const getResults = async () => {
    if (!scopeReady || !selectedSection) return
    resultsRequest.current?.abort()
    const controller = new AbortController(); resultsRequest.current = controller
    setLoadingResults(true); setResultError(''); setResults(null); setCompletionResults(null)
    try {
      const response = await fetch(`/api/class-assignments/${reportType}/results`, { method: 'POST', credentials: 'include', cache: 'no-store', redirect: 'manual',
        signal: controller.signal, headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(reportType === 'completions' ? {
          schoolId: selection.schoolId, sectionGroup: selection.sectionGroup, teacherSectionId: selectedSection.id, schoolYear: currentSchoolYear,
          periods: (completionPeriods ?? ['1', '2', '3']).map(Number), assessments: completionAssessments, obfuscateStudents: studentDisplayMode === 'obfuscated',
        } : { schoolId: selection.schoolId,
          sectionGroup: selection.sectionGroup, teacherSectionId: selectedSection.id, studentId: null, schoolYear: currentSchoolYear,
          periods: (reportFilters.periods ?? ['1', '2', '3']).map(Number), grades: null, assessmentGroups: selectedGroups,
          assessmentTypeIds: selectedTypes.map(type => type.id), obfuscateStudents: studentDisplayMode === 'obfuscated' }) })
      if (response.type === 'opaqueredirect' || response.status === 401) throw new Error('Reconnect your Microsoft session before getting report results.')
      if (!response.ok) { const problem = await response.json().catch(() => null); throw new Error(problem?.title ?? 'Report results could not be loaded.') }
      if (!response.headers.get('content-type')?.includes('application/json')) throw new Error('Report results could not be loaded. Please reconnect your Microsoft session.')
      if (reportType === 'completions') {
        const value = await response.json() as CompletionResults
        if (!controller.signal.aborted) setCompletionResults(value)
        return
      }
      const value = await response.json() as ScreenerReportResults
      if (!controller.signal.aborted) {
        setResults(value); setResultGrades(null)
        setResultStudentId(selectedSection.id === initialSectionId && value.students.some(student => student.id === initialSelection.studentId) ? initialSelection.studentId : '')
      }
    } catch (failure) { if (!controller.signal.aborted) setResultError(failure instanceof Error ? failure.message : 'Report results could not be loaded.') }
    finally { if (!controller.signal.aborted) setLoadingResults(false) }
  }
  const gradeKey = (student: ScreenerReportStudent) => student.gradeValue !== undefined && student.gradeValue !== null ? String(student.gradeValue) : student.grade || 'Not recorded'
  const gradeOptions = distinct(results?.students ?? [], gradeKey).sort((left, right) => (left.gradeValue ?? 99) - (right.gradeValue ?? 99))
    .map(student => ({ value: gradeKey(student), label: student.grade || (student.gradeValue === 0 ? 'Kindergarten' : `Grade ${student.gradeValue ?? 'not recorded'}`) }))
  const gradeStudents = (results?.students ?? []).filter(student => resultGrades === null || resultGrades.includes(gradeKey(student)))
  const visibleStudents = gradeStudents.filter(student => !resultStudentId || student.id === resultStudentId)
  const studentCount = `${visibleStudents.length} ${visibleStudents.length === 1 ? 'student' : 'students'}`
  const resultCount = visibleStudents.reduce((total, student) => total + student.resultCount, 0)
  return <Dialog open title="Reporting" description={[schoolName || 'Class Assignments', currentSchoolYear].filter(Boolean).join(' · ')}
    className="class-reporting-dialog" helpTopic={helpTopics.classReporting} initialFocusRef={reportTypeRef} closeLabel="Close Reporting" onClose={onClose}
    footer={<><span className="class-reporting-dialog__summary">{reportLabel}{completionResults ? ` · ${completionResults.studentCount} students` : results ? ` · ${studentCount}` : ' · Choose report filters'}</span><Button variant="secondary" onClick={onClose}>Close</Button></>}>
    <section className="class-reporting-panel class-reporting-preview" aria-labelledby={`${id}-preview`}>
      <header><h3 id={`${id}-preview`}>PDF Preview</h3><FileText size={18} aria-hidden="true" /></header>
      {completionResults?.resultToken ? <ScreenerReportPdfPreview resultToken={completionResults.resultToken} reportKind="completions" schoolYear={completionResults.schoolYear}
        summary={`${completionResults.studentCount} students · ${completionResults.periodCount} ${completionResults.periodCount === 1 ? 'period' : 'periods'}`} /> : results?.resultToken && visibleStudents.length > 0 ? <>
        {results.unavailableTypes.length ? <div className="class-reporting-preview__notice"><Notice tone="info">Some selected assessment types are not connected yet: {results.unavailableTypes.join(', ')}.</Notice></div> : null}
        <ScreenerReportPdfPreview resultToken={results.resultToken} studentIds={visibleStudents.map(student => student.id)} schoolYear={results.schoolYear}
          summary={`${studentCount} · ${resultCount} ${resultCount === 1 ? 'result' : 'results'}`} />
      </> :
      <div className="class-reporting-preview__empty" role="status"><FileText size={36} aria-hidden="true" /><strong>{reportLabel}</strong>
        {results ? <><strong>{studentCount} · {resultCount} {resultCount === 1 ? 'result' : 'results'}</strong>
          <p>{visibleStudents.length === 0 ? 'No students match the selected filters.' : 'Select Get Results again to prepare the PDF preview.'}</p>
          {results.unavailableTypes.length ? <Notice tone="info">Some selected assessment types are not connected yet: {results.unavailableTypes.join(', ')}.</Notice> : null}</> : <p>{loadingResults ? 'Getting report results…' : reportType === 'report-card'
          ? 'Choose the report filters, then select Get Results.' : 'Choose a period and assessments, then select Get Results for the whole class.'}</p>}</div>}
    </section>
    <section className="class-reporting-panel class-reporting-options" aria-labelledby={`${id}-options`}>
      <header><h3 id={`${id}-options`}>Report Options</h3><SlidersHorizontal size={18} aria-hidden="true" /></header>
      <form onSubmit={event => event.preventDefault()}>
        {error ? <Notice tone="danger" role="alert">{error}<Button variant="secondary" size="small" onClick={() => setRetry(value => value + 1)}>Retry</Button></Notice> : null}
        <Field id={`${id}-type`} label="Report Type"><select id={`${id}-type`} ref={reportTypeRef} value={reportType} onChange={event => setReportType(event.target.value)}>
          <option value="report-card">Report Card</option><option value="completions">Completions Report</option>
        </select></Field>
        <Field id={`${id}-school`} label="School"><select id={`${id}-school`} value={selection.schoolId} disabled={!context.schoolSelectionEnabled}
          onChange={event => change({ schoolId: event.target.value, sectionGroup: '', courseNumber: '', teacherId: '', studentId: '' })}>
          <option value="">Select school</option>{context.schools.map(school => <option key={school.id} value={school.id}>{school.name}</option>)}
        </select></Field>
        <Field id={`${id}-group`} label="Section Group"><select id={`${id}-group`} value={selection.sectionGroup} disabled={!selection.schoolId || loadingGroups}
          onChange={event => change({ sectionGroup: event.target.value, courseNumber: '', teacherId: '', studentId: '' })}>
          <option value="">{loadingGroups ? 'Loading section groups…' : 'Select section group'}</option>{[...groups].sort((left, right) => left.sortOrder - right.sortOrder).map(group => <option key={group.value} value={group.value}>{group.label}</option>)}
        </select></Field>
        {showCourse ? <Field id={`${id}-course`} label="Course Name"><select id={`${id}-course`} value={selection.courseNumber} disabled={!selection.sectionGroup || loadingSections}
          onChange={event => change({ courseNumber: event.target.value, teacherId: context.teacherLockedToSignedInUser ? selection.teacherId : '', studentId: '' })}>
          <option value="">{loadingSections ? 'Loading courses…' : 'All course names'}</option>{courses.map(course => <option key={course.courseNumber} value={course.courseNumber}>{course.courseName}</option>)}
        </select></Field> : null}
        <Field id={`${id}-teacher`} label="Teacher"><select id={`${id}-teacher`} value={selection.teacherId} disabled={!selection.sectionGroup || loadingSections || context.teacherLockedToSignedInUser}
          onChange={event => change({ teacherId: event.target.value, studentId: '' })}>
          <option value="">{loadingSections ? 'Loading teachers…' : 'All teachers'}</option>{teachers.map(teacher => <option key={teacher.teacherId} value={teacher.teacherId}>{teacher.teacherName}</option>)}
        </select></Field>
        {reportType === 'report-card' ? <><ScreenerReportFilters options={reportOptions} value={reportFilters} onChange={setReportFilters} loading={loadingReportOptions}
          disabled={loadingGroups || loadingSections || !selection.teacherId || !teachers.some(teacher => teacher.teacherId === selection.teacherId)} />
          {selection.schoolId && reportOptions && !loadingReportOptions && !reportOptions.assessmentTypes.length ? <Notice tone="warning">No Report Card assessments are configured for this school's current year.</Notice> : null}</> :
          <div className="screener-report-filters">
            <ReportMultipleSelect label="Period" value={completionPeriods} onChange={setCompletionPeriods} disabled={!selectedSection || loadingCompletionOptions}
              options={['Fall', 'Winter', 'Spring'].map((label, index) => ({ label, value: String(index + 1) }))} />
            <ReportMultipleSelect label="Assessment" value={completionAssessments} onChange={setCompletionAssessments} options={completionOptions?.assessments ?? []}
              disabled={!selectedSection || loadingCompletionOptions || !completionOptions?.assessments.length} />
            {loadingCompletionOptions ? <p role="status">Loading Testing Matrix…</p> : null}
            {completionOptionsError ? <Notice tone="danger" role="alert">{completionOptionsError}<Button variant="secondary" size="small" onClick={() => setRetry(value => value + 1)}>Retry</Button></Notice> : null}
            {completionOptions && !completionOptions.assessments.length ? <Notice tone="warning">No testing requirements are configured for this section and school year.</Notice> : null}
          </div>}
        <Button variant="primary" disabled={!scopeReady || loadingResults} icon={<Search size={16} aria-hidden="true" />} onClick={() => void getResults()}>{loadingResults ? 'Getting results…' : 'Get Results'}</Button>
        {resultError ? <Notice tone="danger" role="alert">{resultError}</Notice> : null}
        {results ? <div className="class-reporting-result-filters">
          <ReportMultipleSelect label="Grade" value={resultGrades} options={gradeOptions} disabled={!gradeOptions.length} onChange={grades => {
            setResultGrades(grades)
            if (resultStudentId && !results.students.some(student => student.id === resultStudentId && (grades === null || grades.includes(gradeKey(student))))) setResultStudentId('')
          }} />
          <Field id={`${id}-student`} label="Student"><select id={`${id}-student`} value={resultStudentId} disabled={!gradeStudents.length} onChange={event => setResultStudentId(event.target.value)}>
            <option value="">All students</option>{[...gradeStudents].sort((left, right) => studentLabel(left).localeCompare(studentLabel(right))).map(student => <option key={student.id} value={student.id}>{studentLabel(student)}</option>)}
          </select></Field>
        </div> : null}
        {!selectedSection ? <p className="class-reporting-options__hint">{!selection.schoolId ? 'Choose a school to set the report context.' : rosterSections.length > 1
          ? 'Open a teacher section in Class Assignments to set a single section for this report.' : 'Choose the section group, course and teacher to set one teacher section.'}</p> : null}
      </form>
    </section>
  </Dialog>
}
