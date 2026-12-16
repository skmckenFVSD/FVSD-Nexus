import { useEffect, useId, useMemo, useRef, useState, type Dispatch, type SetStateAction } from 'react'
import { createPortal } from 'react-dom'
import { Button, Field, getFieldAria, Notice, Panel } from './components/ui'
import { ContextHelpButton } from './ContextHelpButton'
import './AssessmentHistory.css'
import './AssessmentEntry.css'
import { assessmentDateInSchoolYear, assessmentPeriodForDate, assessmentPermissions } from './assessmentGovernance'
import { AssessmentHistoryDetails } from './AssessmentHistoryDetails'
import { assessmentContextValue, assessmentHistoryFocus, visibleAssessmentGroups } from './assessmentHistory'
import type { AssessmentHistoryRecord, AssessmentHistoryGroup, StudentAssessmentHistoryResponse } from './assessmentHistory'
import { assessmentHelpTopic, helpTopics } from './helpTopics'
import { AssessmentCompletion } from './AssessmentCompletion'
import { emptyAssessmentWorkspaceSelection, type AssessmentWorkspaceSelection } from './AssessmentWorkspaceState'
import type { IppPreviewContext } from './IppPreview'
import {
  BookOpenCheck,
  Check,
  CheckCircle2,
  ChevronRight,
  CircleAlert,
  Eye,
  GraduationCap,
  ListRestart,
  LoaderCircle,
  Pencil,
  Plus,
  RotateCcw,
  School,
  Search,
  Trash2,
  UserRound,
  UsersRound,
  X,
} from 'lucide-react'

type SchoolOption = { id: string; name: string }
type SectionGroupOption = { value: string; label: string; sortOrder: number }

type WorkspaceContext = {
  role: string
  schools: SchoolOption[]
  defaultSchoolId: string | null
  schoolSelectionEnabled: boolean
  teacherLockedToSignedInUser: boolean
}

type TeacherSection = {
  id: string
  sectionNumber: string
  schoolId: string
  schoolName: string
  sectionGroup: string
  sectionGroupOrder: number
  courseNumber: string
  courseName: string
  sortOrder: number
  teacherId: string
  teacherName: string
  studentCount: number
}

type Student = {
  studentSectionId: string
  sectionNumber?: string
  id: string
  name: string
  obfuscatedName?: string
  asn?: string
  obfuscatedAsn?: string
  dateOfBirth?: string
  gender?: string
  grade?: string
  gradeValue?: number
  spedCategory?: string
  spedSeries?: string
  fnmi?: string
  eslCategory?: string
  spokenLanguage?: string
}

type StudentDisplayMode = 'real' | 'obfuscated'

type StudentAssessmentPeriodStatus = {
  period: number
  label: string
  required: boolean
  complete: boolean
}

type StudentAssessmentRequirementStatus = {
  assessmentType: string
  simulated: boolean
  periods: StudentAssessmentPeriodStatus[]
}

type StudentAssessmentStatus = {
  studentId: string
  schoolYear: string
  assessments: StudentAssessmentRequirementStatus[]
}

type StudentPlanHistoryRecord = {
  id: string
  name: string
  schoolYear: string
  gradeAtPlan?: string
  schoolAtPlan?: string
  teacherAtPlan?: string
  courseName?: string
  curriculum?: string
  statusCode: number
  status: string
  modifiedOn?: string
}

type TosrecReferenceOption = {
  rawScore: number
  standardScore: number
  percentileRank: string
  descriptiveTermId: string
  descriptiveTerm: string
  descriptiveTermFill?: string
  descriptiveTermFont?: string
}

type AssessmentTypeOption = {
  value: string
  enabled: boolean
}

const assessmentTypeOptions = [
  { value: 'TOSREC', label: 'TOSREC' },
  { value: 'TOWRE', label: 'TOWRE', disabled: true },
  { value: 'PNSA', label: 'PNSA', disabled: true },
  { value: 'WRAT-5', label: 'WRAT-5', disabled: true },
]

async function getJson<T>(url: string): Promise<T> {
  const response = await fetch(url, { credentials: 'include', cache: 'no-store' })
  if (!response.ok) {
    const problem = await response.json().catch(() => null) as { title?: string } | null
    throw new ApiRequestError(problem?.title ?? `Request failed (${response.status})`, response.status)
  }
  return response.json() as Promise<T>
}

async function sendJson(url: string, method: 'POST' | 'PATCH', body: unknown): Promise<void> {
  const response = await fetch(url, {
    method,
    credentials: 'include',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  })
  if (!response.ok) {
    const problem = await response.json().catch(() => null) as { title?: string; error?: string } | null
    throw new ApiRequestError(problem?.title ?? problem?.error ?? `Request failed (${response.status})`, response.status)
  }
}

async function deleteRecord(url: string, eTag?: string): Promise<void> {
  const response = await fetch(url, {
    method: 'DELETE',
    credentials: 'include',
    headers: eTag ? { 'If-Match': eTag } : undefined,
  })
  if (!response.ok) {
    const problem = await response.json().catch(() => null) as { title?: string; error?: string } | null
    throw new ApiRequestError(problem?.title ?? problem?.error ?? `Request failed (${response.status})`, response.status)
  }
}

class ApiRequestError extends Error {
  readonly status: number

  constructor(message: string, status: number) {
    super(message)
    this.status = status
  }
}

export function AssessmentWorkspace({ currentSchoolYear, studentDisplayMode = 'real', completion = false, selection, setSelection, onOpenIpp }: {
  currentSchoolYear?: string
  studentDisplayMode?: StudentDisplayMode
  completion?: boolean
  selection: AssessmentWorkspaceSelection
  setSelection: Dispatch<SetStateAction<AssessmentWorkspaceSelection>>
  onOpenIpp?: (context: IppPreviewContext) => void
}) {
  const [context, setContext] = useState<WorkspaceContext | null>(null)
  const [sectionGroups, setSectionGroups] = useState<SectionGroupOption[]>([])
  const [sections, setSections] = useState<TeacherSection[]>([])
  const [students, setStudents] = useState<Student[]>([])
  const [selectedSectionId, setSelectedSectionId] = useState('')
  const [loadingContext, setLoadingContext] = useState(true)
  const [loadingSectionGroups, setLoadingSectionGroups] = useState(false)
  const [loadingSections, setLoadingSections] = useState(false)
  const [loadingStudents, setLoadingStudents] = useState(false)
  const [studentStatuses, setStudentStatuses] = useState<Record<string, StudentAssessmentStatus>>({})
  const [studentStatusesSectionId, setStudentStatusesSectionId] = useState('')
  const [studentStatusesLoading, setStudentStatusesLoading] = useState(false)
  const [studentStatusesError, setStudentStatusesError] = useState('')
  const studentStatusesRequest = useRef<Promise<void> | null>(null)
  const selectedSectionIdRef = useRef(selectedSectionId)
  selectedSectionIdRef.current = selectedSectionId
  const [error, setError] = useState<string | null>(null)
  const [needsReconnect, setNeedsReconnect] = useState(false)

  useEffect(() => {
    let cancelled = false
    setLoadingContext(true)
    getJson<WorkspaceContext>('/api/assessments/context')
      .then((workspaceContext) => {
        if (cancelled) return
        setContext(workspaceContext)
        setSelection((current) => ({
          ...current,
          schoolId: current.schoolId || workspaceContext.defaultSchoolId || '',
        }))
      })
      .catch((requestError: Error) => {
        if (!cancelled) {
          setError(requestError.message)
          setNeedsReconnect(requestError instanceof ApiRequestError && requestError.status === 401)
        }
      })
      .finally(() => {
        if (!cancelled) setLoadingContext(false)
      })
    return () => { cancelled = true }
  }, [])

  useEffect(() => {
    if (completion && selection.studentId) {
      setSelection((current) => ({ ...current, studentId: '' }))
    }
  }, [completion, selection.studentId, setSelection])

  useEffect(() => {
    let cancelled = false
    setSectionGroups([])
    if (!selection.schoolId) return

    setLoadingSectionGroups(true)
    setError(null)
    getJson<SectionGroupOption[]>(
      `/api/assessments/section-groups?schoolId=${encodeURIComponent(selection.schoolId)}`,
    )
      .then((options) => {
        if (!cancelled) setSectionGroups(options)
      })
      .catch((requestError: Error) => {
        if (!cancelled) {
          setError(requestError.message)
          setNeedsReconnect(requestError instanceof ApiRequestError && requestError.status === 401)
        }
      })
      .finally(() => {
        if (!cancelled) setLoadingSectionGroups(false)
      })

    return () => { cancelled = true }
  }, [selection.schoolId])

  useEffect(() => {
    let cancelled = false
    setSections([])
    setStudents([])
    setSelectedSectionId('')
    if (!selection.schoolId || !selection.sectionGroup) return

    setLoadingSections(true)
    setError(null)
    const query = new URLSearchParams({
      schoolId: selection.schoolId,
      sectionGroup: selection.sectionGroup,
    })
    getJson<TeacherSection[]>(`/api/assessments/teacher-sections?${query.toString()}`)
      .then((rows) => {
        if (cancelled) return
        setSections(rows)
        if (context?.teacherLockedToSignedInUser) {
          const teacherIds = unique(rows.map((row) => row.teacherId))
          if (teacherIds.length === 1) {
            setSelection((current) => ({ ...current, teacherId: teacherIds[0] }))
          }
        }
      })
      .catch((requestError: Error) => {
        if (!cancelled) setError(requestError.message)
      })
      .finally(() => {
        if (!cancelled) setLoadingSections(false)
      })
    return () => { cancelled = true }
  }, [selection.schoolId, selection.sectionGroup, context?.teacherLockedToSignedInUser])

  useEffect(() => {
    setStudentStatuses({})
    setStudentStatusesSectionId('')
    setStudentStatusesError('')
    studentStatusesRequest.current = null
  }, [selectedSectionId])

  function loadStudentStatuses() {
    if (!selectedSectionId
      || studentStatusesSectionId === selectedSectionId
      || studentStatusesRequest.current) return

    setStudentStatusesLoading(true)
    setStudentStatusesError('')
    const sectionId = selectedSectionId
    const request = getJson<StudentAssessmentStatus[]>(
      `/api/assessments/teacher-sections/${encodeURIComponent(sectionId)}/student-statuses`,
    )
      .then((statuses) => {
        if (selectedSectionIdRef.current !== sectionId) return
        setStudentStatuses(Object.fromEntries(statuses.map((status) => [status.studentId, status])))
        setStudentStatusesSectionId(sectionId)
      })
      .catch((requestError: Error) => {
        if (selectedSectionIdRef.current === sectionId) setStudentStatusesError(requestError.message)
      })
      .finally(() => {
        studentStatusesRequest.current = null
        setStudentStatusesLoading(false)
      })
    studentStatusesRequest.current = request
  }

  function invalidateStudentStatuses() {
    setStudentStatuses({})
    setStudentStatusesSectionId('')
    setStudentStatusesError('')
    studentStatusesRequest.current = null
  }

  const courseOptions = useMemo(() => uniqueBy(
    sections.filter((section) =>
      (!selection.sectionGroup || section.sectionGroup === selection.sectionGroup)
      && (!selection.teacherId || section.teacherId === selection.teacherId)
      && section.studentCount > 0),
    (section) => section.courseNumber,
  ).sort(compareSections), [sections, selection.sectionGroup, selection.teacherId])

  const teacherOptions = useMemo(() => uniqueBy(
    sections.filter((section) =>
      (!selection.sectionGroup || section.sectionGroup === selection.sectionGroup)
      && (!selection.courseNumber || section.courseNumber === selection.courseNumber)
      && section.studentCount > 0),
    (section) => section.teacherId,
  ).sort((left, right) => left.teacherName.localeCompare(right.teacherName)), [sections, selection.sectionGroup, selection.courseNumber])

  const visibleSections = useMemo(() => sections.filter((section) =>
    (!selection.sectionGroup || section.sectionGroup === selection.sectionGroup)
    && (!selection.courseNumber || section.courseNumber === selection.courseNumber)
    && (!selection.teacherId || section.teacherId === selection.teacherId)
    && section.studentCount > 0,
  ), [sections, selection.sectionGroup, selection.courseNumber, selection.teacherId])

  const courseGroups = useMemo(() => {
    const grouped = new Map<string, TeacherSection[]>()
    visibleSections.forEach((section) => {
      const key = `${section.courseNumber}|${section.courseName}`
      grouped.set(key, [...(grouped.get(key) ?? []), section])
    })
    return [...grouped.values()]
  }, [visibleSections])

  const selectedSection = sections.find((section) => section.id === selectedSectionId)
  const selectedStudent = students.find((student) => student.id === selection.studentId)
  const sectionCapabilities = getSectionGroupCapabilities(selection.sectionGroup)
  const displayStudents = useMemo(() => [...students].sort((left, right) =>
    getStudentDisplayName(left, studentDisplayMode).localeCompare(getStudentDisplayName(right, studentDisplayMode))),
  [students, studentDisplayMode])

  const clearLoadedStudents = () => {
    setSelectedSectionId('')
    setStudents([])
    setSelection((current) => ({ ...current, studentId: '' }))
  }

  const changeSchool = (schoolId: string) => {
    setSelection({ ...emptyAssessmentWorkspaceSelection, schoolId })
    setStudents([])
    setSelectedSectionId('')
  }

  const changeSectionGroup = (sectionGroup: string) => {
    setSelection((current) => ({
      ...current,
      sectionGroup,
      courseNumber: '',
      teacherId: context?.teacherLockedToSignedInUser ? current.teacherId : '',
      studentId: '',
    }))
    clearLoadedStudents()
  }

  const changeCourse = (courseNumber: string) => {
    setSelection((current) => ({ ...current, courseNumber, studentId: '' }))
    clearLoadedStudents()
  }

  const changeTeacher = (teacherId: string) => {
    setSelection((current) => ({ ...current, teacherId, studentId: '' }))
    clearLoadedStudents()
  }

  const chooseSection = async (section: TeacherSection) => {
    setSelectedSectionId(section.id)
    setSelection((current) => ({
      ...current,
      courseNumber: section.courseNumber,
      teacherId: section.teacherId,
      studentId: '',
    }))
    setStudents([])
    setLoadingStudents(true)
    setError(null)
    try {
      const rows = await getJson<Student[]>(`/api/assessments/teacher-sections/${section.id}/students`)
      setStudents(rows)
    } catch (requestError) {
      setSelectedSectionId('')
      setError(requestError instanceof Error ? requestError.message : 'Students could not be loaded.')
    } finally {
      setLoadingStudents(false)
    }
  }

  const reset = () => {
    setSelection((current) => ({
      ...emptyAssessmentWorkspaceSelection,
      schoolId: current.schoolId || context?.defaultSchoolId || '',
    }))
    setSelectedSectionId('')
    setStudents([])
    setError(null)
  }

  const selectStudent = (studentId: string) => {
    setSelection((current) => ({ ...current, studentId }))
  }

  if (loadingContext) {
    return <div className="assessment-loading">Loading your governed Class Assignment workspace…</div>
  }

  if (needsReconnect) {
    return (
      <section className="assessment-session-panel">
        <div className="sign-in-icon"><BookOpenCheck size={30} /></div>
        <span className="eyebrow">Delegated Dataverse connection</span>
        <h2>Reconnect your Microsoft session</h2>
        <p>{error ?? 'Your browser sign-in is still valid, but the delegated service session needs to be refreshed.'}</p>
        <a className="primary-button" href="/api/auth/signin">Reconnect Microsoft services</a>
      </section>
    )
  }

  return (
    <div className="assessment-workspace">
      <section className="assessment-filter-panel" aria-label="Classroom Assignment Filters">
        <div className="assessment-panel-heading">
          <div>
            <h2>{completion ? 'Assessment Filters' : 'Classroom Assignment Filters'}</h2>
            <p>{completion ? 'Review current-year completion by school, section group, course, teacher and assessment type.' : 'Choose a school, section group, course and teacher to load students and open their assessment or annual-plan history.'}</p>
          </div>
        </div>

        <div className="assessment-filter-grid">
          <SelectFilter
            label="School"
            value={selection.schoolId}
            placeholder="Select school"
            options={(context?.schools ?? []).map((school) => ({ value: school.id, label: school.name }))}
            disabled={!context?.schoolSelectionEnabled}
            onChange={changeSchool}
          />
          <SelectFilter
            label="Section Group"
            value={selection.sectionGroup}
            placeholder="Select section group"
            options={[...sectionGroups]
              .sort((left, right) => left.sortOrder - right.sortOrder)
              .map((section) => ({ value: section.value, label: section.label }))}
            disabled={!selection.schoolId || loadingSectionGroups}
            onChange={changeSectionGroup}
          />
          <SelectFilter
            label="Course Name"
            value={selection.courseNumber}
            placeholder="Select course name"
            options={courseOptions.map((section) => ({ value: section.courseNumber, label: section.courseName }))}
            disabled={!selection.sectionGroup || loadingSections}
            onChange={changeCourse}
          />
        </div>
        <div className="assessment-filter-grid assessment-filter-secondary">
          <SelectFilter
            label="Teacher"
            value={selection.teacherId}
            placeholder="Select teacher"
            options={teacherOptions.map((section) => ({ value: section.teacherId, label: section.teacherName }))}
            disabled={!selection.sectionGroup || loadingSections || Boolean(context?.teacherLockedToSignedInUser)}
            onChange={changeTeacher}
          />
          {completion ? (
            <SelectFilter
              label="Assessment Type"
              value={selection.assessmentType}
              placeholder="Select assessment type"
              options={assessmentTypeOptions}
              onChange={(assessmentType) => setSelection((current) => ({ ...current, assessmentType }))}
            />
          ) : null}
          {!completion && students.length > 0 ? (
            <SelectFilter
              label="Student"
              value={selection.studentId}
              placeholder="Select student"
              options={displayStudents.map((student) => ({
                value: student.id,
                label: getStudentDisplayName(student, studentDisplayMode),
              }))}
              onChange={selectStudent}
            />
          ) : null}
          <button type="button" className="assessment-reset" onClick={reset}>
            <RotateCcw size={14} /> Reset filters
          </button>
        </div>
      </section>

      {error ? <div className="error-banner"><CircleAlert size={18} />{error}</div> : null}

      {completion ? <AssessmentCompletion assessmentType={selection.assessmentType} schoolId={selection.schoolId} sectionGroup={selection.sectionGroup}
        courseNumber={selection.courseNumber} teacherId={selection.teacherId}
        studentDisplayMode={studentDisplayMode} currentSchoolYear={currentSchoolYear} /> : <>
      <section className={`assessment-results card${!loadingStudents && selectedSectionId && students.length > 0 ? ' with-student-roster' : ''}${selectedStudent ? ' with-selected-student' : ''}`}>
        <div className="assessment-results-heading">
          <div>
            <h2>{selectedSection ? `${selectedSection.courseName} · ${selectedSection.teacherName}` : selection.sectionGroup ? `${sectionGroups.find((group) => group.value === selection.sectionGroup)?.label ?? selection.sectionGroup} Sections` : 'Sections'}</h2>
            <p>{selectedSection ? `${students.length} assigned students loaded from Dataverse.` : 'Select a teacher section to load its current student roster.'}</p>
          </div>
          <div className="assessment-result-count"><UsersRound size={16} />{visibleSections.length} sections</div>
        </div>

        {loadingSectionGroups && !selection.sectionGroup ? (
          <div className="assessment-empty">Loading available Section Groups…</div>
        ) : loadingSections ? (
          <div className="assessment-empty">Loading sections…</div>
        ) : !selection.schoolId ? (
          <AssessmentEmpty icon={School} text="Select a school to begin." />
        ) : !selection.sectionGroup ? (
          <AssessmentEmpty icon={Search} text="Select a Section Group to load its Class Assignments." />
        ) : courseGroups.length === 0 ? (
          <AssessmentEmpty icon={Search} text="No teacher sections match the current filters." />
        ) : (
          <div className="teacher-section-groups">
            {courseGroups.filter((group) => !selectedStudent || group.some((section) => section.id === selectedSectionId)).map((group) => (
              <div className="teacher-section-group" key={`${group[0].courseNumber}|${group[0].courseName}`}>
                <div className="teacher-section-course">
                  <GraduationCap size={17} />
                  <div>
                    <strong>{group[0].courseName}</strong>
                    <span>{group[0].sectionGroup} · {group[0].courseNumber}</span>
                  </div>
                </div>
                <div className="teacher-section-list">
                  {group.filter((section) => !selectedStudent || section.id === selectedSectionId).map((section) => (
                    <button
                      type="button"
                      className={selectedSectionId === section.id ? 'teacher-section-button selected' : 'teacher-section-button'}
                      aria-pressed={selectedSectionId === section.id}
                      onClick={() => chooseSection(section)}
                      key={section.id}
                    >
                      <span className="teacher-section-icon"><UserRound size={16} /></span>
                      <span className="teacher-section-copy">
                        <strong>{section.teacherName}</strong>
                        <small>{section.studentCount} students</small>
                      </span>
                      <ChevronRight size={16} />
                    </button>
                  ))}
                  {selectedStudent ? (
                    <>
                      <article className="selected-student-summary" aria-label="Selected student">
                        <strong>{getStudentDisplayName(selectedStudent, studentDisplayMode)}</strong>
                        <span>{selectedStudent.grade ?? 'Grade not recorded'}</span>
                        <span>ASN: {getStudentDisplayAsn(selectedStudent, studentDisplayMode)}</span>
                      </article>
                      <div className="student-roster-actions selected-student-actions">
                        <button type="button" onClick={() => selectStudent('')}>
                          <ListRestart size={14} /> Back to class list
                        </button>
                      </div>
                    </>
                  ) : null}
                </div>
              </div>
            ))}
          </div>
        )}

        {loadingStudents ? <div className="assessment-student-loading">Loading assigned students…</div> : null}
        {!loadingStudents && selectedSectionId && students.length > 0 && !selectedStudent ? (
          <div className="student-roster">
            <div className="student-roster-heading">
              <div>
                <span className="eyebrow">Assigned students</span>
                <h3>{selectedSection?.teacherName}</h3>
              </div>
              <div className="student-roster-actions">
                <span>{students.length} students</span>
              </div>
            </div>
            <div className="student-card-grid">
              {displayStudents
                .filter((student) => !selection.studentId || student.id === selection.studentId)
                .map((student) => (
                  <StudentCard
                    student={student}
                    studentDisplayMode={studentDisplayMode}
                    assessmentStatus={studentStatuses[student.id]}
                    assessmentStatusLoading={studentStatusesLoading}
                    assessmentStatusError={studentStatusesError}
                    onPreview={loadStudentStatuses}
                    selected={student.id === selection.studentId}
                    onSelect={() => selectStudent(student.id)}
                    key={student.studentSectionId}
                  />
                ))}
            </div>
          </div>
        ) : null}
      </section>

      {selectedStudent && sectionCapabilities.plans ? (
        <StudentPlanPanel
          student={selectedStudent}
          studentDisplayMode={studentDisplayMode}
          currentSchoolYear={currentSchoolYear}
          teacherSectionId={selectedSectionId}
          teacherSection={selectedSection}
          onOpenIpp={onOpenIpp}
        />
      ) : null}
      {selectedStudent && sectionCapabilities.assessments ? (
        <StudentAssessmentPanel
          student={selectedStudent}
          studentDisplayMode={studentDisplayMode}
          currentSchoolYear={currentSchoolYear}
          focusArea={selection.sectionGroup}
          teacherSectionId={selectedSectionId}
          teacherSection={selectedSection}
          role={context?.role ?? ''}
          onAssessmentChanged={invalidateStudentStatuses}
        />
      ) : null}
      </>}
    </div>
  )
}

function SelectFilter({ label, value, placeholder, options, disabled = false, onChange }: {
  label: string
  value: string
  placeholder: string
  options: { value: string; label: string; disabled?: boolean }[]
  disabled?: boolean
  onChange: (value: string) => void
}) {
  return (
    <label className="assessment-select-filter">
      <span>{label}</span>
      <select value={value} disabled={disabled} onChange={(event) => onChange(event.target.value)}>
        <option value="">{placeholder}</option>
        {options.map((option) => <option value={option.value} disabled={option.disabled} key={option.value}>{option.label}</option>)}
      </select>
    </label>
  )
}

function AssessmentEmpty({ icon: Icon, text }: { icon: typeof School; text: string }) {
  return <div className="assessment-empty"><Icon size={24} /><span>{text}</span></div>
}

function StudentCard({ student, studentDisplayMode, assessmentStatus, assessmentStatusLoading, assessmentStatusError, selected, onSelect, onPreview }: {
  student: Student
  studentDisplayMode: StudentDisplayMode
  assessmentStatus?: StudentAssessmentStatus
  assessmentStatusLoading: boolean
  assessmentStatusError: string
  selected: boolean
  onSelect: () => void
  onPreview: () => void
}) {
  const studentName = getStudentDisplayName(student, studentDisplayMode)
  const studentAsn = getStudentDisplayAsn(student, studentDisplayMode)
  const [previewOpen, setPreviewOpen] = useState(false)
  const [previewPosition, setPreviewPosition] = useState({ left: 0, top: 0 })
  const cardRef = useRef<HTMLElement | null>(null)
  const previewTimer = useRef<ReturnType<typeof setTimeout> | null>(null)
  const previewId = `student-status-${student.id}`

  useEffect(() => () => {
    if (previewTimer.current) clearTimeout(previewTimer.current)
  }, [])

  function openPreview(immediate = false) {
    if (previewTimer.current) clearTimeout(previewTimer.current)
    previewTimer.current = setTimeout(() => {
      const bounds = cardRef.current?.getBoundingClientRect()
      if (!bounds) return
      const previewWidth = 310
      const previewHeight = 235
      const left = Math.max(10, Math.min(bounds.left, window.innerWidth - previewWidth - 10))
      const top = bounds.bottom + previewHeight + 10 <= window.innerHeight
        ? bounds.bottom + 8
        : Math.max(10, bounds.top - previewHeight - 8)
      setPreviewPosition({ left, top })
      setPreviewOpen(true)
      onPreview()
    }, immediate ? 0 : 300)
  }

  function closePreview() {
    if (previewTimer.current) clearTimeout(previewTimer.current)
    setPreviewOpen(false)
  }

  return (
    <>
    <article
      ref={cardRef}
      className={`student-card interactive${selected ? ' selected' : ''}`}
      role="button"
      tabIndex={0}
      aria-pressed={selected}
      aria-label={`Select ${studentName}`}
      aria-describedby={previewOpen ? previewId : undefined}
      onClick={onSelect}
      onPointerEnter={() => openPreview()}
      onPointerLeave={closePreview}
      onFocus={() => openPreview(true)}
      onBlur={closePreview}
      onKeyDown={(event) => {
        if (event.key === 'Escape') {
          closePreview()
          return
        }
        if (event.key === 'Enter' || event.key === ' ') {
          event.preventDefault()
          onSelect()
        }
      }}
    >
      <div className="student-card-heading">
        <div><strong>{studentName}</strong><span>{student.grade ?? 'Grade not recorded'}</span></div>
      </div>
      <dl>
        <div><dt>ASN</dt><dd>{studentAsn}</dd></div>
        <div><dt>Date of birth</dt><dd>{formatDate(student.dateOfBirth)}</dd></div>
        <div><dt>Gender</dt><dd>{student.gender ?? 'Not recorded'}</dd></div>
        <div><dt>SPED</dt><dd>{student.spedCategory ?? student.spedSeries ?? 'Not coded'}</dd></div>
      </dl>
    </article>
    {previewOpen ? createPortal(
      <aside
        id={previewId}
        className="student-assessment-preview"
        role="tooltip"
        style={{ left: previewPosition.left, top: previewPosition.top }}
      >
        <div className="student-assessment-preview-heading">
          <strong>Assessment completion</strong>
          <span>{assessmentStatus?.schoolYear ?? 'Current year'}</span>
        </div>
        {!assessmentStatus && !assessmentStatusError ? <p>{assessmentStatusLoading ? 'Loading assessment status…' : 'Preparing assessment status…'}</p>
          : assessmentStatusError && !assessmentStatus ? <p>{assessmentStatusError}</p>
          : !assessmentStatus || assessmentStatus.assessments.length === 0
            ? <p>No assessments are required for this student in the selected class.</p>
            : <>
              <div className="student-assessment-preview-grid" role="table" aria-label={`${studentName} assessment completion`}>
                <span aria-hidden="true" />
                {['Fall', 'Winter', 'Spring'].map((period) => <span className="preview-period" role="columnheader" key={period}>{period}</span>)}
                {assessmentStatus.assessments.flatMap((assessment) => [
                  <span className="preview-assessment" role="rowheader" key={`${assessment.assessmentType}-label`}>
                    {assessment.assessmentType}{assessment.simulated ? <small>Simulated</small> : null}
                  </span>,
                  ...assessment.periods.map((period) => <span
                    className={`preview-status${period.required ? period.complete ? ' complete' : ' missing' : ' not-required'}`}
                    role="cell"
                    aria-label={`${period.label}: ${period.required ? assessment.simulated ? `simulated ${period.complete ? 'complete' : 'missing'}` : period.complete ? 'complete' : 'missing' : 'not required'}`}
                    key={`${assessment.assessmentType}-${period.period}`}
                  >
                    {period.required ? period.complete ? <Check size={16} /> : <X size={16} /> : <span aria-hidden="true">—</span>}
                  </span>),
                ])}
              </div>
              <p className="student-assessment-preview-note">TOSREC is live from Dataverse. Other rows are simulated for this UX preview.</p>
            </>}
      </aside>,
      document.body,
    ) : null}
    </>
  )
}

export function StudentPlanPanel({ student, studentDisplayMode, currentSchoolYear, teacherSectionId, teacherSection, onOpenIpp }: {
  student: Student
  studentDisplayMode: StudentDisplayMode
  currentSchoolYear?: string
  teacherSectionId: string
  teacherSection?: TeacherSection
  onOpenIpp?: (context: IppPreviewContext) => void
}) {
  const planHeadingId = useId()
  const [yearView, setYearView] = useState<'current' | 'previous'>('current')
  const [plans, setPlans] = useState<StudentPlanHistoryRecord[]>([])
  const [loadingPlans, setLoadingPlans] = useState(false)
  const [planError, setPlanError] = useState<string | null>(null)
  const [plansNeedReconnect, setPlansNeedReconnect] = useState(false)
  const studentName = getStudentDisplayName(student, studentDisplayMode)

  useEffect(() => {
    setYearView('current')
  }, [student.id])

  useEffect(() => {
    let cancelled = false
    setPlans([])
    setPlanError(null)
    setPlansNeedReconnect(false)
    if (!teacherSectionId) return

    setLoadingPlans(true)
    getJson<StudentPlanHistoryRecord[]>(
      `/api/class-assignments/teacher-sections/${teacherSectionId}/students/${student.id}/plans`,
    )
      .then((records) => {
        if (!cancelled) setPlans(records)
      })
      .catch((requestError: Error) => {
        if (!cancelled) {
          setPlanError(requestError.message)
          setPlansNeedReconnect(requestError instanceof ApiRequestError && requestError.status === 401)
        }
      })
      .finally(() => {
        if (!cancelled) setLoadingPlans(false)
      })

    return () => { cancelled = true }
  }, [student.id, teacherSectionId])

  const currentPlans = plans.filter((plan) => sameSchoolYear(plan.schoolYear, currentSchoolYear))
  const visiblePlans = plans.filter((plan) => yearView === 'current'
    ? sameSchoolYear(plan.schoolYear, currentSchoolYear)
    : !sameSchoolYear(plan.schoolYear, currentSchoolYear))

  const openPlan = (plan?: StudentPlanHistoryRecord) => {
    onOpenIpp?.({
      teacherSectionId,
      studentId: student.id,
      planId: plan?.id,
      studentName,
      studentAsn: getStudentDisplayAsn(student, studentDisplayMode),
      grade: plan?.gradeAtPlan ?? student.grade,
      schoolName: plan?.schoolAtPlan ?? teacherSection?.schoolName,
      schoolYear: plan?.schoolYear ?? currentSchoolYear,
      teacherName: plan?.teacherAtPlan ?? teacherSection?.teacherName,
      courseName: plan?.courseName ?? teacherSection?.courseName,
    })
  }

  return (
    <section className="student-assessment-panel assessment-history-panel student-plan-panel card" aria-labelledby={planHeadingId} data-help-topic={helpTopics.programPlans}>
      <header className="student-assessment-heading">
        <div>
          <h2 id={planHeadingId}>Student Program Plan History</h2>
          <p>Saved Student Program Plans for the selected student.</p>
        </div>
        <div className="student-assessment-actions">
          <ContextHelpButton topic={helpTopics.programPlans} label="Help with Student Program Plan history" iconOnly />
        {!loadingPlans && !planError && currentPlans.length === 0 ? (
            <Button variant="secondary" size="small" icon={<GraduationCap size={16} aria-hidden="true" />}
              disabled={!onOpenIpp}
              onClick={() => openPlan()}
            >
              Add Program Plan
            </Button>
        ) : null}
        </div>
      </header>

      <div className="assessment-history-body">
      <div className="assessment-history-toolbar">
        <div className="assessment-year-tabs" role="group" aria-label="Student Program Plan school years">
          <Button size="small" variant={yearView === 'current' ? 'primary' : 'ghost'}
            aria-pressed={yearView === 'current'}
            onClick={() => setYearView('current')}
          >
            Current Year
          </Button>
          <Button size="small" variant={yearView === 'previous' ? 'primary' : 'ghost'}
            aria-pressed={yearView === 'previous'}
            onClick={() => setYearView('previous')}
          >
            Previous Years
          </Button>
        </div>
      </div>

      {currentPlans.length > 1 ? (
        <div className="error-banner"><CircleAlert size={18} />More than one plan exists for the current school year. The records require reconciliation before another plan can be created.</div>
      ) : null}

      {loadingPlans ? (
        <div className="assessment-history-loading" role="status">Loading Student Program Plan history…</div>
      ) : plansNeedReconnect ? (
        <div className="assessment-history-reconnect">
          <BookOpenCheck size={24} />
          <div>
            <strong>Reconnect Microsoft services</strong>
            <span>Refresh your Microsoft connection to load Student Program Plan history.</span>
          </div>
          <a href="/api/auth/signin">Reconnect</a>
        </div>
      ) : planError ? (
        <div className="error-banner"><CircleAlert size={18} />{planError}</div>
      ) : visiblePlans.length > 0 ? (
        <div className="assessment-history-list">
          {visiblePlans.map((plan) => (
            <article className="assessment-history-record student-plan-record" key={plan.id}>
              <div><span>Plan</span><strong>Student Program Plan</strong></div>
              <div><span>School year</span><strong>{plan.schoolYear}</strong></div>
              <div><span>Grade</span><strong>{plan.gradeAtPlan ?? student.grade ?? 'Not recorded'}</strong></div>
              <div><span>School</span><strong>{plan.schoolAtPlan ?? teacherSection?.schoolName ?? 'Not recorded'}</strong></div>
                        <div>
                          <span>Status</span>
                          <strong className={`student-plan-status ${getStudentPlanStatusClass(plan.statusCode, plan.status)}`}>
                            {getStudentPlanStatusLabel(plan.statusCode, plan.status)}
                          </strong>
                        </div>
              <div><span>Last updated</span><strong>{formatDate(plan.modifiedOn)}</strong></div>
              <Button variant="secondary" size="small" icon={<Eye size={16} aria-hidden="true" />}
                    aria-label={`Open ${studentName}'s ${plan.schoolYear} Student Program Plan`}
                onClick={() => openPlan(plan)}
              >
                Open
              </Button>
            </article>
          ))}
        </div>
      ) : (
        <AssessmentHistoryEmpty text={yearView === 'current'
          ? `No Student Program Plan was found for ${currentSchoolYear || 'the current school year'}.`
          : 'No previous Student Program Plan records were found for this student.'} />
      )}
      </div>
    </section>
  )
}

export function StudentAssessmentPanel({ student, studentDisplayMode, currentSchoolYear, focusArea, teacherSectionId, teacherSection, role, onAssessmentChanged, initialAssessmentType }: {
  student: Student
  studentDisplayMode: StudentDisplayMode
  currentSchoolYear?: string
  focusArea: string
  teacherSectionId: string
  teacherSection?: TeacherSection
  role: string
  onAssessmentChanged: () => void
  initialAssessmentType?: string
}) {
  const assessmentHeadingId = useId()
  const [yearView, setYearView] = useState<'current' | 'previous'>('current')
  const [historyGroups, setHistoryGroups] = useState<AssessmentHistoryGroup[]>([])
  const [loadingHistory, setLoadingHistory] = useState(false)
  const [historyError, setHistoryError] = useState<string | null>(null)
  const [historyNeedsReconnect, setHistoryNeedsReconnect] = useState(false)
  const [assessmentModalOpen, setAssessmentModalOpen] = useState(false)
  const [editingRecord, setEditingRecord] = useState<AssessmentHistoryRecord | null>(null)
  const [historyRefreshKey, setHistoryRefreshKey] = useState(0)
  const [saveNotice, setSaveNotice] = useState<string | null>(null)
  const historyFocus = assessmentHistoryFocus(focusArea)

  useEffect(() => {
    setYearView('current')
  }, [student.id])

  useEffect(() => {
    let cancelled = false
    setHistoryGroups([])
    setHistoryError(null)
    setHistoryNeedsReconnect(false)
    if (!historyFocus || !teacherSectionId) return

    setLoadingHistory(true)
    getJson<StudentAssessmentHistoryResponse>(
      `/api/assessments/teacher-sections/${teacherSectionId}/students/${student.id}/history?focusArea=${encodeURIComponent(historyFocus)}`,
    )
      .then((records) => {
        if (!cancelled) setHistoryGroups(records.groups)
      })
      .catch((requestError: Error) => {
        if (!cancelled) {
          setHistoryError(requestError.message)
          setHistoryNeedsReconnect(requestError instanceof ApiRequestError && requestError.status === 401)
        }
      })
      .finally(() => {
        if (!cancelled) setLoadingHistory(false)
      })

    return () => { cancelled = true }
  }, [student.id, teacherSectionId, historyFocus, historyRefreshKey])

  const visibleGroups = visibleAssessmentGroups(historyGroups, currentSchoolYear, yearView)
  const selectedHistoryGroup = editingRecord ? historyGroups.find(group => group.assessmentType === editingRecord.assessmentType) : undefined

  return (
    <section className="student-assessment-panel assessment-history-panel card" aria-labelledby={assessmentHeadingId} data-help-topic={helpTopics.screeners}>
      <header className="student-assessment-heading">
        <div>
          <h2 id={assessmentHeadingId}>Student {historyFocus || focusArea ? `${historyFocus || focusArea} ` : ''}Assessment History</h2>
          <p>Saved assessments for the selected student.</p>
        </div>
        <div className="student-assessment-actions">
          <ContextHelpButton topic={helpTopics.screeners} label="Help with assessment history" iconOnly />
          <Button variant="secondary" size="small" icon={<Plus size={16} aria-hidden="true" />}
            onClick={() => {
              setEditingRecord(null)
              setAssessmentModalOpen(true)
              setSaveNotice(null)
            }}
          >
            Add Assessment
          </Button>
        </div>
      </header>

      <div className="assessment-history-body">
      <div className="assessment-history-toolbar">
        <div className="assessment-year-tabs" role="group" aria-label="Assessment school years">
          <Button size="small" variant={yearView === 'current' ? 'primary' : 'ghost'}
            aria-pressed={yearView === 'current'}
            onClick={() => setYearView('current')}
          >
            Current Year
          </Button>
          <Button size="small" variant={yearView === 'previous' ? 'primary' : 'ghost'}
            aria-pressed={yearView === 'previous'}
            onClick={() => setYearView('previous')}
          >
            Previous Years
          </Button>
        </div>
      </div>

      {saveNotice ? <div className="assessment-save-notice"><CheckCircle2 size={17} />{saveNotice}</div> : null}

      {!historyFocus ? (
        <AssessmentHistoryEmpty text={`No Literacy or Numeracy assessment groups are mapped to ${focusArea || 'this section group'} yet.`} />
      ) : loadingHistory ? (
        <div className="assessment-history-loading" role="status">Loading assessment history…</div>
      ) : historyNeedsReconnect ? (
        <div className="assessment-history-reconnect">
          <BookOpenCheck size={24} />
          <div>
            <strong>Reconnect Microsoft services</strong>
            <span>Refresh your Microsoft connection to load assessment history.</span>
          </div>
          <a href="/api/auth/signin">Reconnect</a>
        </div>
      ) : historyError ? (
        <div className="error-banner"><CircleAlert size={18} />{historyError}</div>
      ) : visibleGroups.length ? visibleGroups.map(group => (
        <section className="assessment-history-group" key={group.assessmentType} aria-labelledby={`${group.assessmentType}-history-heading`}>
          <div className="assessment-history-group-heading">
            <div>
              <h3 id={`${group.assessmentType}-history-heading`}>{group.assessmentType}</h3>
            </div>
            <span>{group.records.length} {group.records.length === 1 ? 'record' : 'records'}</span>
          </div>
            <div className="assessment-history-list">
              {group.records.map((record) => (
                <article className="assessment-history-record" key={record.id}>
                  <div><span>School year</span><strong>{record.schoolYear}</strong></div>
                  <div><span>{group.contextLabel}</span><strong>{assessmentContextValue(group, record)}</strong></div>
                  <div><span>{group.scoreLabel}</span><strong>{record.exempt ? 'Exempt' : record[group.scoreField] ?? '—'}</strong></div>
                  <div className="assessment-history-term">
                    <span>Descriptive term</span>
                    <strong style={{
                      backgroundColor: record.descriptiveTermFill || '#eef2f5',
                      color: record.descriptiveTermFont || '#29465d',
                    }}>
                      {record.descriptiveTerm}
                    </strong>
                  </div>
                  <Button variant="secondary" size="small" icon={<Eye size={16} aria-hidden="true" />}
                    aria-label={`View ${record.assessmentType} ${assessmentContextValue(group, record)} assessment`}
                    onClick={() => {
                      setEditingRecord(record)
                      setAssessmentModalOpen(true)
                      setSaveNotice(null)
                    }}
                  >
                    View
                  </Button>
                </article>
              ))}
            </div>
        </section>
      )) : <AssessmentHistoryEmpty text={`No assessments were found for ${yearView === 'current' ? currentSchoolYear || 'the current year' : 'previous years'}.`} />}
      </div>

      {assessmentModalOpen && editingRecord && editingRecord.assessmentType !== 'TOSREC' && selectedHistoryGroup ? (
        <AssessmentHistoryDetails record={editingRecord} group={selectedHistoryGroup} studentName={getStudentDisplayName(student, studentDisplayMode)}
          onClose={() => { setAssessmentModalOpen(false); setEditingRecord(null) }} />
      ) : assessmentModalOpen && teacherSection ? (
        <AssessmentEntryModal
          student={student}
          studentDisplayMode={studentDisplayMode}
          teacherSection={teacherSection}
          focusArea={historyFocus ?? focusArea}
          currentSchoolYear={currentSchoolYear ?? ''}
          existingRecord={editingRecord}
          role={role}
          initialAssessmentType={initialAssessmentType}
          onClose={() => {
            setAssessmentModalOpen(false)
            setEditingRecord(null)
          }}
          onSaved={() => {
            const wasEditing = Boolean(editingRecord)
            setLoadingHistory(true)
            setHistoryError(null)
            setHistoryNeedsReconnect(false)
            setAssessmentModalOpen(false)
            setEditingRecord(null)
            if (!wasEditing) setYearView('current')
            setSaveNotice(wasEditing ? 'TOSREC assessment updated.' : 'TOSREC assessment added.')
            setHistoryRefreshKey((value) => value + 1)
            onAssessmentChanged()
          }}
          onDeleted={() => {
            setLoadingHistory(true)
            setHistoryError(null)
            setHistoryNeedsReconnect(false)
            setAssessmentModalOpen(false)
            setEditingRecord(null)
            setSaveNotice('TOSREC assessment deleted.')
            setHistoryRefreshKey((value) => value + 1)
            onAssessmentChanged()
          }}
        />
      ) : null}
    </section>
  )
}

export function AssessmentEntryModal({
  student,
  studentDisplayMode,
  teacherSection,
  focusArea,
  currentSchoolYear,
  existingRecord,
  role = '',
  onClose,
  onSaved,
  onDeleted,
  initialAssessmentType = '',
  className,
}: {
  student: Pick<Student, 'id' | 'name' | 'obfuscatedName' | 'dateOfBirth' | 'grade'>
  studentDisplayMode: StudentDisplayMode
  teacherSection: Pick<TeacherSection, 'id' | 'schoolName' | 'courseNumber' | 'courseName' | 'teacherName'>
  focusArea: string
  currentSchoolYear: string
  existingRecord: AssessmentHistoryRecord | null
  role?: string
  onClose: () => void
  onSaved: () => void
  onDeleted: () => void
  initialAssessmentType?: string
  className?: string
}) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const fieldId = useId()
  const keepEditingRef = useRef<HTMLButtonElement>(null)
  const discardChangesRef = useRef<HTMLButtonElement>(null)
  const cancelDeleteRef = useRef<HTMLButtonElement>(null)
  const confirmDeleteRef = useRef<HTMLButtonElement>(null)
  const assessmentTypes = useMemo(
    () => getAssessmentTypeOptions(student.grade, focusArea),
    [student.grade, focusArea],
  )
  const initialValues = useMemo(() => ({
    assessmentType: existingRecord?.assessmentType ?? initialAssessmentType,
    assessmentDate: toDateInputValue(existingRecord?.assessmentDate),
    period: getPeriodValue(existingRecord?.period)?.toString() ?? '',
    exempt: existingRecord ? (existingRecord.exempt ? 'yes' : 'no') : '',
    exemptReason: existingRecord?.exemptReason ?? '',
    totalCorrect: existingRecord?.totalCorrect?.toString() ?? '',
    totalError: existingRecord?.totalError?.toString() ?? '',
  }), [existingRecord, initialAssessmentType])
  const [assessmentType, setAssessmentType] = useState(initialValues.assessmentType)
  const [assessmentDate, setAssessmentDate] = useState(initialValues.assessmentDate)
  const [period, setPeriod] = useState(initialValues.period)
  const [exempt, setExempt] = useState(initialValues.exempt)
  const [exemptReason, setExemptReason] = useState(initialValues.exemptReason)
  const [totalCorrect, setTotalCorrect] = useState(initialValues.totalCorrect)
  const [totalError, setTotalError] = useState(initialValues.totalError)
  const [references, setReferences] = useState<TosrecReferenceOption[]>([])
  const [loadingReferences, setLoadingReferences] = useState(false)
  const [referenceError, setReferenceError] = useState<string | null>(null)
  const [saveError, setSaveError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)
  const [formMode, setFormMode] = useState<'new' | 'view' | 'edit'>(existingRecord ? 'view' : 'new')
  const [discardConfirmOpen, setDiscardConfirmOpen] = useState(false)
  const [deleteConfirmOpen, setDeleteConfirmOpen] = useState(false)
  const [deleteError, setDeleteError] = useState<string | null>(null)
  const [deleting, setDeleting] = useState(false)

  const isReadOnly = formMode === 'view'
  const permissions = assessmentPermissions(role, existingRecord?.schoolYear, currentSchoolYear, getPeriodValue(existingRecord?.period))
  const existingRecordEditable = permissions.canEdit
  const canDeleteAssessment = permissions.canDelete
  const assessmentDatePeriod = getAssessmentPeriodForDate(assessmentDate)
  const assessmentDateError = !isReadOnly && assessmentDate && assessmentDatePeriod
    ? !assessmentDateInSchoolYear(assessmentDate, currentSchoolYear)
      ? 'Assessment Date must be within the current school year.'
      : existingRecord && existingRecordEditable
        && !assessmentPermissions(role, currentSchoolYear, currentSchoolYear, assessmentDatePeriod).canEdit
        ? 'Assessment Date must remain within the current period.'
        : undefined
    : undefined
  const availablePeriodOptions = assessmentDatePeriod
    ? assessmentPeriodOptions.filter((option) => option.value === assessmentDatePeriod)
    : []
  const isExempt = exempt === 'yes'
  const schoolYear = existingRecord?.schoolYear || currentSchoolYear
  const chronologicalAge = calculateChronologicalAge(student.dateOfBirth, assessmentDate)
  const curriculum = assessmentType ? getAssessmentCurriculum(assessmentType) : ''
  const schoolAtAssessment = existingRecord?.schoolAtAssessment || teacherSection.schoolName
  const gradeAtAssessment = existingRecord?.gradeAtAssessment || student.grade || ''
  const courseNumber = existingRecord?.courseNumber || teacherSection.courseNumber
  const courseName = existingRecord?.courseName || teacherSection.courseName
  const teacherAtAssessment = existingRecord?.teacherAtAssessment || teacherSection.teacherName
  const assessmentDetailsComplete = Boolean(
    assessmentType
    && assessmentDate
    && period
    && Number(period) === assessmentDatePeriod
    && exempt
    && (!isExempt || exemptReason.trim()),
  )
  const assessmentSnapshotComplete = Boolean(
    assessmentDetailsComplete
    && chronologicalAge
    && curriculum
    && schoolAtAssessment
    && gradeAtAssessment
    && schoolYear
    && courseNumber
    && courseName
    && teacherAtAssessment,
  )
  const scoringComplete = isExempt || (totalCorrect !== '' && totalError !== '')
  const rawScore = scoringComplete && !isExempt
    ? Math.max(0, Number(totalCorrect) - Number(totalError))
    : null
  const score = rawScore === null
    ? null
    : references.find((option) => option.rawScore === rawScore) ?? null
  const formSnapshot = JSON.stringify({ assessmentType, assessmentDate, period, exempt, exemptReason, totalCorrect, totalError })
  const initialSnapshot = JSON.stringify(initialValues)
  const isDirty = formSnapshot !== initialSnapshot
  const canSave = assessmentType === 'TOSREC'
    && !isReadOnly
    && assessmentDateInSchoolYear(assessmentDate, currentSchoolYear)
    && (!existingRecord || (existingRecordEditable && assessmentPermissions(role, currentSchoolYear, currentSchoolYear, Number(period)).canEdit))
    && assessmentSnapshotComplete
    && scoringComplete
    && (isExempt || Boolean(score))
    && !loadingReferences
    && !saving

  useEffect(() => {
    const dialog = dialogRef.current
    if (dialog && !dialog.open) dialog.showModal()
    const previousOverflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    return () => {
      document.body.style.overflow = previousOverflow
      if (dialog?.open) dialog.close()
    }
  }, [])

  useEffect(() => {
    if (discardConfirmOpen) keepEditingRef.current?.focus()
  }, [discardConfirmOpen])

  useEffect(() => {
    if (deleteConfirmOpen) cancelDeleteRef.current?.focus()
  }, [deleteConfirmOpen])

  useEffect(() => {
    let cancelled = false
    setReferences([])
    setReferenceError(null)
    if (assessmentType !== 'TOSREC' || !assessmentDetailsComplete || isExempt || !period) return

    setLoadingReferences(true)
    getJson<TosrecReferenceOption[]>(
      `/api/assessments/teacher-sections/${teacherSection.id}/students/${student.id}/entry/tosrec/references?period=${period}`,
    )
      .then((options) => {
        if (!cancelled) setReferences(options)
      })
      .catch((requestError: Error) => {
        if (!cancelled) setReferenceError(requestError.message)
      })
      .finally(() => {
        if (!cancelled) setLoadingReferences(false)
      })
    return () => { cancelled = true }
  }, [assessmentType, isExempt, assessmentDetailsComplete, period, student.id, teacherSection.id])

  const closeImmediately = () => {
    dialogRef.current?.close()
    onClose()
  }

  const requestClose = () => {
    if (saving || deleting) return
    if (!isReadOnly && isDirty) {
      setDiscardConfirmOpen(true)
      return
    }
    closeImmediately()
  }

  const saveAssessment = async () => {
    if (!canSave) return
    setSaving(true)
    setSaveError(null)
    const body = {
      assessmentDate,
      period: Number(period),
      exempt: isExempt,
      exemptReason: isExempt ? exemptReason.trim() : null,
      totalCorrect: isExempt ? null : Number(totalCorrect),
      totalError: isExempt ? null : Number(totalError),
      eTag: existingRecord?.eTag ?? null,
    }
    const baseUrl = `/api/assessments/teacher-sections/${teacherSection.id}/students/${student.id}/entry/tosrec`
    try {
      await sendJson(
        existingRecord ? `${baseUrl}/${existingRecord.id}` : baseUrl,
        existingRecord ? 'PATCH' : 'POST',
        body,
      )
      onSaved()
    } catch (requestError) {
      setSaveError(requestError instanceof Error ? requestError.message : 'The assessment could not be saved.')
    } finally {
      setSaving(false)
    }
  }

  const deleteAssessment = async () => {
    if (!existingRecord || !canDeleteAssessment || deleting) return
    setDeleting(true)
    setDeleteError(null)
    try {
      await deleteRecord(
        `/api/assessments/teacher-sections/${teacherSection.id}/students/${student.id}/entry/tosrec/${existingRecord.id}`,
        existingRecord.eTag,
      )
      onDeleted()
    } catch (requestError) {
      setDeleteError(requestError instanceof Error ? requestError.message : 'The assessment could not be deleted.')
    } finally {
      setDeleting(false)
    }
  }

  return (
    <dialog
      ref={dialogRef}
      className={`ui-dialog ui-dialog--native assessment-entry-dialog${className ? ` ${className}` : ''}`}
      data-help-topic={assessmentHelpTopic(assessmentType)}
      aria-labelledby="assessment-entry-title"
      onCancel={(event) => {
        event.preventDefault()
        if (deleteConfirmOpen && !deleting) setDeleteConfirmOpen(false)
        else if (discardConfirmOpen) setDiscardConfirmOpen(false)
        else requestClose()
      }}
    >
      <div className="assessment-entry-shell">
        <header className="assessment-entry-header ui-dialog__header">
          <div>
            <span className="eyebrow">Assessment data entry</span>
            <h2 id="assessment-entry-title">
              {formMode === 'new' ? 'Add Student Assessment' : formMode === 'edit' ? 'Edit Student Assessment' : 'View Student Assessment'}
            </h2>
            <p>{getStudentDisplayName(student, studentDisplayMode)} · {student.grade ?? 'Grade not recorded'}</p>
          </div>
          <div className="ui-dialog__header-actions">
            <ContextHelpButton topic={assessmentHelpTopic(assessmentType)}
              label="Help with this assessment" iconOnly />
            <Button variant="ghost" size="small" aria-label="Close assessment" autoFocus={Boolean(existingRecord)} icon={<X size={18} aria-hidden="true" />} onClick={requestClose} disabled={saving || deleting} />
          </div>
        </header>

        <div className="assessment-entry-content ui-dialog__body">
          <Panel className="assessment-type-panel">
          <Field id={`${fieldId}-type`} label="Assessment Type" description="Based on the student's curriculum and grade.">
            <select
              {...getFieldAria(`${fieldId}-type`, { hasDescription: true })}
              value={assessmentType}
              disabled={Boolean(existingRecord) || isReadOnly}
              autoFocus={!existingRecord}
              onChange={(event) => {
                setAssessmentType(event.target.value)
                setTotalCorrect('')
                setTotalError('')
                setReferences([])
              }}
            >
              <option value="">Select Assessment Type</option>
              {assessmentTypes.map((option) => (
                <option value={option.value} disabled={!option.enabled} key={option.value}>
                  {option.value}{option.enabled ? '' : ' — scoring form not yet connected'}
                </option>
              ))}
            </select>
          </Field>
          </Panel>

          {assessmentType ? <Panel title="Assessment Detail">
            <div className="assessment-master-grid">
              <Field id={`${fieldId}-date`} label="Assessment Date" required error={assessmentDateError}>
                <input
                  {...getFieldAria(`${fieldId}-date`, { hasError: Boolean(assessmentDateError) })} aria-required={!isReadOnly}
                  type="date"
                  value={assessmentDate}
                  disabled={isReadOnly}
                  onChange={(event) => {
                    setAssessmentDate(event.target.value)
                    setPeriod('')
                    setTotalCorrect('')
                    setTotalError('')
                  }}
                />
              </Field>
              <Field id={`${fieldId}-period`} label="Period" required error={assessmentDate && !assessmentDatePeriod ? 'No assessment period is available for this date.' : undefined}>
                <select
                  {...getFieldAria(`${fieldId}-period`, { hasError: Boolean(assessmentDate && !assessmentDatePeriod) })} aria-required={!isReadOnly}
                  value={period}
                  disabled={isReadOnly || !assessmentDate}
                  onChange={(event) => {
                    setPeriod(event.target.value)
                    setTotalCorrect('')
                    setTotalError('')
                  }}
                >
                  <option value="">Select period</option>
                  {availablePeriodOptions.map((option) => (
                    <option value={option.value} key={option.value}>{option.label}</option>
                  ))}
                </select>
              </Field>
              <Field id={`${fieldId}-exempt`} label="Exempt" required>
                <select id={`${fieldId}-exempt`} aria-required={!isReadOnly} disabled={isReadOnly} value={exempt} onChange={(event) => setExempt(event.target.value)}>
                  <option value="">Select exempt status</option>
                  <option value="no">No</option>
                  <option value="yes">Yes</option>
                </select>
              </Field>
              {isExempt ? <Field id={`${fieldId}-reason`} label="Exempt Reason" required className="assessment-reason-field">
                <textarea
                  id={`${fieldId}-reason`} aria-required={!isReadOnly}
                  rows={3}
                  value={exemptReason}
                  disabled={isReadOnly}
                  placeholder="Enter the reason for exemption"
                  onChange={(event) => setExemptReason(event.target.value)}
                />
              </Field> : null}
            </div>
          </Panel> : <div className="assessment-inline-empty">Select an assessment type to continue.</div>}

          {assessmentDetailsComplete && assessmentType === 'TOSREC' && !isExempt ? (
            <Panel title="Assessment Scoring" className="assessment-score-panel" actions={<><span className="assessment-score-type">TOSREC</span>{loadingReferences ? <span className="assessment-section-state"><LoaderCircle className="spin" size={14} />Loading reference</span> : null}</>}>

              {referenceError ? <Notice tone="danger">{referenceError}</Notice> : null}
              {!referenceError && !loadingReferences && references.length === 0 ? (
                <div className="assessment-inline-empty">No TOSREC reference values match this Grade and Period.</div>
              ) : null}
              {references.length > 0 ? (
                <>
                  <div className="assessment-score-inputs">
                    <Field id={`${fieldId}-correct`} label="Total Correct" required>
                      <select id={`${fieldId}-correct`} aria-required={!isReadOnly} disabled={isReadOnly} value={totalCorrect} onChange={(event) => setTotalCorrect(event.target.value)}>
                        <option value="">Select total correct</option>
                        {references.map((option) => <option value={option.rawScore} key={option.rawScore}>{option.rawScore}</option>)}
                      </select>
                    </Field>
                    <Field id={`${fieldId}-error`} label="Total Error" required>
                      <select id={`${fieldId}-error`} aria-required={!isReadOnly} disabled={isReadOnly} value={totalError} onChange={(event) => setTotalError(event.target.value)}>
                        <option value="">Select total error</option>
                        {references.map((option) => <option value={option.rawScore} key={option.rawScore}>{option.rawScore}</option>)}
                      </select>
                    </Field>
                  </div>

                  {scoringComplete ? (
                    <div className="assessment-calculated-results" aria-live="polite">
                      <ReadOnlyAssessmentField label="Raw Score" value={rawScore?.toString() ?? '—'} />
                      <ReadOnlyAssessmentField label="Standard Score" value={score?.standardScore.toString() ?? 'No matching reference'} />
                      <ReadOnlyAssessmentField label="Percentile Rank" value={score?.percentileRank ?? 'No matching reference'} />
                      <div className="assessment-result-field">
                        <span>Descriptive Term</span>
                        <strong style={{
                          backgroundColor: score?.descriptiveTermFill || '#eef2f5',
                          color: score?.descriptiveTermFont || '#29465d',
                        }}>
                          {score?.descriptiveTerm ?? 'No matching reference'}
                        </strong>
                      </div>
                    </div>
                  ) : null}
                </>
              ) : null}
            </Panel>
          ) : assessmentDetailsComplete && assessmentType === 'TOSREC' && isExempt ? (
            <div className="assessment-exempt-note"><CheckCircle2 size={18} />TOSREC scoring is not required for an exempt assessment.</div>
          ) : assessmentType && assessmentType !== 'TOSREC' ? (
            <div className="assessment-inline-empty">The {assessmentType} scoring form will be connected in a later Phase 1 increment.</div>
          ) : assessmentType ? (
            <div className="assessment-inline-empty">Please complete the Assessment Details before continuing to Assessment Specific Scoring</div>
          ) : null}

          {saveError ? <Notice tone="danger">{saveError}</Notice> : null}
        </div>

        <footer className="assessment-entry-footer ui-dialog__footer">
          <span>{isReadOnly ? 'Viewing the saved assessment record.' : 'Assessment record is not created or updated until Save is selected.'}</span>
          <div>
            <Button variant="secondary" size="small" onClick={requestClose} disabled={saving || deleting}>{isReadOnly ? 'Close' : 'Cancel'}</Button>
            {isReadOnly && existingRecord && canDeleteAssessment ? (
              <Button variant="danger" size="small" icon={<Trash2 size={16} aria-hidden="true" />} onClick={() => {
                setDeleteError(null)
                setDeleteConfirmOpen(true)
              }}>
                Delete Assessment
              </Button>
            ) : null}
            {isReadOnly && existingRecordEditable ? (
              <Button variant="primary" size="small" icon={<Pencil size={16} aria-hidden="true" />} onClick={() => {
                setFormMode('edit')
                setSaveError(null)
              }}>
                Edit
              </Button>
            ) : !isReadOnly ? (
              <Button variant="primary" size="small" icon={<CheckCircle2 size={16} aria-hidden="true" />} busy={saving} disabled={!canSave} onClick={saveAssessment}>
                {saving ? 'Saving…' : 'Save Assessment'}
              </Button>
            ) : null}
          </div>
        </footer>

        {discardConfirmOpen ? (
          <div className="assessment-discard-backdrop">
            <section
              className="assessment-discard-dialog"
              role="alertdialog"
              aria-modal="true"
              aria-labelledby="assessment-discard-title"
              aria-describedby="assessment-discard-description"
              onKeyDown={(event) => {
                if (event.key !== 'Tab') return
                if (event.shiftKey && document.activeElement === keepEditingRef.current) {
                  event.preventDefault()
                  discardChangesRef.current?.focus()
                } else if (!event.shiftKey && document.activeElement === discardChangesRef.current) {
                  event.preventDefault()
                  keepEditingRef.current?.focus()
                }
              }}
            >
              <div className="assessment-discard-heading">
                <span><CircleAlert size={20} /></span>
                <div>
                  <h3 id="assessment-discard-title">Discard unsaved changes?</h3>
                  <p id="assessment-discard-description">Any changes made since opening this assessment will be lost.</p>
                </div>
              </div>
              <div className="assessment-discard-actions">
                <Button ref={keepEditingRef} variant="secondary" size="small" onClick={() => setDiscardConfirmOpen(false)}>
                  Keep editing
                </Button>
                <Button ref={discardChangesRef} variant="danger" size="small" icon={<Trash2 size={16} aria-hidden="true" />} onClick={closeImmediately}>Discard changes</Button>
              </div>
            </section>
          </div>
        ) : null}

        {deleteConfirmOpen ? (
          <div className="assessment-discard-backdrop">
            <section
              className="assessment-discard-dialog"
              role="alertdialog"
              aria-modal="true"
              aria-labelledby="assessment-delete-title"
              aria-describedby="assessment-delete-description"
              onKeyDown={(event) => {
                if (event.key !== 'Tab') return
                if (event.shiftKey && document.activeElement === cancelDeleteRef.current) {
                  event.preventDefault()
                  confirmDeleteRef.current?.focus()
                } else if (!event.shiftKey && document.activeElement === confirmDeleteRef.current) {
                  event.preventDefault()
                  cancelDeleteRef.current?.focus()
                }
              }}
            >
              <div className="assessment-discard-heading">
                <span><Trash2 size={20} /></span>
                <div>
                  <h3 id="assessment-delete-title">Confirm Deletion of Record</h3>
                  <p id="assessment-delete-description">This will permanently delete the TOSREC assessment. This action cannot be undone.</p>
                </div>
              </div>
              {deleteError ? <Notice tone="danger">{deleteError}</Notice> : null}
              <div className="assessment-discard-actions">
                <Button ref={cancelDeleteRef} variant="secondary" size="small" disabled={deleting} onClick={() => setDeleteConfirmOpen(false)}>
                  Cancel
                </Button>
                <Button ref={confirmDeleteRef} variant="danger" size="small" icon={<Trash2 size={16} aria-hidden="true" />} busy={deleting} onClick={deleteAssessment}>
                  {deleting ? 'Deleting…' : 'Delete Assessment'}
                </Button>
              </div>
            </section>
          </div>
        ) : null}
      </div>
    </dialog>
  )
}

function ReadOnlyAssessmentField({ label, value, wide = false }: { label: string; value: string; wide?: boolean }) {
  return (
    <div className={`assessment-readonly-field${wide ? ' wide' : ''}`}>
      <span>{label}</span>
      <strong>{value || 'Not recorded'}</strong>
    </div>
  )
}

function AssessmentHistoryEmpty({ text }: { text: string }) {
  return (
    <div className="student-assessment-placeholder">
      <BookOpenCheck size={24} />
      <div><strong>Assessment history</strong><span>{text}</span></div>
    </div>
  )
}

function getStudentDisplayName(student: Pick<Student, 'name' | 'obfuscatedName'>, mode: StudentDisplayMode) {
  if (mode === 'obfuscated') return student.obfuscatedName?.trim() || 'Obfuscated name unavailable'
  return student.name
}

function getStudentDisplayAsn(student: Student, mode: StudentDisplayMode) {
  if (mode === 'obfuscated') return student.obfuscatedAsn?.trim() || 'Obfuscated ASN unavailable'
  return student.asn?.trim() || 'Not recorded'
}

const assessmentPeriodOptions = [
  { value: 1, label: 'Fall' },
  { value: 2, label: 'Winter' },
  { value: 3, label: 'Spring' },
]

function getAssessmentTypeOptions(grade: string | undefined, focusArea: string): AssessmentTypeOption[] {
  let choices: string[] = []
  if (grade === 'Kindergarten') {
    if (focusArea === 'Literacy') choices = ['CTOPP', 'LeNS', 'ADLOF']
    if (focusArea === 'Numeracy') choices = ['PNSA']
  } else if (grade === 'Grade 1') {
    choices = focusArea === 'Literacy'
      ? ['CTOPP', 'LeNS', 'TOSREC', 'TOWRE']
      : ['PNSA', 'WRAT-5']
  } else if (grade === 'Grade 2') {
    if (focusArea === 'Literacy') choices = ['LeNS', 'TOSREC', 'TOWRE']
    if (focusArea === 'Numeracy') choices = ['PNSA', 'WRAT-5']
    if (focusArea === 'Foundations') choices = ['LeNS', 'TOSREC', 'TOWRE', 'PNSA', 'WRAT-5']
  } else if (grade === 'Grade 3') {
    if (focusArea === 'Literacy') choices = ['LeNS', 'TOSREC', 'TOSWRF', 'TOWRE']
    if (focusArea === 'Numeracy') choices = ['PNSA', 'WRAT-5']
    if (focusArea === 'Foundations') choices = ['LeNS', 'TOSREC', 'TOSWRF', 'TOWRE', 'PNSA', 'WRAT-5']
  } else {
    if (focusArea === 'Literacy') choices = ['TOSREC', 'TOWRE']
    if (focusArea === 'Numeracy') choices = ['PNSA', 'WRAT-5']
    if (focusArea === 'Foundations') choices = ['LeNS', 'TOSREC', 'TOSWRF', 'TOWRE', 'PNSA', 'WRAT-5']
  }

  return choices.map((value) => ({ value, enabled: value === 'TOSREC' }))
}

function getAssessmentCurriculum(assessmentType: string) {
  return assessmentType === 'WRAT-5' || assessmentType === 'PNSA'
    ? 'Mathematics'
    : 'English Language Arts and Literature'
}

function getPeriodValue(label: string | undefined) {
  return assessmentPeriodOptions.find((option) => option.label === label)?.value
}

function getAssessmentPeriodForDate(value: string) {
  return assessmentPeriodForDate(value)
}

function toDateInputValue(value: string | undefined) {
  return value?.slice(0, 10) ?? ''
}

function calculateChronologicalAge(dateOfBirth: string | undefined, assessmentDate: string) {
  if (!dateOfBirth || !assessmentDate) return ''
  const [birthYear, birthMonth, birthDay] = dateOfBirth.slice(0, 10).split('-').map(Number)
  const [assessmentYear, assessmentMonth, assessmentDay] = assessmentDate.split('-').map(Number)
  if (!birthYear || !birthMonth || !birthDay || !assessmentYear || !assessmentMonth || !assessmentDay) return ''
  const birthValue = birthYear * 10_000 + birthMonth * 100 + birthDay
  const assessmentValue = assessmentYear * 10_000 + assessmentMonth * 100 + assessmentDay
  if (assessmentValue < birthValue) return ''

  const birthdayHasPassed = birthMonth < assessmentMonth
    || (birthMonth === assessmentMonth && birthDay <= assessmentDay)
  const years = assessmentYear - birthYear - (birthdayHasPassed ? 0 : 1)
  const monthDifference = assessmentMonth - birthMonth - (birthDay > assessmentDay ? 1 : 0)
  const months = ((monthDifference % 12) + 12) % 12
  return `${years}-${months}`
}

function unique(values: string[]) {
  return [...new Set(values)]
}

function uniqueBy<T>(values: T[], getKey: (value: T) => string) {
  const seen = new Set<string>()
  return values.filter((value) => {
    const key = getKey(value)
    if (seen.has(key)) return false
    seen.add(key)
    return true
  })
}

function compareSections(left: TeacherSection, right: TeacherSection) {
  return left.sortOrder - right.sortOrder || left.courseName.localeCompare(right.courseName)
}

function getSectionGroupCapabilities(sectionGroup: string) {
  return {
    assessments: assessmentHistoryFocus(sectionGroup) !== null,
    plans: sectionGroup === 'Foundations' || sectionGroup === 'Homeroom',
  }
}

function sameSchoolYear(left?: string, right?: string) {
  const normalize = (value?: string) => value?.replace(/\D/g, '') ?? ''
  const normalizedLeft = normalize(left)
  const normalizedRight = normalize(right)
  return normalizedLeft.length > 0 && normalizedLeft === normalizedRight
}

function formatDate(value?: string) {
  if (!value) return 'Not recorded'
  return new Intl.DateTimeFormat('en-CA', { year: 'numeric', month: 'short', day: '2-digit' }).format(new Date(value))
}

function getStudentPlanStatusLabel(statusCode?: number, status?: string) {
  const formattedStatus = status?.trim()
  if (formattedStatus) return formattedStatus

  switch (statusCode) {
    case 1: return 'Draft'
    case 102370001: return 'Principal Review'
    case 102370002: return 'Awaiting Signatures'
    case 102370003: return 'Signed'
    case 2: return 'Archived'
    default: return 'Not recorded'
  }
}

function getStudentPlanStatusClass(statusCode?: number, status?: string) {
  switch (getStudentPlanStatusLabel(statusCode, status).toLowerCase()) {
    case 'principal review': return 'is-principal-review'
    case 'awaiting signatures': return 'is-awaiting-signatures'
    case 'signed': return 'is-signed'
    case 'archived': return 'is-archived'
    default: return 'is-draft'
  }
}
