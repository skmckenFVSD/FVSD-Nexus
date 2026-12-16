import { useEffect, useId, useMemo, useState } from 'react'
import {
  AlertTriangle,
  BarChart3,
  CheckCircle2,
  ChevronRight,
  Clock3,
  Eye,
  LoaderCircle,
  RefreshCw,
  RotateCcw,
  School,
  Send,
  Sparkles,
  UsersRound,
  X,
} from 'lucide-react'
import { Badge, Button, Field, Notice } from './components/ui'
import { ContextHelpButton } from './ContextHelpButton'
import { helpTopics } from './helpTopics'
import './StudentScreenersDashboard.css'
import { useAdministrationFilters } from './AdministrationFilters'
import { compatibleAdministrationScope, receivedAdministrationScope } from './administrationFilterScope'
import { InfoButton } from './InfoButton'
import { AssessmentTestingSchedule } from './AssessmentTestingSchedule'
import { assessmentWindowStatus } from './assessmentGovernance'
import { StudentScreenerReview } from './StudentScreenerReview'
import type { ScreenerReviewSection, ScreenerReviewSubject } from './StudentScreenerReview'
import { ComposerButton } from './StudentPlanComposerGlass'
import './StudentScreenersCopilotHybrid.css'

type StudentDisplayMode = 'real' | 'obfuscated'
type SchoolOption = { id: string; name: string }
type WorkspaceContext = {
  role: string
  schools: SchoolOption[]
  defaultSchoolId: string | null
  schoolSelectionEnabled: boolean
  teacherLockedToSignedInUser: boolean
}
type FilterOption = { value: string; label: string }
type MissingStudent = {
  id: string
  name: string
  obfuscatedName?: string
  asn?: string
  obfuscatedAsn?: string
  grade?: string
  teacherSection?: ScreenerReviewSection | null
}
type PeriodSummary = {
  period: number
  label: string
  expected: number
  completed: number
  missing: MissingStudent[]
  windowStatus?: 'upcoming' | 'current' | 'closed' | 'not-required' | 'not-configured'
  completeByDate?: string | null
}
type Accountability = {
  id: string
  label: string
  expected: number
  completed: number
  missing: number
  completionRate: number
}
type RecommendedAction = { kind: string; title: string; detail: string; priority: string }
type Dashboard = {
  assessmentType: string
  schoolYear: string
  role: string
  scopeLabel: string
  refreshedAt: string
  selectedPeriod: number
  schools: SchoolOption[]
  sectionGroups: FilterOption[]
  courses: FilterOption[]
  teachers: FilterOption[]
  periods: PeriodSummary[]
  accountability: Accountability[]
  recommendedActions: RecommendedAction[]
  rosterCount: number
  assessmentTypes?: Array<{ value: string; label: string; curriculum: string }>
  testingRequirementsConfigured?: boolean
  requirementMessage?: string | null
  unmappedGradeStudents?: number
  assessmentFocus?: string | null
}
type CopilotHandoff = {
  id?: string | null
  status: string
  title?: string | null
  message?: string | null
  expiresAtUtc?: string | null
}
type CopilotChatReply = {
  message: string
  conversationId: string
  responseId?: string | null
  handoffId?: string | null
  handoffStatus?: string | null
  handoffTitle?: string | null
  handoffMessage?: string | null
  handoffExpiresAtUtc?: string | null
}
type CopilotMessage = {
  id: string
  role: 'assistant' | 'user'
  text: string
  handoff?: CopilotHandoff
}

type Props = {
  hidden?: boolean
  filtersOpen: boolean
  setFiltersOpen: (open: boolean) => void
  effectiveRole: string
  studentDisplayMode: StudentDisplayMode
  onContextChange: (context: { breadcrumb: string[]; filterCount: number }) => void
}

async function getJson<T>(url: string, signal?: AbortSignal): Promise<T> {
  const response = await fetch(url, { credentials: 'include', cache: 'no-store', signal })
  if (!response.ok) {
    const problem = await response.json().catch(() => null) as { title?: string; error?: string } | null
    throw new Error(problem?.title ?? problem?.error ?? `Request failed (${response.status})`)
  }
  return response.json() as Promise<T>
}

async function postJson<T>(url: string, body: unknown): Promise<T> {
  const response = await fetch(url, {
    method: 'POST',
    credentials: 'include',
    cache: 'no-store',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  })
  if (!response.ok) {
    const problem = await response.json().catch(() => null) as { title?: string; error?: string; detail?: string } | null
    throw new Error(problem?.error ?? problem?.title ?? problem?.detail ?? `Request failed (${response.status})`)
  }
  return response.json() as Promise<T>
}

function completionRate(completed: number, expected: number) {
  return expected === 0 ? 0 : Math.round(completed * 100 / expected)
}

function actionPriority(priority: string) {
  switch (priority.trim().toLowerCase()) {
    case 'high priority': return { label: 'High priority', tone: 'danger' as const }
    case 'review': return { label: 'Review', tone: 'warning' as const }
    case 'upcoming': return { label: 'Upcoming', tone: 'success' as const }
    default: return { label: priority, tone: 'neutral' as const }
  }
}

function audienceLabel(role: string) {
  if (role === 'Executive' || role === 'Data Administrator') return 'Executive / Data Administrator'
  if (role === 'School Administrator') return 'School Administrator'
  if (role === 'Student Support') return 'Student Support'
  if (role === 'Specialist Support') return 'Specialist Support'
  return 'Teacher'
}

function dashboardHeading(role: string, schoolSelected: boolean) {
  if (role === 'Executive' || role === 'Data Administrator') {
    if (!schoolSelected) {
      return ['Select a school to review completion', 'Choose a permitted school before Nexus loads student rosters, completion records, and recommended actions.']
    }
    return ['School completion and teacher follow-up', 'Review current-period completion for the selected school and identify the teachers and students who need follow-up.']
  }
  if (role === 'School Administrator') {
    return ['School completion and teacher follow-up', 'Identify the teachers and students who need a prompt before the current assessment window closes.']
  }
  return ['My students and next actions', 'Complete outstanding screeners for assigned students and prepare for the next assessment window.']
}

function ScreenersCopilotRail({
  scope,
  role,
  period,
  school,
  assessmentType,
  eligible,
  completed,
  missing,
  completion,
  schoolId,
  sectionGroup,
  courseNumber,
  teacherId,
  assessmentPeriod,
  obfuscateStudentData,
  onClose,
}: {
  scope: string
  role: string
  period: string
  school: string
  assessmentType: string
  eligible: number
  completed: number
  missing: number
  completion: number
  schoolId: string
  sectionGroup: string
  courseNumber: string
  teacherId: string
  assessmentPeriod: number
  obfuscateStudentData: boolean
  onClose: () => void
}) {
  const [draft, setDraft] = useState('')
  const [conversationId, setConversationId] = useState<string | null>(null)
  const [sending, setSending] = useState(false)
  const [error, setError] = useState('')
  const [handoffBusyId, setHandoffBusyId] = useState('')
  const [messages, setMessages] = useState<CopilotMessage[]>([{
    id: 'welcome',
    role: 'assistant',
    text: `I can help interpret the governed completion data in the current view. This scope is at ${completion}% completion with ${missing} result${missing === 1 ? '' : 's'} requiring follow-up.`,
  }])
  const suggestions = school
    ? ['Summarize outstanding results', 'Which teachers need follow-up?', 'Prepare a completion reminder']
    : ['Which schools need attention?', 'Summarize division completion', 'Compare completion against target']

  const sendPrompt = async (prompt: string) => {
    const question = prompt.trim()
    if (!question || sending) return
    const userMessage: CopilotMessage = { id: `user-${Date.now()}`, role: 'user', text: question }
    setMessages((current) => [...current, userMessage])
    setDraft('')
    setError('')
    setSending(true)
    try {
      const reply = await postJson<CopilotChatReply>('/api/copilot/chat', {
        prompt: question,
        conversationId,
        scope,
        school: school || null,
        assessmentType,
        period,
        eligible,
        completed,
        missing,
        completionRate: completion,
        schoolId: schoolId || null,
        sectionGroup: sectionGroup || null,
        courseNumber: courseNumber || null,
        teacherId: teacherId || null,
        assessmentPeriod,
        obfuscateStudentData,
      })
      setConversationId(reply.conversationId)
      setMessages((current) => [...current, {
        id: reply.responseId ?? `assistant-${Date.now()}`,
        role: 'assistant',
        text: reply.message,
        handoff: reply.handoffStatus ? {
          id: reply.handoffId,
          status: reply.handoffStatus,
          title: reply.handoffTitle,
          message: reply.handoffMessage,
          expiresAtUtc: reply.handoffExpiresAtUtc,
        } : undefined,
      }])
    } catch (requestError) {
      setError(requestError instanceof Error ? requestError.message : 'The Nexus assistant could not complete the request.')
    } finally {
      setSending(false)
    }
  }

  const resolveHandoff = async (messageId: string, handoff: CopilotHandoff, action: 'confirm' | 'cancel') => {
    if (!handoff.id || handoffBusyId) return
    setHandoffBusyId(handoff.id)
    setError('')
    try {
      if (action === 'confirm') {
        const reply = await postJson<CopilotChatReply>(`/api/copilot/handoff/${handoff.id}/confirm`, {})
        setConversationId(reply.conversationId)
        setMessages((current) => current.map((message) => message.id === messageId ? {
          ...message,
          text: reply.message,
          handoff: {
            id: reply.handoffId ?? handoff.id,
            status: reply.handoffStatus ?? 'Completed',
            title: reply.handoffTitle ?? handoff.title,
            message: reply.handoffMessage,
            expiresAtUtc: reply.handoffExpiresAtUtc,
          },
        } : message))
      } else {
        const reply = await postJson<{ message: string; handoffStatus: string; handoffTitle?: string | null }>(
          `/api/copilot/handoff/${handoff.id}/cancel`,
          {},
        )
        setMessages((current) => current.map((message) => message.id === messageId ? {
          ...message,
          text: reply.message,
          handoff: {
            ...handoff,
            status: reply.handoffStatus ?? 'Cancelled',
            title: reply.handoffTitle ?? handoff.title,
          },
        } : message))
      }
    } catch (requestError) {
      setError(requestError instanceof Error ? requestError.message : 'The Work IQ handoff could not be updated.')
    } finally {
      setHandoffBusyId('')
    }
  }

  return (
    <aside className="hd-screeners-copilot hd-screeners-copilot--hybrid" id="student-screeners-copilot" aria-label="Nexus Copilot chat">
      <header>
        <div className="hd-screeners-copilot__brand"><span><Sparkles aria-hidden="true" /></span><div><small>Microsoft Copilot</small><h2>Nexus assistant</h2></div></div>
        <ComposerButton glass variant="ghost" size="small" aria-label="Close Copilot" title="Close Copilot" icon={<X aria-hidden="true" />} onClick={onClose} />
      </header>
      <div className="hd-screeners-copilot__context" aria-label="Current dashboard context">
        <span>{scope}</span><span>{assessmentType}</span><span>{period}</span>{school ? <span>{school}</span> : null}
      </div>
      <div className="hd-screeners-copilot__conversation">
        {messages.map((message, index) => <article className={message.role === 'user' ? 'is-user' : undefined} key={message.id}>
          {message.role === 'assistant' ? <span><Sparkles aria-hidden="true" /></span> : null}
          <div>
            {message.role === 'assistant' && index === 0 ? <strong>Ask about this dashboard</strong> : null}
            <p>{message.text}</p>
            {message.handoff ? <section className={`hd-screeners-copilot__handoff is-${message.handoff.status.replace(/([a-z])([A-Z])/g, '$1-$2').toLowerCase()}`}>
              <strong>{message.handoff.title ?? 'Work IQ handoff'}</strong>
              {message.handoff.message ? <p>{message.handoff.message}</p> : null}
              {message.handoff.status === 'RequiresConfirmation' && message.handoff.id ? <div className="hd-screeners-copilot__handoff-actions">
                <ComposerButton glass size="small" disabled={handoffBusyId === message.handoff.id} onClick={() => void resolveHandoff(message.id, message.handoff!, 'confirm')}>Confirm action</ComposerButton>
                <ComposerButton glass variant="secondary" size="small" disabled={handoffBusyId === message.handoff.id} onClick={() => void resolveHandoff(message.id, message.handoff!, 'cancel')}>Cancel</ComposerButton>
              </div> : <small>{message.handoff.status}</small>}
            </section> : null}
          </div>
        </article>)}
        {sending ? <article><span><LoaderCircle className="is-spinning" aria-hidden="true" /></span><div><p>Working with the governed Nexus context…</p></div></article> : null}
        {error ? <p className="hd-screeners-copilot__error" role="alert">{error}</p> : null}
        <div className="hd-screeners-copilot__suggestions">
          {suggestions.map((suggestion) => <ComposerButton glass variant="secondary" size="small" key={suggestion} onClick={() => setDraft(suggestion)}>{suggestion}</ComposerButton>)}
        </div>
      </div>
      <form className="hd-screeners-copilot__composer" onSubmit={(event) => { event.preventDefault(); void sendPrompt(draft) }}>
        <label htmlFor="screeners-copilot-prompt">Message Copilot</label>
        <div><textarea id="screeners-copilot-prompt" rows={2} value={draft} onChange={(event) => setDraft(event.target.value)} placeholder="Ask about completion, schools, or follow-up…" /><ComposerButton glass type="submit" size="small" busy={sending} disabled={!draft.trim()} aria-label="Send message" title="Send message" icon={<Send aria-hidden="true" />} /></div>
        <small>Copilot uses your Nexus permissions and current filters. Active role: {role}.</small>
      </form>
    </aside>
  )
}

export function StudentScreenersDashboard({
  hidden = false,
  filtersOpen,
  setFiltersOpen,
  effectiveRole,
  studentDisplayMode,
  onContextChange,
}: Props) {
  const filterId = useId()
  const [workspaceContext, setWorkspaceContext] = useState<WorkspaceContext | null>(null)
  const [dashboard, setDashboard] = useState<Dashboard | null>(null)
  const [dashboardScope, setDashboardScope] = useState('')
  const [schoolId, setSchoolId] = useState('')
  const [sectionGroup, setSectionGroup] = useState('')
  const [courseNumber, setCourseNumber] = useState('')
  const [teacherId, setTeacherId] = useState('')
  const [period, setPeriod] = useState(1)
  const [assessmentTypeFilter, setAssessmentTypeFilter] = useState('')
  const [contextLoading, setContextLoading] = useState(true)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const [contextRefreshVersion, setContextRefreshVersion] = useState(0)
  const [refreshVersion, setRefreshVersion] = useState(0)
  const [copilotOpen, setCopilotOpen] = useState(false)
  const [scheduleOpen, setScheduleOpen] = useState(false)
  const [reviewSubject, setReviewSubject] = useState<ScreenerReviewSubject | null>(null)
  useEffect(() => { if (hidden) setReviewSubject(null) }, [hidden])
  useEffect(() => { if (hidden) setScheduleOpen(false) }, [hidden])

  const activeRole = workspaceContext?.role ?? effectiveRole
  const requiresSchoolSelection = activeRole === 'Executive' || activeRole === 'Data Administrator'
  const awaitingSchoolSelection = requiresSchoolSelection && !schoolId
  const schoolOptions = workspaceContext?.schools ?? []
  const shareScope = useAdministrationFilters('assessments', !hidden, Boolean(workspaceContext), (scope, schoolOnly) => {
    if (!workspaceContext) return
    const incoming = compatibleAdministrationScope(receivedAdministrationScope({ schoolId, sectionGroup, courseNumber, teacherId }, scope, schoolOnly), schoolOptions, workspaceContext.defaultSchoolId,
      !workspaceContext.schoolSelectionEnabled, ['Literacy', 'Numeracy', 'Foundations'])
    if (incoming.schoolId !== schoolId || incoming.sectionGroup !== sectionGroup) setAssessmentTypeFilter('')
    setSchoolId(incoming.schoolId); setSectionGroup(incoming.sectionGroup)
    setCourseNumber(incoming.courseNumber); setTeacherId(incoming.teacherId)
    setCopilotOpen(false)
  })

  useEffect(() => {
    const controller = new AbortController()
    setContextLoading(true)
    setError('')
    setWorkspaceContext(null)
    setDashboard(null)
    setCopilotOpen(false)
    getJson<WorkspaceContext>('/api/assessments/context', controller.signal)
      .then((context) => {
        const requiresExplicitSchool = context.role === 'Executive' || context.role === 'Data Administrator'
        const defaultSchool = requiresExplicitSchool
          ? ''
          : context.defaultSchoolId ?? (context.schools.length === 1 ? context.schools[0].id : '')
        setWorkspaceContext(context)
        setSchoolId(defaultSchool)
        setSectionGroup('')
        setCourseNumber('')
        setTeacherId('')
        setPeriod(1)
        setAssessmentTypeFilter('')
      })
      .catch((requestError: Error) => {
        if (requestError.name !== 'AbortError') setError(requestError.message)
      })
      .finally(() => {
        if (!controller.signal.aborted) setContextLoading(false)
      })
    return () => controller.abort()
  }, [effectiveRole, contextRefreshVersion])

  useEffect(() => {
    if (!workspaceContext || (requiresSchoolSelection && !schoolId)) {
      setDashboard(null)
      setLoading(false)
      return
    }
    const controller = new AbortController()
    const query = new URLSearchParams({ period: String(period) })
    if (assessmentTypeFilter) query.set('assessmentType', assessmentTypeFilter)
    if (schoolId) query.set('schoolId', schoolId)
    if (sectionGroup) query.set('sectionGroup', sectionGroup)
    if (courseNumber) query.set('courseNumber', courseNumber)
    if (teacherId) query.set('teacherId', teacherId)
    setLoading(true)
    setError('')
    setDashboard(null)
    getJson<Dashboard>(`/api/assessments/dashboard?${query.toString()}`, controller.signal)
      .then(value => {
        if (!controller.signal.aborted) { setDashboard(value); setDashboardScope(JSON.stringify([schoolId, sectionGroup, courseNumber, teacherId])) }
      })
      .catch((requestError: Error) => {
        if (requestError.name !== 'AbortError') setError(requestError.message)
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false)
      })
    return () => controller.abort()
  }, [workspaceContext, requiresSchoolSelection, schoolId, sectionGroup, courseNumber, teacherId, period, assessmentTypeFilter, refreshVersion])

  const selectedSchool = schoolOptions.find((school) => school.id === schoolId)?.name ?? ''
  useEffect(() => {
    if (!dashboard || loading || dashboardScope !== JSON.stringify([schoolId, sectionGroup, courseNumber, teacherId])) return
    if (sectionGroup && !dashboard.sectionGroups.some(group => group.value === sectionGroup)) { setSectionGroup(''); setCourseNumber('') }
    else if (courseNumber && !dashboard.courses.some(course => course.value === courseNumber)) setCourseNumber('')
    else if (teacherId && !dashboard.teachers.some(teacher => teacher.value === teacherId)) setTeacherId('')
  }, [dashboard, dashboardScope, loading, schoolId, sectionGroup, courseNumber, teacherId])
  const selectedCourse = dashboard?.courses.find((course) => course.value === courseNumber)?.label ?? ''
  const selectedTeacher = dashboard?.teachers.find((teacher) => teacher.value === teacherId)?.label ?? ''
  const selectedAssessmentType = dashboard?.assessmentType ?? assessmentTypeFilter
  const assessmentTypes = dashboard?.assessmentTypes ?? (dashboard?.assessmentType ? [{ value: dashboard.assessmentType, label: dashboard.assessmentType, curriculum: '' }] : [])
  const hasSchedule = Boolean(dashboard?.assessmentType) && dashboard?.testingRequirementsConfigured !== false
  const breadcrumb = [selectedSchool, sectionGroup, selectedCourse, selectedTeacher, selectedAssessmentType].filter(Boolean)
  useEffect(() => {
    onContextChange({ breadcrumb, filterCount: breadcrumb.length + (period === 1 ? 0 : 1) })
  }, [selectedSchool, sectionGroup, selectedCourse, selectedTeacher, selectedAssessmentType, period, onContextChange])

  const selectedPeriod = dashboard?.periods.find((item) => item.period === period)
    ?? dashboard?.periods[0]
  const selectedRate = selectedPeriod ? completionRate(selectedPeriod.completed, selectedPeriod.expected) : 0
  const selectedMissingCount = selectedPeriod ? Math.max(0, selectedPeriod.expected - selectedPeriod.completed) : 0
  const isDivisionRollup = dashboard?.scopeLabel === 'Division view' && !schoolId
  const ownTeacherView = activeRole === 'Teacher' || Boolean(workspaceContext?.teacherLockedToSignedInUser)
  const individualTeacher = ownTeacherView || Boolean(teacherId)
  const selectedWindowStatus = selectedPeriod?.windowStatus ?? (dashboard ? assessmentWindowStatus(dashboard.schoolYear, period) : null)
  const upcomingWindow = selectedWindowStatus === 'upcoming'
  const noRequiredStudents = selectedWindowStatus === 'not-required' || selectedPeriod?.expected === 0
  const scopeEmptyMessage = !hasSchedule ? dashboard?.requirementMessage ?? 'No testing requirements are configured for this selection.'
    : dashboard?.rosterCount === 0 ? 'No assigned students match these filters.'
      : noRequiredStudents ? `${ownTeacherView ? 'Your students' : individualTeacher ? "This teacher's students" : 'Students in these sections'} do not require ${selectedAssessmentType} assessments in ${selectedPeriod?.label}.`
        : upcomingWindow ? `The ${selectedPeriod?.label} testing window has not started.`
          : individualTeacher ? `${ownTeacherView ? 'Your students' : "This teacher's students"} meet the 95% completion target.`
            : isDivisionRollup ? 'All schools in the selected scope meet the 95% completion target.' : 'All assigned groups meet the 95% completion target.'
  const [title, description] = dashboardHeading(dashboard?.role ?? activeRole, Boolean(schoolId))
  const accountabilityTitle = individualTeacher ? ownTeacherView ? 'Your completion' : 'Teacher completion' : isDivisionRollup
    ? 'Schools needing attention'
    : dashboard?.role === 'School Administrator' || ((dashboard?.role === 'Executive' || dashboard?.role === 'Data Administrator') && Boolean(schoolId))
      ? 'Teacher follow-up'
      : 'Assigned student groups'
  const schoolLabel = schoolOptions.length === 1 ? schoolOptions[0].name : 'All permitted schools'
  const visibleMissing = useMemo(() => selectedPeriod?.missing.slice(0, 6) ?? [], [selectedPeriod])
  const defaultSchoolId = requiresSchoolSelection ? ''
    : workspaceContext?.defaultSchoolId ?? (schoolOptions.length === 1 ? schoolOptions[0].id : '')
  const hasActiveFilters = schoolId !== defaultSchoolId || Boolean(sectionGroup || courseNumber || teacherId || assessmentTypeFilter) || period !== 1

  const resetFilters = () => {
    setAssessmentTypeFilter('')
    const defaultSchool = requiresSchoolSelection
      ? ''
      : workspaceContext?.defaultSchoolId ?? (schoolOptions.length === 1 ? schoolOptions[0].id : '')
    setSchoolId(defaultSchool)
    shareScope({ schoolId: defaultSchool, sectionGroup: '', courseNumber: '', teacherId: '' })
    setSectionGroup('')
    setCourseNumber('')
    setTeacherId('')
    setPeriod(1)
    setCopilotOpen(false)
  }

  const retryLoad = () => {
    if (workspaceContext) setRefreshVersion((value) => value + 1)
    else setContextRefreshVersion((value) => value + 1)
  }

  return (
    <div hidden={hidden} className="hd-class-assignment hd-screeners-layout screeners-landing" data-help-topic={helpTopics.screenerDashboard} data-filters={filtersOpen ? 'open' : 'closed'} data-dashboard-view={isDivisionRollup ? 'division' : 'detail'} data-copilot={copilotOpen ? 'open' : 'closed'}>
      <aside className="hd-filter-rail" id="student-screeners-filter-rail" aria-label="Student Screeners filters">
        <header className="hd-filter-rail__header">
          <div><span className="ui-overline">Student screeners</span><h2>Filters</h2></div>
          <div className="hd-filter-rail__header-actions">
            <ContextHelpButton topic={helpTopics.screenerFilters} label="Help with Student Screeners filters" iconOnly />
            <Button variant="ghost" size="small" aria-label="Close filters" title="Close filters" icon={<X aria-hidden="true" />} onClick={() => setFiltersOpen(false)} />
          </div>
        </header>
        <form className="hd-filter-rail__body" data-help-topic={helpTopics.screenerFilters}>
          <Field id={`${filterId}-view`} label="Dashboard View">
            <select id={`${filterId}-view`} value={audienceLabel(dashboard?.role ?? activeRole)} disabled>
              <option>{audienceLabel(dashboard?.role ?? activeRole)}</option>
            </select>
          </Field>
          <Field id={`${filterId}-school`} label="School">
            <select id={`${filterId}-school`} value={schoolId} disabled={contextLoading || schoolOptions.length === 0 || (!requiresSchoolSelection && schoolOptions.length <= 1)} onChange={(event) => {
              setAssessmentTypeFilter('')
              shareScope({ schoolId: event.target.value, sectionGroup: '', courseNumber: '', teacherId: '' })
              setSchoolId(event.target.value); setSectionGroup(''); setCourseNumber(''); setTeacherId('')
            }}>
              <option value="">{requiresSchoolSelection ? 'Select a permitted school' : schoolLabel}</option>
              {schoolOptions.map((school) => <option key={school.id} value={school.id}>{school.name}</option>)}
            </select>
          </Field>
          <Field id={`${filterId}-group`} label="Section Group">
            <select id={`${filterId}-group`} value={sectionGroup} disabled={!dashboard || loading} onChange={(event) => {
              setAssessmentTypeFilter('')
              shareScope({ schoolId, sectionGroup: event.target.value, courseNumber: '', teacherId: '' })
              setSectionGroup(event.target.value); setCourseNumber(''); setTeacherId('')
            }}>
              <option value="">All section groups</option>
              {(dashboard?.sectionGroups ?? []).map((option) => <option key={option.value} value={option.value}>{option.label}</option>)}
            </select>
          </Field>
          <Field id={`${filterId}-course`} label="Course Name">
            <select id={`${filterId}-course`} value={courseNumber} disabled={!dashboard || loading} onChange={(event) => { shareScope({ schoolId, sectionGroup, courseNumber: event.target.value, teacherId: '' }); setCourseNumber(event.target.value); setTeacherId('') }}>
              <option value="">All course names</option>
              {(dashboard?.courses ?? []).map((option) => <option key={option.value} value={option.value}>{option.label}</option>)}
            </select>
          </Field>
          <Field id={`${filterId}-teacher`} label="Teacher">
            <select id={`${filterId}-teacher`} value={teacherId} disabled={!dashboard || loading || ownTeacherView} onChange={(event) => { shareScope({ schoolId, sectionGroup, courseNumber, teacherId: event.target.value }); setTeacherId(event.target.value) }}>
              <option value="">{ownTeacherView ? 'Your assignments' : 'All teachers'}</option>
              {(dashboard?.teachers ?? []).map((option) => <option key={option.value} value={option.value}>{option.label}</option>)}
            </select>
          </Field>
          <div className="hd-filter-rail__history">
            <span className="hd-filter-rail__history-title ui-overline">Completion filters</span>
            <Field id={`${filterId}-type`} label="Assessment Type"><select id={`${filterId}-type`} value={dashboard?.assessmentType ?? ''} disabled={!dashboard || loading || assessmentTypes.length === 0}
              onChange={event => { setAssessmentTypeFilter(event.target.value); setCopilotOpen(false) }}>
              {assessmentTypes.length === 0 ? <option value="">{schoolId ? 'No configured assessments' : 'Select a school first'}</option> : null}
              {assessmentTypes.map(option => <option key={option.value} value={option.value}>{option.label}</option>)}
            </select></Field>
            <Field id={`${filterId}-period`} label="Assessment Period">
              <select id={`${filterId}-period`} value={period} disabled={!dashboard || loading} onChange={(event) => setPeriod(Number(event.target.value))}>
                <option value={1}>Fall</option><option value={2}>Winter</option><option value={3}>Spring</option>
              </select>
            </Field>
          </div>
        </form>
        {hasActiveFilters ? <footer className="hd-filter-rail__footer"><Button variant="danger-soft" size="small" icon={<RotateCcw aria-hidden="true" />} onClick={resetFilters}>Reset filters</Button></footer> : null}
      </aside>

      <section className="hd-class-assignment__content hd-screeners-dashboard" aria-labelledby="student-screeners-dashboard-heading">
        <header className="hd-screeners-dashboard__heading">
          <div><span className="ui-overline">Actions dashboard</span><h1 id="student-screeners-dashboard-heading">{title}</h1><p>{description}</p></div>
          <div className="hd-screeners-dashboard__heading-actions">
            {awaitingSchoolSelection ? <Badge tone="warning" className="screeners-landing__scope screeners-landing__scope--required">School required</Badge> : null}
            <ContextHelpButton topic={helpTopics.screenerDashboard} label="Help with Student Screeners dashboard" iconOnly />
            <InfoButton label="Testing schedule" aria-expanded={scheduleOpen} onClick={() => setScheduleOpen(true)} />
            <ComposerButton glass variant="secondary" size="small" disabled={!dashboard || loading || !hasSchedule} className={copilotOpen ? 'is-active hd-copilot-trigger hd-copilot-trigger--hybrid' : 'hd-copilot-trigger hd-copilot-trigger--hybrid'} aria-label={copilotOpen ? 'Close Copilot' : 'Open Copilot'} title={!dashboard ? 'Select a school before opening Copilot' : copilotOpen ? 'Close Copilot' : 'Open Copilot'} aria-expanded={copilotOpen} aria-controls="student-screeners-copilot" icon={<Sparkles aria-hidden="true" />} onClick={() => setCopilotOpen((open) => !open)}>Copilot</ComposerButton>
            <Button variant="secondary" size="small" disabled={loading || contextLoading || awaitingSchoolSelection} icon={<RefreshCw className={loading || contextLoading ? 'is-spinning' : undefined} aria-hidden="true" />} onClick={() => setRefreshVersion((value) => value + 1)}>Refresh</Button>
          </div>
        </header>

        {error ? <Notice tone="danger" className="screeners-landing__error" action={<Button variant="secondary" size="small" onClick={retryLoad}>Try again</Button>}>{error}</Notice> : null}
        {contextLoading ? <div className="hd-screeners-dashboard__loading" role="status"><LoaderCircle className="is-spinning" aria-hidden="true" /> Loading permitted schools…</div> : null}
        {!contextLoading && !error && awaitingSchoolSelection ? <div className="hd-live-workspace-state hd-screeners-dashboard__school-prompt" role="status"><School aria-hidden="true" /><div><strong>Select a permitted school</strong><span>Nexus will load completion records, recommended actions, and student follow-up only after you make a selection.</span></div></div> : null}
        {!contextLoading && !dashboard && loading ? <div className="hd-screeners-dashboard__loading" role="status"><LoaderCircle className="is-spinning" aria-hidden="true" /> Loading school screener data…</div> : null}
        {dashboard ? (
          <div className="hd-screeners-dashboard__body" aria-busy={loading}>
            {!hasSchedule ? <Notice tone="info">{scopeEmptyMessage}</Notice> : null}
            {(dashboard.unmappedGradeStudents ?? 0) > 0 ? <Notice tone="warning">{dashboard.unmappedGradeStudents} assigned students have no recognized grade and are excluded from completion totals.</Notice> : null}
            <section className="hd-screeners-summary" aria-label="Completion summary">
              <article><span>Eligible students</span><strong>{hasSchedule ? selectedPeriod?.expected ?? 0 : '—'}</strong><small>Current filtered roster</small><UsersRound aria-hidden="true" /></article>
              <article className={hasSchedule ? 'is-complete' : undefined}><span>Completed</span><strong>{hasSchedule ? selectedPeriod?.completed ?? 0 : '—'}</strong><small>{selectedPeriod?.label}{selectedAssessmentType ? ` · ${selectedAssessmentType}` : ''}</small><CheckCircle2 aria-hidden="true" /></article>
              <article className={hasSchedule && !upcomingWindow && !noRequiredStudents ? 'is-missing' : undefined}><span>{!hasSchedule ? 'Not configured' : upcomingWindow ? 'Not started' : noRequiredStudents ? 'Not required' : 'Missing'}</span><strong>{hasSchedule ? selectedMissingCount : '—'}</strong><small>{upcomingWindow ? 'Testing window has not opened' : noRequiredStudents ? 'No assessments required' : 'Require follow-up'}</small>{upcomingWindow ? <Clock3 aria-hidden="true" /> : <AlertTriangle aria-hidden="true" />}</article>
              <article><span>Completion rate</span><strong>{hasSchedule && (selectedPeriod?.expected ?? 0) > 0 ? `${selectedRate}%` : '—'}</strong><small>Target 95%</small><BarChart3 aria-hidden="true" /></article>
            </section>

            <div className="hd-screeners-dashboard__workspace">
              <div className="hd-screeners-dashboard__detail">
            <section className="hd-screeners-periods" aria-labelledby="screeners-periods-heading">
              <header><div><span className="ui-overline">Assessment windows</span><h2 id="screeners-periods-heading">Completion by Period</h2></div><small>{dashboard.schoolYear}</small></header>
              <div>{dashboard.periods.map((item) => {
                const rate = completionRate(item.completed, item.expected)
                const windowState = item.windowStatus ?? assessmentWindowStatus(dashboard.schoolYear, item.period)
                const windowLabel = !hasSchedule ? 'Not configured' : windowState === 'not-required' ? 'Not required' : windowState === 'upcoming' ? 'Upcoming window' : windowState === 'closed' ? 'Window closed' : item.period === period ? 'Selected window' : 'Assessment window'
                const progressLabel = !hasSchedule ? 'Testing requirements not configured' : windowState === 'not-required' || item.expected === 0 ? 'No assessments required' : windowState === 'upcoming'
                  ? item.completed === 0 ? 'Not started' : `Window not started · ${rate}% complete`
                  : `${Math.max(0, item.expected - item.completed)} missing · ${rate}% complete`
                return <button type="button" key={item.period} disabled={!hasSchedule} aria-pressed={period === item.period} className={period === item.period ? 'is-active' : undefined} onClick={() => setPeriod(item.period)}>
                  <span><strong>{item.label}</strong><small>{windowLabel}</small></span>
                  <span>{hasSchedule ? <><strong>{item.completed}</strong> of {item.expected} complete</> : '—'}</span>
                  <span className="hd-screeners-periods__track"><i style={{ inlineSize: `${rate}%` }} /></span>
                  <span>{progressLabel}</span>
                </button>
              })}</div>
            </section>

            <div className="hd-screeners-dashboard__columns">
              <section className="hd-screeners-actions" aria-labelledby="recommended-actions-heading">
                <header><div><span className="ui-overline">Recommended actions</span><h2 id="recommended-actions-heading">What needs attention</h2></div><strong>{dashboard.recommendedActions.length} {dashboard.recommendedActions.length === 1 ? 'action' : 'actions'}</strong></header>
                <div>{dashboard.recommendedActions.length === 0 ? <article><span><CheckCircle2 aria-hidden="true" /></span><div><strong>{!hasSchedule ? 'Testing requirements not configured' : upcomingWindow ? 'Testing window not started' : noRequiredStudents ? 'No assessments required' : 'No immediate follow-up'}</strong><small>{!hasSchedule || upcomingWindow || noRequiredStudents ? scopeEmptyMessage : 'The selected scope has no outstanding completion actions.'}</small></div></article> : dashboard.recommendedActions.map((action, index) => {
                  const priority = actionPriority(action.priority)
                  return <article key={action.title}>
                  <span className={index === 0 && action.kind === 'missing' ? 'is-high' : undefined}>{action.kind === 'missing' ? <AlertTriangle aria-hidden="true" /> : <Clock3 aria-hidden="true" />}</span>
                  <div><strong>{action.title}</strong><small>{action.detail}</small></div><Badge tone={priority.tone} className="screeners-landing__priority">{priority.label}</Badge><Button variant="ghost" size="small" aria-label={`Review ${action.title}`} icon={<ChevronRight aria-hidden="true" />} />
                </article>})}</div>
              </section>
              <section className="hd-screeners-accountability" aria-labelledby="screeners-accountability-heading">
                <header><div><span className="ui-overline">Accountability</span><h2 id="screeners-accountability-heading">{accountabilityTitle}</h2></div><small>{selectedPeriod?.label}</small></header>
                <div>{!hasSchedule || noRequiredStudents || upcomingWindow || dashboard.accountability.length === 0
                  ? <p className="hd-screeners-accountability__empty">{scopeEmptyMessage}</p>
                  : individualTeacher ? <div className="screeners-landing__personal-completion">
                    <strong>{ownTeacherView ? 'Your students' : selectedTeacher || 'Selected teacher'}</strong>
                    <span>{selectedPeriod?.completed} of {selectedPeriod?.expected} {selectedAssessmentType} assessments complete</span>
                    <progress value={selectedPeriod?.completed ?? 0} max={selectedPeriod?.expected || 1} aria-label={ownTeacherView ? 'Your assessment completion' : 'Selected teacher assessment completion'} />
                    <small>{selectedMissingCount} outstanding · {selectedRate}% complete</small>
                  </div>
                  : dashboard.accountability.map((item) => <button type="button" key={item.id} onClick={isDivisionRollup ? () => {
                    setAssessmentTypeFilter('')
                    shareScope({ schoolId: item.id, sectionGroup: '', courseNumber: '', teacherId: '' })
                    setSchoolId(item.id); setSectionGroup(''); setCourseNumber(''); setTeacherId('')
                  } : undefined} disabled={!isDivisionRollup} title={isDivisionRollup ? `Open ${item.label}` : undefined}>
                    <span><strong>{item.label}</strong><span>{item.completionRate}%</span></span>
                    <span><i style={{ inlineSize: `${item.completionRate}%` }} /></span>
                    {isDivisionRollup ? <small>{item.missing} missing · Select for details</small> : null}
                  </button>)}</div>
              </section>
            </div>

            {isDivisionRollup ? (
              <aside className="hd-screeners-rollup-guidance">
                <UsersRound aria-hidden="true" />
                <div><strong>Student follow-up is available at school level</strong><span>Select an exception school above or use the School filter to load teacher and student detail.</span></div>
              </aside>
            ) : (
              <section className="hd-screeners-missing" aria-labelledby="missing-students-heading">
                <header><div><span className="ui-overline">Student follow-up</span><h2 id="missing-students-heading">{selectedPeriod?.label} · {!hasSchedule ? 'Testing requirements not configured' : upcomingWindow ? 'Testing not started' : noRequiredStudents ? 'No assessments required' : `Missing students (${selectedMissingCount})`}</h2></div>{hasSchedule && !upcomingWindow && !noRequiredStudents && selectedMissingCount > visibleMissing.length ? <Button variant="secondary" size="small" icon={<ChevronRight aria-hidden="true" />}>View all missing</Button> : null}</header>
                <div>{!hasSchedule || upcomingWindow || noRequiredStudents || visibleMissing.length === 0 ? <article><div><strong>{!hasSchedule ? 'No testing requirements configured' : upcomingWindow ? 'Testing window not started' : noRequiredStudents ? 'No assessments required' : 'No missing students'}</strong><span>{!hasSchedule || upcomingWindow || noRequiredStudents ? scopeEmptyMessage : 'The selected scope is complete for this assessment window.'}</span></div></article> : visibleMissing.map((student) => <article key={student.id}><div><strong>{studentDisplayMode === 'obfuscated' ? student.obfuscatedName ?? student.name : student.name}</strong><span>{student.grade ?? 'Grade not recorded'} · ASN {studentDisplayMode === 'obfuscated' ? student.obfuscatedAsn ?? student.asn ?? '—' : student.asn ?? '—'}</span></div><span>Result missing</span><Button size="small" icon={<Eye aria-hidden="true" />} disabled={!student.teacherSection}
                  title={!student.teacherSection ? 'Refresh Student Screeners to load review details.' : undefined}
                  onClick={() => { if (student.teacherSection) setReviewSubject({ studentId: student.id,
                    displayName: studentDisplayMode === 'obfuscated' ? student.obfuscatedName ?? 'Student name unavailable' : student.name,
                    teacherSection: student.teacherSection, schoolYear: dashboard.schoolYear, periodLabel: selectedPeriod?.label ?? '',
                    assessmentType: selectedAssessmentType, historyFocus: dashboard.assessmentFocus ?? undefined }) }}>Review</Button></article>)}</div>
              </section>
            )}
              </div>
              {copilotOpen ? <ScreenersCopilotRail
                key={`${dashboard.scopeLabel}|${selectedPeriod?.period}|${schoolId}|${sectionGroup}|${courseNumber}|${teacherId}|${dashboard.assessmentType}|${studentDisplayMode}`}
                scope={dashboard.scopeLabel}
                role={dashboard.role}
                period={selectedPeriod?.label ?? 'Current period'}
                school={selectedSchool}
                assessmentType={dashboard.assessmentType}
                eligible={selectedPeriod?.expected ?? 0}
                completed={selectedPeriod?.completed ?? 0}
                missing={selectedMissingCount}
                completion={selectedRate}
                schoolId={schoolId}
                sectionGroup={sectionGroup}
                courseNumber={courseNumber}
                teacherId={teacherId}
                assessmentPeriod={selectedPeriod?.period ?? period}
                obfuscateStudentData={studentDisplayMode === 'obfuscated'}
                onClose={() => setCopilotOpen(false)}
              /> : null}
            </div>
          </div>
        ) : null}
      </section>
      <AssessmentTestingSchedule open={scheduleOpen && !hidden} schoolId={schoolId} schoolName={selectedSchool} onClose={() => setScheduleOpen(false)} />
      {reviewSubject && !hidden ? <StudentScreenerReview key={reviewSubject.studentId} subject={reviewSubject} role={activeRole}
        studentDisplayMode={studentDisplayMode} onClose={() => setReviewSubject(null)} onAssessmentChanged={() => setRefreshVersion(value => value + 1)} /> : null}
    </div>
  )
}
