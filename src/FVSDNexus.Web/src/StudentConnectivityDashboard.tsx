import { useEffect, useId, useRef, useState } from 'react'
import { AlertTriangle, BarChart3, CheckCircle2, ChevronLeft, ChevronRight, Clock3, Eye, HeartPulse, RefreshCw, RotateCcw, School, UsersRound, X } from 'lucide-react'
import { Badge, Button, Field, Notice } from './components/ui'
import { ContextHelpButton } from './ContextHelpButton'
import { helpTopics } from './helpTopics'
import { useAdministrationFilters } from './AdministrationFilters'
import { compatibleAdministrationScope, emptyAdministrationScope } from './administrationFilterScope'
import './StudentScreenersDashboard.css'
import './StudentConnectivityDashboard.css'
import { ConnectivitySurveyViewer } from './StudentConnectivitySurvey'

type Context = { role: string; schools: { id: string; name: string }[]; defaultSchoolId: string | null; schoolSelectionEnabled: boolean; teacherLockedToSignedInUser: boolean }
type Student = { id: string; name: string; obfuscatedName?: string; asn?: string; obfuscatedAsn?: string; grade?: string; teacherSection?: { id: string; teacherName: string } }
type SurveySummary = { id: string; schoolYear: string; period: number; surveyDate?: string; gradeAtSurvey?: string }
type StudentRow = { student: Student; surveys: SurveySummary[] }
type WindowSummary = { period: number; label: string; expected: number; completed: number; windowStatus: 'upcoming' | 'current' | 'closed' }
type Dashboard = { schoolYear: string; role: string; refreshedAt: string; selectedPeriod: number; teachers: { value: string; label: string }[];
  periods: WindowSummary[]; accountability: { id: string; label: string; expected: number; completed: number; missing: number; completionRate: number }[];
  students: StudentRow[]; rosterCount: number; eligibleCount: number; unmappedGradeStudents: number }
type Subject = { student: Student; surveyId?: string }
type Props = { hidden?: boolean; filtersOpen: boolean; setFiltersOpen: (open: boolean) => void; effectiveRole: string;
  studentDisplayMode: 'real' | 'obfuscated'; onContextChange: (context: { breadcrumb: string[]; filterCount: number }) => void }

async function getJson<T>(url: string, signal: AbortSignal): Promise<T> {
  const response = await fetch(url, { credentials: 'include', cache: 'no-store', signal })
  if (!response.ok) {
    const problem = await response.json().catch(() => null)
    throw new Error(problem?.title ?? `Connectivity could not be loaded (${response.status}).`)
  }
  return response.json()
}
const rate = (completed: number, expected: number) => expected ? Math.round(completed * 100 / expected) : 0
const periodLabel = (period: number) => period === 1 ? 'Fall' : 'Spring'
const studentName = (student: Student, obfuscated: boolean) => obfuscated ? student.obfuscatedName || 'Student (masked)' : student.name

export function StudentConnectivityDashboard({ hidden = false, filtersOpen, setFiltersOpen, effectiveRole, studentDisplayMode, onContextChange }: Props) {
  const id = useId()
  const [context, setContext] = useState<Context | null>(null)
  const [data, setData] = useState<Dashboard | null>(null)
  const [schoolId, setSchoolId] = useState('')
  const [teacherId, setTeacherId] = useState('')
  const [period, setPeriod] = useState(1)
  const [loadingContext, setLoadingContext] = useState(true)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const [contextRetry, setContextRetry] = useState(0)
  const [refresh, setRefresh] = useState(0)
  const [loadedScope, setLoadedScope] = useState('')
  const [subject, setSubject] = useState<Subject | null>(null)
  const [page, setPage] = useState(0)
  const studentsRef = useRef<HTMLElement>(null)
  const role = context?.role ?? effectiveRole
  const explicitSchool = role === 'Executive' || role === 'Data Administrator'
  const ownTeacher = role === 'Teacher' || Boolean(context?.teacherLockedToSignedInUser)
  const defaultSchool = context ? explicitSchool ? '' : context.defaultSchoolId ?? (context.schools.length === 1 ? context.schools[0].id : '') : ''
  const shareSchool = useAdministrationFilters('student-connectivity', !hidden, Boolean(context), scope => {
    if (!context) return
    const incoming = compatibleAdministrationScope({ ...emptyAdministrationScope, schoolId: scope.schoolId }, context.schools,
      context.defaultSchoolId, !context.schoolSelectionEnabled)
    if (incoming.schoolId !== schoolId) { setSchoolId(incoming.schoolId); setTeacherId('') }
  })
  useEffect(() => {
    const controller = new AbortController()
    setLoadingContext(true); setContext(null); setData(null); setError('')
    getJson<Context>('/api/assessments/context', controller.signal).then(value => {
      if (controller.signal.aborted) return
      setContext(value); setSchoolId(value.role === 'Executive' || value.role === 'Data Administrator' ? '' : value.defaultSchoolId ?? (value.schools.length === 1 ? value.schools[0].id : ''))
      setTeacherId(''); setPeriod(1)
    }).catch((failure: Error) => { if (!controller.signal.aborted) setError(failure.message) })
      .finally(() => { if (!controller.signal.aborted) setLoadingContext(false) })
    return () => controller.abort()
  }, [effectiveRole, contextRetry])
  useEffect(() => {
    if (!context || !schoolId) { setData(null); setLoading(false); return }
    const controller = new AbortController()
    const query = new URLSearchParams({ schoolId, period: String(period) })
    if (teacherId) query.set('teacherId', teacherId)
    setLoading(true); setData(null); setError('')
    getJson<Dashboard>(`/api/connectivity/dashboard?${query}`, controller.signal).then(value => {
      if (!controller.signal.aborted) { setData(value); setLoadedScope(JSON.stringify([schoolId, teacherId, period])) }
    }).catch((failure: Error) => { if (!controller.signal.aborted) setError(failure.message) })
      .finally(() => { if (!controller.signal.aborted) setLoading(false) })
    return () => controller.abort()
  }, [context, schoolId, teacherId, period, refresh])
  useEffect(() => {
    if (data && !loading && loadedScope === JSON.stringify([schoolId, teacherId, period]) && teacherId && !data.teachers.some(teacher => teacher.value === teacherId)) setTeacherId('')
  }, [data, loading, loadedScope, schoolId, teacherId, period])
  useEffect(() => { setSubject(null); setPage(0) }, [schoolId, teacherId, period])
  useEffect(() => { if (hidden) setSubject(null) }, [hidden])
  const selectedSchool = context?.schools.find(school => school.id === schoolId)?.name ?? ''
  const selectedTeacher = data?.teachers.find(teacher => teacher.value === teacherId)?.label ?? ''
  useEffect(() => onContextChange({ breadcrumb: [selectedSchool, 'Homeroom', selectedTeacher, periodLabel(period)].filter(Boolean),
    filterCount: Number(Boolean(schoolId)) + Number(Boolean(teacherId)) + Number(period !== 1) }), [selectedSchool, selectedTeacher, schoolId, teacherId, period, onContextChange])
  const selected = data?.periods.find(window => window.period === period)
  const upcoming = selected?.windowStatus === 'upcoming'
  const outstanding = selected ? selected.expected - selected.completed : 0
  const individual = ownTeacher || Boolean(teacherId)
  const hasFilters = schoolId !== defaultSchool || Boolean(teacherId) || period !== 1
  const rows = upcoming ? [] : (data?.students ?? []).filter(row => row.surveys.length === 0)
  const pageSize = 24
  const currentPage = Math.min(page, Math.max(0, Math.ceil(rows.length / pageSize) - 1))
  const visible = rows.slice(currentPage * pageSize, (currentPage + 1) * pageSize)
  const obfuscated = studentDisplayMode === 'obfuscated'
  const retry = () => context ? setRefresh(value => value + 1) : setContextRetry(value => value + 1)
  const showOutstanding = () => { setPage(0); studentsRef.current?.scrollIntoView({ block: 'start' }); studentsRef.current?.focus({ preventScroll: true }) }

  return <div hidden={hidden} className="hd-class-assignment hd-screeners-layout screeners-landing connectivity-landing" data-filters={filtersOpen ? 'open' : 'closed'} data-help-topic={helpTopics.connectivity}>
    <aside className="hd-filter-rail" id="student-connectivity-filter-rail" aria-label="Student Connectivity filters">
      <header className="hd-filter-rail__header"><div><span className="ui-overline">Student Connectivity</span><h2>Filters</h2></div><div className="hd-filter-rail__header-actions">
        <ContextHelpButton topic={helpTopics.connectivityFilters} label="Help with Student Connectivity filters" iconOnly />
        <Button variant="ghost" size="small" aria-label="Close filters" icon={<X aria-hidden="true" />} onClick={() => setFiltersOpen(false)} />
      </div></header>
      <form className="hd-filter-rail__body" onSubmit={event => event.preventDefault()} data-help-topic={helpTopics.connectivityFilters}>
        <Field id={`${id}-view`} label="Dashboard View"><select id={`${id}-view`} value={role} disabled><option value={role}>{role === 'Executive' || role === 'Data Administrator' ? 'Executive / Data Administrator' : role}</option></select></Field>
        <Field id={`${id}-school`} label="School"><select id={`${id}-school`} value={schoolId} disabled={loadingContext || !context?.schools.length || (!explicitSchool && !context.schoolSelectionEnabled)}
          onChange={event => { setSchoolId(event.target.value); setTeacherId(''); shareSchool({ schoolId: event.target.value }) }}>
          <option value="">Select a permitted school</option>{context?.schools.map(school => <option key={school.id} value={school.id}>{school.name}</option>)}
        </select></Field>
        <Field id={`${id}-section`} label="Section Group"><select id={`${id}-section`} value="Homeroom" disabled><option>Homeroom</option></select></Field>
        <Field id={`${id}-teacher`} label="Teacher"><select id={`${id}-teacher`} value={teacherId} disabled={!data || loading || ownTeacher} onChange={event => setTeacherId(event.target.value)}>
          <option value="">{ownTeacher ? 'Your Homeroom assignments' : 'All Homeroom teachers'}</option>{data?.teachers.map(teacher => <option key={teacher.value} value={teacher.value}>{teacher.label}</option>)}
        </select></Field>
        <div className="hd-filter-rail__history"><span className="hd-filter-rail__history-title ui-overline">Survey filters</span>
          <Field id={`${id}-period`} label="Survey Period"><select id={`${id}-period`} value={period} disabled={!data || loading} onChange={event => setPeriod(Number(event.target.value))}>
            <option value={1}>Fall</option><option value={3}>Spring</option>
          </select></Field>
        </div>
      </form>
      {hasFilters ? <footer className="hd-filter-rail__footer"><Button variant="danger-soft" size="small" icon={<RotateCcw aria-hidden="true" />} onClick={() => { setSchoolId(defaultSchool); shareSchool({ schoolId: defaultSchool }); setTeacherId(''); setPeriod(1) }}>Reset filters</Button></footer> : null}
    </aside>
    <section className="hd-class-assignment__content hd-screeners-dashboard" aria-labelledby={`${id}-heading`}>
      <header className="hd-screeners-dashboard__heading"><div><span className="ui-overline">Student wellness surveys</span>
        <h1 id={`${id}-heading`}>{!schoolId ? 'Select a school to review Connectivity' : ownTeacher ? 'My students’ survey completion' : 'School survey completion and follow-up'}</h1>
        <p>Review Fall and Spring survey completion for Grades 1–12 and view saved responses.</p></div>
        <div className="hd-screeners-dashboard__heading-actions">{!schoolId ? <Badge tone="warning" className="screeners-landing__scope screeners-landing__scope--required">School required</Badge> : null}
          <ContextHelpButton topic={helpTopics.connectivity} label="Help with Student Connectivity" iconOnly />
          <Button variant="secondary" size="small" disabled={loading || loadingContext || !schoolId} icon={<RefreshCw aria-hidden="true" />} onClick={retry}>Refresh</Button>
        </div></header>
      {loadingContext || loading ? <Notice tone="info" role="status">{loadingContext ? 'Loading permitted schools…' : 'Loading Homeroom survey completion…'}</Notice> : error ? <Notice tone="danger" role="alert">{error} <Button variant="secondary" onClick={retry}>Retry</Button></Notice> : !schoolId ? <div className="hd-live-workspace-state hd-screeners-dashboard__school-prompt" role="status"><School aria-hidden="true" /><div><strong>Select a permitted school</strong><span>Choose a school to load its Homeroom survey completion.</span></div></div> : null}
      {data && selected ? <div className="hd-screeners-dashboard__body">
        {data.unmappedGradeStudents > 0 ? <Notice tone="warning">{data.unmappedGradeStudents} assigned students have no recognized grade and are excluded from completion totals.</Notice> : null}
        <section className="hd-screeners-summary" aria-label="Connectivity completion summary">
          <article><span>Eligible students</span><strong>{selected.expected}</strong><small>Grades 1–12 · Homeroom</small><UsersRound aria-hidden="true" /></article>
          <article className="is-complete"><span>Completed</span><strong>{selected.completed}</strong><small>{selected.label} · Saved surveys</small><CheckCircle2 aria-hidden="true" /></article>
          <article className={!upcoming && outstanding > 0 ? 'is-missing' : undefined}><span>{upcoming ? 'Not started' : 'Not recorded'}</span><strong>{outstanding}</strong><small>{upcoming ? 'Survey window has not started' : 'Students without a saved survey'}</small>{upcoming ? <Clock3 aria-hidden="true" /> : <AlertTriangle aria-hidden="true" />}</article>
          <article><span>Completion rate</span><strong>{selected.expected ? `${rate(selected.completed, selected.expected)}%` : '—'}</strong><small>{selected.expected ? `${selected.completed} of ${selected.expected} students` : 'No eligible students'}</small><BarChart3 aria-hidden="true" /></article>
        </section>
        <section className="hd-screeners-periods" aria-labelledby={`${id}-periods`}><header><div><span className="ui-overline">Survey windows</span><h2 id={`${id}-periods`}>Completion by Period</h2></div><small>{data.schoolYear}</small></header>
          <div>{data.periods.map(window => <button type="button" key={window.period} aria-pressed={window.period === period} className={window.period === period ? 'is-active' : undefined} onClick={() => setPeriod(window.period)}>
            <span><strong>{window.label}</strong><small>{window.windowStatus === 'upcoming' ? 'Upcoming window' : window.windowStatus === 'closed' ? 'Window closed' : window.period === period ? 'Selected window' : 'Survey window'}</small></span>
            <span><strong>{window.completed}</strong> of {window.expected} complete</span><span className="hd-screeners-periods__track"><i style={{ inlineSize: `${rate(window.completed, window.expected)}%` }} /></span>
            <span>{window.windowStatus === 'upcoming' ? window.completed ? 'Window not started · Early surveys recorded' : 'Not started' : window.expected ? `${window.expected - window.completed} not recorded · ${rate(window.completed, window.expected)}% complete` : 'No eligible students'}</span>
          </button>)}</div>
        </section>
        <div className="hd-screeners-dashboard__columns">
          <section className="hd-screeners-actions" aria-labelledby={`${id}-attention`}><header><div><span className="ui-overline">Recommended actions</span><h2 id={`${id}-attention`}>What needs attention</h2></div></header><div>
            <article><span className={!upcoming && outstanding ? 'is-high' : undefined}>{!upcoming && outstanding ? <AlertTriangle aria-hidden="true" /> : <HeartPulse aria-hidden="true" />}</span><div>
              <strong>{upcoming ? `${selected.label} surveys have not started` : outstanding ? `${outstanding} ${selected.label} ${outstanding === 1 ? 'survey is' : 'surveys are'} not recorded` : selected.expected ? 'All eligible students have a saved survey' : 'No eligible students match these filters'}</strong>
              <small>{upcoming ? 'Recorded early surveys remain available to view.' : outstanding ? 'Check the Homeroom roster and follow up through the existing survey process.' : 'A saved record counts as completed; this page does not create or change surveys.'}</small>
            </div>{!upcoming && outstanding ? <Button variant="secondary" size="small" aria-label="Show students without a recorded survey" icon={<ChevronRight aria-hidden="true" />} onClick={showOutstanding} /> : null}</article>
          </div></section>
          <section className="hd-screeners-accountability" aria-labelledby={`${id}-accountability`}><header><div><span className="ui-overline">Accountability</span><h2 id={`${id}-accountability`}>{individual ? ownTeacher ? 'Your completion' : 'Teacher completion' : 'Homeroom follow-up'}</h2></div><small>{selected.label}</small></header><div>
            {data.accountability.length === 0 ? <p className="hd-screeners-accountability__empty">No eligible students match these Homeroom assignments.</p> : data.accountability.map(teacher => <div className="connectivity-accountability" key={teacher.id}>
              <div><strong>{ownTeacher ? 'Your students' : teacher.label}</strong><span>{teacher.completionRate}%</span></div>
              <progress value={teacher.completed} max={teacher.expected || 1} aria-label={`${ownTeacher ? 'Your' : teacher.label} survey completion`} /><small>{teacher.completed} of {teacher.expected} students</small>
            </div>)}
          </div></section>
        </div>
        <section ref={studentsRef} tabIndex={-1} className="hd-screeners-missing connectivity-students" aria-labelledby={`${id}-students`}><header><div><span className="ui-overline">Student follow-up</span><h2 id={`${id}-students`}>{selected.label} · Not recorded ({rows.length})</h2></div>
        </header><div>{visible.length === 0 ? <p className="connectivity-students__empty">{upcoming ? `The ${selected.label} survey window has not started.` : !selected.expected ? 'No eligible students match these filters.' : 'All eligible students have a saved survey for this period.'}</p> : visible.map(row => <article key={row.student.id}>
          <div><strong>{studentName(row.student, obfuscated)}</strong><span>{row.student.grade || 'Grade not recorded'} · ASN {obfuscated ? row.student.obfuscatedAsn || '•••••••••' : row.student.asn || 'Not recorded'}</span></div>
          <Badge tone="warning">Not recorded</Badge>
          {row.student.teacherSection ? <Button variant="secondary" size="small" icon={<Eye aria-hidden="true" />} onClick={() => setSubject({ student: row.student })}>View history</Button> : null}
        </article>)}</div>
          {rows.length > pageSize ? <footer className="connectivity-students__pagination"><span>{currentPage * pageSize + 1}–{Math.min((currentPage + 1) * pageSize, rows.length)} of {rows.length} students</span>
            <Button variant="secondary" size="small" disabled={currentPage === 0} icon={<ChevronLeft aria-hidden="true" />} onClick={() => setPage(currentPage - 1)}>Previous</Button>
            <Button variant="secondary" size="small" disabled={(currentPage + 1) * pageSize >= rows.length} icon={<ChevronRight aria-hidden="true" />} onClick={() => setPage(currentPage + 1)}>Next</Button>
          </footer> : null}
        </section>
      </div> : null}
    </section>
    {subject && !hidden ? <ConnectivitySurveyViewer subject={subject} obfuscated={obfuscated} onClose={() => setSubject(null)} /> : null}
  </div>
}
