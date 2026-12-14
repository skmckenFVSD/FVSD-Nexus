import { useEffect, useId, useMemo, useRef, useState } from 'react'
import type { DragEvent, FormEvent, ReactNode } from 'react'
import {
  Accessibility,
  ArrowLeft,
  BookOpen,
  ChartNoAxesCombined,
  Check,
  ChevronDown,
  ChevronUp,
  CircleAlert,
  Download,
  Eye,
  FileCheck2,
  FileText,
  Files,
  FilePlus2,
  FileSearch,
  FileX2,
  GripVertical,
  ImageIcon,
  LockKeyhole,
  ListChecks,
  PanelsTopLeft,
  Paperclip,
  PencilLine,
  Plus,
  Printer,
  RefreshCw,
  Save,
  Signature,
  Star,
  StickyNoteCheck,
  StickyNoteOff,
  Target,
  Trash2,
  UserRound,
  Upload,
  X,
} from 'lucide-react'
import type { IppPreviewContext } from './IppPreview'
import { Button, Notice } from './components/ui'
import { StudentPlanDocumentUpload } from './StudentPlanDocumentUpload'
import { filterPlanDocuments, planDocumentCategories, planDocumentKindLabel } from './planDocumentCategories'
import type { PlanDocumentFilter } from './planDocumentCategories'
import { StudentPlanComposer } from './StudentPlanComposer'
import { StudentPlanGoals } from './StudentPlanGoals'
import { StudentPlanBehaviourPlans } from './StudentPlanBehaviourPlans'
import { StudentPlanReflectionTransition } from './StudentPlanReflectionTransition'
import { StudentPlanExternalTeamMembers } from './StudentPlanExternalTeamMembers'
import { StudentPlanSignatureRequest } from './StudentPlanSignatureRequest'
import { StudentPlanStrengths } from './StudentPlanStrengths'
import { groupPlanModules } from './planModuleGroups'
import './StudentPlanCoding.css'
import { AssessmentEntryModal } from './AssessmentWorkspace'
import './StudentPlanScreeners.css'
import './StudentPlanOralReadingFluency.css'
import './StudentPlanWordStudy.css'
import './StudentPlanWritingSnapshots.css'
import { WritingReview } from './GoalWritingReview'
import { buildWritingSnapshotPrompt } from './writingSnapshotCopilotPrompt'
import './StudentPlanTeacherComments.css'
import './StudentPlanInterventions.css'

type StudentPlanHistoryRecord = {
  id: string
  name: string
  schoolYear: string
}

type StudentPlanModule = {
  id: string
  name: string
  group: string
  moduleGrouping?: string | null
  moduleGroupingOrder?: number | null
  canHaveGoals?: boolean
  canBeInline?: boolean
  compiledPageBreak?: boolean
  sortOrderKey?: string | null
  description: string
  frontFacingDescription: string
  sortOrder: number
  selected: boolean
  available: boolean
  locksWhenSelected: boolean
  locked: boolean
  canRemove: boolean
  stateReason?: string | null
}

type StudentPlanDetails = {
  schoolYear: string
  gradeAtPlan?: string | null
  schoolAtPlan?: string | null
  courseName?: string | null
  teacherAtPlan?: string | null
  principalAtPlan?: string | null
  parentOrGuardianName?: string | null
  parentOrGuardianEmail?: string | null
  parentalGuardianConsent?: boolean | null
  behaviourSupportPlanInPlace?: boolean | null
  fallAttendance?: number | null
  winterAttendance?: number | null
  springAttendance?: number | null
  modifiedOn?: string | null
}

type StudentPlanModulesResponse = {
  planId: string
  eTag: string
  details: StudentPlanDetails
  modules: StudentPlanModule[]
}

type StudentPlanConsentSupportCommand = {
  parentalGuardianConsent: boolean
  behaviourSupportPlanInPlace: boolean
}

type StudentPlanAttendanceCommand = {
  fallAttendance: number | null
  winterAttendance: number | null
  springAttendance: number | null
}

type StudentPlanSignatureRecord = {
  id: string
  name: string
  recipientType: number
  recipientTypeLabel: string
  signatoryRole: number
  signatoryRoleLabel: string
  signatoryName: string
  signatoryEmail: string
  signatoryOrder: number
  signatoryAddedOrder: number
  designatedInPersonAccount: boolean
  allowComments: boolean
  dateRequested?: string | null
  dateSigned?: string | null
  stateCode: number
  stateLabel: string
  statusCode: number
  statusLabel: string
  eTag?: string | null
}

type StudentPlanSignaturesResponse = {
  planId: string
  schoolYear: string
  signatures: StudentPlanSignatureRecord[]
  warnings?: string[] | null
  canSendForSignature: boolean
  signatureReadinessIssues: string[]
  envelope?: {
    signatureRequestDate: string | null
    signatureCompletedDate: string | null
    hasActiveEnvelope: boolean
    hasIncompleteEnvelope: boolean
    canCheckStatus: boolean
    runVersion: string | null
  } | null
}

type StudentPlanEnvelopeStatusResponse = { status: string; checkedAt: string; runVersion: string; signatures?: StudentPlanSignaturesResponse }

type StudentPlanSignatureChoiceOption = {
  value: number
  label: string
}

type StudentPlanSignatureOptionsResponse = {
  recipientTypes: StudentPlanSignatureChoiceOption[]
  signatoryRoles: StudentPlanSignatureChoiceOption[]
}

type StudentPlanSignatureCommand = {
  recipientType: number
  signatoryRole: number
  signatoryName: string
  signatoryEmail: string
  signatoryOrder: number
  allowComments: boolean
  designatedInPersonAccount: boolean
}

type StudentPlanSignaturePrefill = Pick<StudentPlanSignatureCommand, 'signatoryName' | 'signatoryEmail'>
  & Partial<Pick<StudentPlanSignatureCommand, 'signatoryRole' | 'signatoryOrder'>>

type StudentPlanScreenerResult = {
  assessmentType: string
  period: string
  periodSortOrder: number
  assessmentDate?: string | null
  rawScore?: number | null
  standardScore?: number | null
  descriptiveTerm?: string | null
  descriptiveTermFill?: string | null
  descriptiveTermFont?: string | null
  exempt: boolean
  exemptReason?: string | null
}

type StudentPlanScreenersResponse = {
  planId: string
  schoolYear: string
  results: StudentPlanScreenerResult[]
  availableAssessments?: string[]
  assessmentEntry?: {
    currentSchoolYear: string
    canAddTosrec: boolean
    unavailableReason: string | null
    studentDateOfBirth: string | null
    studentGrade: string | null
    sectionGroup: string
    schoolName: string
    courseNumber: string
    courseName: string
    teacherName: string
  }
}

type StudentPlanOralReadingFluencyResult = {
  id: string
  assessmentDate?: string | null
  levelOfReading: number | null
  levelOfReadingLabel: string
  wordsPerMinute: number | null
  eTag?: string | null
}

type StudentPlanOralReadingFluencyResponse = {
  planId: string
  schoolYear: string
  results: StudentPlanOralReadingFluencyResult[]
}

type StudentPlanOralReadingFluencyOption = {
  value: number
  label: string
}

type StudentPlanOralReadingFluencyOptionsResponse = {
  levelsOfReading: StudentPlanOralReadingFluencyOption[]
}

type StudentPlanOralReadingFluencyCommand = {
  assessmentDate: string
  levelOfReading: number
  wordsPerMinute: number
}

type StudentPlanWordStudyRecord = {
  id: string
  name: string
  termStartDate?: string | null
  termEndDate?: string | null
  startingLevelId: string
  startingLevelName: string
  startingStageReference?: string | null
  startingExpectedGrade?: string | null
  finishingLevelId?: string | null
  finishingLevelName?: string | null
  finishingStageReference?: string | null
  finishingExpectedGrade?: string | null
  eTag?: string | null
}

type StudentPlanWordStudyResponse = {
  planId: string
  schoolYear: string
  records: StudentPlanWordStudyRecord[]
}

type StudentPlanWordStudyStageOption = {
  id: string
  name: string
  section?: string | null
  expectedGrade?: string | null
  sortOrder: number
  display: string
}

type StudentPlanWordStudyOptionsResponse = {
  stages: StudentPlanWordStudyStageOption[]
}

type StudentPlanWordStudyCommand = {
  termStartDate: string
  startingLevelId: string
  termEndDate: string | null
  finishingLevelId: string | null
}

type StudentPlanEmpowerLevelOption = {
  id: string
  name: string
  description: string
  fillHex: string
  fontHex: string
  sortOrder: number
}

type StudentPlanEmpowerGoal = {
  goalId: string
  name: string
  alias: string
  description: string
  foundationLevel: string
  division: string
  subsection?: string | null
  sortOrder: number
  progressId?: string | null
  initialLevelId?: string | null
  initialLevelName?: string | null
  initialLevelFillHex?: string | null
  initialLevelFontHex?: string | null
  initialDate?: string | null
  currentLevelId?: string | null
  currentLevelName?: string | null
  currentLevelFillHex?: string | null
  currentLevelFontHex?: string | null
  currentDate?: string | null
  eTag?: string | null
}

type StudentPlanEmpowerResponse = {
  planId: string
  schoolYear: string
  sectionName: string
  sectionDescription: string
  levels: StudentPlanEmpowerLevelOption[]
  goals: StudentPlanEmpowerGoal[]
}

type StudentPlanEmpowerProgressCommand = {
  levelId: string
  dateAchieved: string
}

type StudentPlanMathematicsLevelOption = StudentPlanEmpowerLevelOption

type StudentPlanMathematicsGoal = {
  goalId: string
  name: string
  alias: string
  description: string
  outcome: string
  grade: string
  columnTitle: string
  sortOrder: number
  progressId?: string | null
  initialLevelId?: string | null
  initialLevelName?: string | null
  initialLevelFillHex?: string | null
  initialLevelFontHex?: string | null
  initialDate?: string | null
  currentLevelId?: string | null
  currentLevelName?: string | null
  currentLevelFillHex?: string | null
  currentLevelFontHex?: string | null
  currentDate?: string | null
  eTag?: string | null
}

type StudentPlanMathematicsResponse = {
  planId: string
  schoolYear: string
  sectionName: string
  sectionDescription: string
  levels: StudentPlanMathematicsLevelOption[]
  goals: StudentPlanMathematicsGoal[]
}

type StudentPlanMathematicsProgressCommand = StudentPlanEmpowerProgressCommand

type StudentPlanFmcsLevelOption = StudentPlanEmpowerLevelOption

type StudentPlanFmcsGoal = {
  goalId: string
  name: string
  alias: string
  description: string
  outcome: string
  columnTitle: string
  sortOrder: number
  progressId?: string | null
  initialLevelId?: string | null
  initialLevelName?: string | null
  initialLevelFillHex?: string | null
  initialLevelFontHex?: string | null
  initialDate?: string | null
  currentLevelId?: string | null
  currentLevelName?: string | null
  currentLevelFillHex?: string | null
  currentLevelFontHex?: string | null
  currentDate?: string | null
  eTag?: string | null
}

type StudentPlanFmcsResponse = {
  planId: string
  schoolYear: string
  sectionName: string
  sectionDescription: string
  levels: StudentPlanFmcsLevelOption[]
  goals: StudentPlanFmcsGoal[]
}

type StudentPlanFmcsProgressCommand = StudentPlanEmpowerProgressCommand

type StudentPlanWritingSnapshotRecord = {
  id: string
  subject: string
  description: string
  includeInExport: boolean
  commentDate?: string | null
  addedBy: string
  createdOn?: string | null
  hasWritingSampleFile: boolean
  writingSampleFileName?: string | null
  hasWritingSampleImage: boolean
  eTag?: string | null
}

type StudentPlanWritingSnapshotsResponse = {
  planId: string
  schoolYear: string
  snapshots: StudentPlanWritingSnapshotRecord[]
}

type StudentPlanWritingSnapshotCommand = {
  commentDate: string
  evidenceOfDevelopment: string
  includeInExport: boolean
  writingSampleFile: File | null
  writingSampleImage: File | null
}

type StudentPlanTeacherCommentRecord = {
  id: string
  sectionId: string | null
  sectionName: string
  commentsAndNextSteps: string
  additionalObservations?: string | null
  includeInExport: boolean
  commentDate?: string | null
  addedBy: string
  createdOn?: string | null
  eTag?: string | null
}

type StudentPlanTeacherCommentsResponse = {
  planId: string
  schoolYear: string
  comments: StudentPlanTeacherCommentRecord[]
}

type StudentPlanTeacherCommentCommand = {
  sectionId: string | null
  commentDate: string
  commentsAndNextSteps: string
  additionalObservations: string | null
  includeInExport: boolean
}

type StudentPlanIntervention = {
  id: string
  interventionTypeId?: string | null
  interventionType: string
  interventionist?: string | null
  teacher?: string | null
  school?: string | null
  grade?: string | null
  curriculum?: string | null
  courseNumber?: string | null
  courseName?: string | null
  dateStarted?: string | null
  dateWithdrawn?: string | null
  withdrawnReason?: string | null
  additionalInformation?: string | null
  eTag?: string | null
}

type StudentPlanInterventionsResponse = {
  planId: string
  schoolYear: string
  interventions: StudentPlanIntervention[]
}

type StudentPlanInterventionTypeOption = {
  id: string
  name: string
  alias: string
  curriculum?: string | null
}

type StudentPlanInterventionistOption = {
  name: string
  role: string
  display: string
}

type StudentPlanInterventionSectionOption = {
  teacherSectionId: string
  curriculum: string
  sectionGroup: string
  courseNumber: string
  courseName: string
  teacherName: string
}

type StudentPlanInterventionOptionsResponse = {
  planSectionGroup: string
  requiresSourceSection: boolean
  curricula: string[]
  studentSections: StudentPlanInterventionSectionOption[]
  interventionTypes: StudentPlanInterventionTypeOption[]
  interventionists: StudentPlanInterventionistOption[]
}

type StudentPlanInterventionCommand = {
  interventionTypeId: string
  dateStarted: string
  interventionist: string | null
  dateWithdrawn: string | null
  withdrawnReason: number | null
  additionalInformation: string | null
  sourceTeacherSectionId: string | null
}

type StudentPlanCodingCategoryOption = {
  id: string
  code: string
  name: string
}

type StudentPlanCodingConditionOption = {
  id: string
  categoryId?: string | null
  categoryName: string
  name: string
  details?: string | null
}

type StudentPlanCodingGroup = {
  key: string
  title: string
  categoryId?: string | null
  categoryName?: string | null
  conditions: string[]
  observations?: string | null
}

type StudentPlanAccommodationOption = { id: string; name: string; category: string }

type StudentPlanCodingResponse = {
  planId: string
  eTag: string
  primary: StudentPlanCodingGroup
  additionalGroups: StudentPlanCodingGroup[]
  categories: StudentPlanCodingCategoryOption[]
  conditionOptions: StudentPlanCodingConditionOption[]
  accommodations: string[]
  accommodationOptions: StudentPlanAccommodationOption[]
}

type StudentPlanCodingGroupCommand = {
  categoryId: string | null
  conditions: string[]
  observations: string | null
}

type StudentPlanCodingCommand = {
  primaryConditions: string[]
  additionalOne: StudentPlanCodingGroupCommand
  additionalTwo: StudentPlanCodingGroupCommand
  additionalThree: StudentPlanCodingGroupCommand
  additionalFour: StudentPlanCodingGroupCommand
  accommodations: string[]
}

type StudentPlanDocument = {
  id: string
  title: string
  description?: string | null
  fileName: string
  mimeType: string
  fileSize?: number | null
  modifiedOn?: string | null
  documentKind?: string | null
}

type ProblemDetails = {
  title?: string
  detail?: string
}

async function readError(response: Response) {
  try {
    const problem = await response.json() as ProblemDetails
    return problem.title ?? problem.detail ?? `Request failed (${response.status}).`
  } catch {
    return `Request failed (${response.status}).`
  }
}

function normalizePlanDescription(value: string) {
  return value.replaceAll('Individual Program Plan', 'Individual Education Plan')
}

const sectionNoteModuleNames = new Set([
  'Screener Results',
  'Intervention Focus',
  'Empower Reading',
  'SHES Foundations',
  'Mathematics',
])

function formatAttendance(value?: number | null) {
  if (value === null || value === undefined) return '—'
  return `${new Intl.NumberFormat('en-CA', { maximumFractionDigits: 2 }).format(value)}%`
}

function formatPlanDate(value?: string | null) {
  if (!value) return '—'
  // Date-only Dataverse values represent a calendar day, not UTC midnight.
  const date = new Date(/^\d{4}-\d{2}-\d{2}$/.test(value) ? `${value}T12:00:00` : value)
  if (Number.isNaN(date.getTime())) return '—'
  return new Intl.DateTimeFormat('en-CA', {
    month: 'long',
    day: '2-digit',
    year: 'numeric',
  }).format(date)
}

function toPlanDateInput(value?: string | null) {
  if (!value) return ''
  const match = value.match(/^\d{4}-\d{2}-\d{2}/)
  return match?.[0] ?? ''
}

function plainTextFromHtml(value?: string | null) {
  if (!value) return ''
  const parsed = new DOMParser().parseFromString(value, 'text/html')
  return (parsed.body.textContent ?? '').replaceAll('\u00a0', ' ').trim()
}

export function IppWorkspace({ context, onBackToClassAssignment, backLabel = 'Class Assignment' }: {
  context: IppPreviewContext
  onBackToClassAssignment: () => void
  backLabel?: string
}) {
  const [planId, setPlanId] = useState(context.planId)
  const [moduleState, setModuleState] = useState<StudentPlanModulesResponse | null>(null)
  const moduleScope = `${context.teacherSectionId}:${context.studentId}:${planId}`
  const moduleScopeRef = useRef(moduleScope)
  moduleScopeRef.current = moduleScope
  const moduleRequestRef = useRef(0)
  const [activeModuleId, setActiveModuleId] = useState<string | null>(null)
  const [manageOpen, setManageOpen] = useState(false)
  const moduleManagerId = useId()
  const moduleGroupNavigationId = useId()
  const documentRailId = useId()
  const [showDescriptions, setShowDescriptions] = useState(false)
  const [loading, setLoading] = useState(Boolean(context.planId))
  const [creating, setCreating] = useState(false)
  const [changingModuleId, setChangingModuleId] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [screeners, setScreeners] = useState<StudentPlanScreenersResponse | null>(null)
  const [screenersLoading, setScreenersLoading] = useState(false)
  const [screenersError, setScreenersError] = useState<string | null>(null)
  const [screenersRefreshKey, setScreenersRefreshKey] = useState(0)
  const [oralReadingFluency, setOralReadingFluency] = useState<StudentPlanOralReadingFluencyResponse | null>(null)
  const [oralReadingFluencyLoading, setOralReadingFluencyLoading] = useState(false)
  const [oralReadingFluencyError, setOralReadingFluencyError] = useState<string | null>(null)
  const [oralReadingFluencyOptions, setOralReadingFluencyOptions] = useState<StudentPlanOralReadingFluencyOptionsResponse | null>(null)
  const [oralReadingFluencyOptionsLoading, setOralReadingFluencyOptionsLoading] = useState(false)
  const [oralReadingFluencyOptionsError, setOralReadingFluencyOptionsError] = useState<string | null>(null)
  const [oralReadingFluencyDialogOpen, setOralReadingFluencyDialogOpen] = useState(false)
  const [editingOralReadingFluency, setEditingOralReadingFluency] = useState<StudentPlanOralReadingFluencyResult | null>(null)
  const [wordStudy, setWordStudy] = useState<StudentPlanWordStudyResponse | null>(null)
  const [wordStudyLoading, setWordStudyLoading] = useState(false)
  const [wordStudyError, setWordStudyError] = useState<string | null>(null)
  const [wordStudyOptions, setWordStudyOptions] = useState<StudentPlanWordStudyOptionsResponse | null>(null)
  const [wordStudyOptionsLoading, setWordStudyOptionsLoading] = useState(false)
  const [wordStudyOptionsError, setWordStudyOptionsError] = useState<string | null>(null)
  const [wordStudyDialogOpen, setWordStudyDialogOpen] = useState(false)
  const [editingWordStudy, setEditingWordStudy] = useState<StudentPlanWordStudyRecord | null>(null)
  const [empowerReading, setEmpowerReading] = useState<StudentPlanEmpowerResponse | null>(null)
  const [empowerReadingLoading, setEmpowerReadingLoading] = useState(false)
  const [empowerReadingError, setEmpowerReadingError] = useState<string | null>(null)
  const [savingEmpowerGoalId, setSavingEmpowerGoalId] = useState<string | null>(null)
  const [mathematics, setMathematics] = useState<StudentPlanMathematicsResponse | null>(null)
  const [mathematicsLoading, setMathematicsLoading] = useState(false)
  const [mathematicsError, setMathematicsError] = useState<string | null>(null)
  const [savingMathematicsGoalId, setSavingMathematicsGoalId] = useState<string | null>(null)
  const [fmcsFoundations, setFmcsFoundations] = useState<StudentPlanFmcsResponse | null>(null)
  const [fmcsFoundationsLoading, setFmcsFoundationsLoading] = useState(false)
  const [fmcsFoundationsError, setFmcsFoundationsError] = useState<string | null>(null)
  const [savingFmcsGoalId, setSavingFmcsGoalId] = useState<string | null>(null)
  const [initializingFmcsOutcome, setInitializingFmcsOutcome] = useState(false)
  const [writingSnapshots, setWritingSnapshots] = useState<StudentPlanWritingSnapshotsResponse | null>(null)
  const [writingSnapshotsLoading, setWritingSnapshotsLoading] = useState(false)
  const [writingSnapshotsError, setWritingSnapshotsError] = useState<string | null>(null)
  const [writingSnapshotDialogOpen, setWritingSnapshotDialogOpen] = useState(false)
  const [editingWritingSnapshot, setEditingWritingSnapshot] = useState<StudentPlanWritingSnapshotRecord | null>(null)
  const [teacherComments, setTeacherComments] = useState<StudentPlanTeacherCommentsResponse | null>(null)
  const [teacherCommentsLoading, setTeacherCommentsLoading] = useState(false)
  const [teacherCommentsError, setTeacherCommentsError] = useState<string | null>(null)
  const [teacherCommentDialogOpen, setTeacherCommentDialogOpen] = useState(false)
  const [editingTeacherComment, setEditingTeacherComment] = useState<StudentPlanTeacherCommentRecord | null>(null)
  const [interventions, setInterventions] = useState<StudentPlanInterventionsResponse | null>(null)
  const [interventionsLoading, setInterventionsLoading] = useState(false)
  const [interventionsError, setInterventionsError] = useState<string | null>(null)
  const [interventionOptions, setInterventionOptions] = useState<StudentPlanInterventionOptionsResponse | null>(null)
  const [interventionOptionsLoading, setInterventionOptionsLoading] = useState(false)
  const [interventionOptionsError, setInterventionOptionsError] = useState<string | null>(null)
  const [interventionDialogOpen, setInterventionDialogOpen] = useState(false)
  const [editingIntervention, setEditingIntervention] = useState<StudentPlanIntervention | null>(null)
  const [coding, setCoding] = useState<StudentPlanCodingResponse | null>(null)
  const [codingLoading, setCodingLoading] = useState(false)
  const [codingError, setCodingError] = useState<string | null>(null)
  const [codingDialogOpen, setCodingDialogOpen] = useState(false)
  const [consentSupportDialogOpen, setConsentSupportDialogOpen] = useState(false)
  const [attendanceDialogOpen, setAttendanceDialogOpen] = useState(false)
  const [signatures, setSignatures] = useState<StudentPlanSignaturesResponse | null>(null)
  const [signaturesLoading, setSignaturesLoading] = useState(false)
  const [signatureManagerOpen, setSignatureManagerOpen] = useState(false)
  const manageSignaturesButtonRef = useRef<HTMLButtonElement>(null)
  const [signaturesError, setSignaturesError] = useState<string | null>(null)
  const [signatureOptions, setSignatureOptions] = useState<StudentPlanSignatureOptionsResponse | null>(null)
  const [signatureOptionsLoading, setSignatureOptionsLoading] = useState(false)
  const [signatureOptionsError, setSignatureOptionsError] = useState<string | null>(null)
  const [signatureDialogOpen, setSignatureDialogOpen] = useState(false)
  const [editingSignature, setEditingSignature] = useState<StudentPlanSignatureRecord | null>(null)
  const [signaturePrefill, setSignaturePrefill] = useState<StudentPlanSignaturePrefill | null>(null)
  const [excludedExportModuleIds, setExcludedExportModuleIds] = useState<Set<string>>(() => new Set())
  const [notesAfterSectionModuleIds, setNotesAfterSectionModuleIds] = useState<Set<string>>(() => new Set())
  const [documentRail, setDocumentRail] = useState<'exports' | null>(null)
  const [composeOpen, setComposeOpen] = useState(false)
  const composeDialogId = useId()
  const documentsOpen = documentRail !== null
  const [documents, setDocuments] = useState<StudentPlanDocument[]>([])
  const documentPlanScope = useRef(planId)
  documentPlanScope.current = planId
  const [documentsLoading, setDocumentsLoading] = useState(false)
  const [documentsError, setDocumentsError] = useState<string | null>(null)
  const [selectedDocumentId, setSelectedDocumentId] = useState<string | null>(null)
  const [signatureReviewDocumentId, setSignatureReviewDocumentId] = useState<string | null>(null)

  const loadModules = async (id: string, signal?: AbortSignal) => {
    const scope = moduleScope
    const request = ++moduleRequestRef.current
    const isCurrent = () => scope === moduleScopeRef.current && request === moduleRequestRef.current && !signal?.aborted
    setLoading(true)
    setError(null)
    try {
      const response = await fetch(
        `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${id}/modules`,
        { credentials: 'include', cache: 'no-store', signal },
      )
      if (!response.ok) throw new Error(await readError(response))
      const next = await response.json() as StudentPlanModulesResponse
      if (!isCurrent()) return false
      setModuleState(next)
      setActiveModuleId((current) => next.modules.some((module) => module.selected && module.id === current)
        ? current
        : next.modules.find((module) => module.selected)?.id ?? null)
      return true
    } catch (requestError) {
      if (!isCurrent()) return false
      if (requestError instanceof DOMException && requestError.name === 'AbortError') return false
      setError(requestError instanceof Error ? requestError.message : 'The plan modules could not be loaded.')
      return false
    } finally {
      if (isCurrent()) setLoading(false)
    }
  }

  useEffect(() => {
    setPlanId(context.planId)
    setModuleState(null)
    setActiveModuleId(null)
    setSignatureManagerOpen(false)
    setManageOpen(false)
    setError(null)
    setNotice(null)
    setScreeners(null)
    setScreenersError(null)
    setOralReadingFluency(null)
    setOralReadingFluencyError(null)
    setOralReadingFluencyOptions(null)
    setOralReadingFluencyOptionsError(null)
    setOralReadingFluencyDialogOpen(false)
    setEditingOralReadingFluency(null)
    setWordStudy(null)
    setWordStudyError(null)
    setWordStudyOptions(null)
    setWordStudyOptionsError(null)
    setWordStudyDialogOpen(false)
    setEditingWordStudy(null)
    setEmpowerReading(null)
    setEmpowerReadingError(null)
    setSavingEmpowerGoalId(null)
    setMathematics(null)
    setMathematicsError(null)
    setSavingMathematicsGoalId(null)
    setFmcsFoundations(null)
    setFmcsFoundationsError(null)
    setSavingFmcsGoalId(null)
    setInitializingFmcsOutcome(false)
    setWritingSnapshots(null)
    setWritingSnapshotsError(null)
    setWritingSnapshotDialogOpen(false)
    setEditingWritingSnapshot(null)
    setTeacherComments(null)
    setTeacherCommentsError(null)
    setTeacherCommentDialogOpen(false)
    setEditingTeacherComment(null)
    setInterventions(null)
    setInterventionsError(null)
    setInterventionOptions(null)
    setInterventionOptionsError(null)
    setInterventionDialogOpen(false)
    setEditingIntervention(null)
    setCoding(null)
    setCodingError(null)
    setCodingDialogOpen(false)
    setAttendanceDialogOpen(false)
    setConsentSupportDialogOpen(false)
    setSignatures(null)
    setSignatureReviewDocumentId(null)
    setSignaturesError(null)
    setSignatureOptions(null)
    setSignatureOptionsError(null)
    setSignatureDialogOpen(false)
    setEditingSignature(null)
    setSignaturePrefill(null)
    setExcludedExportModuleIds(new Set())
    setNotesAfterSectionModuleIds(new Set())
    setDocumentRail(null)
    setComposeOpen(false)
    setDocuments([])
    setDocumentsError(null)
    setSelectedDocumentId(null)
  }, [context.planId, context.studentId, context.teacherSectionId])

  useEffect(() => {
    if (!planId) {
      setLoading(false)
      return
    }
    const controller = new AbortController()
    void loadModules(planId, controller.signal)
    return () => controller.abort()
  }, [planId, context.studentId, context.teacherSectionId])

  const selectedModules = useMemo(
    () => moduleState?.modules.filter((module) => module.selected) ?? [],
    [moduleState],
  )
  const navigationModules = selectedModules.filter((module) => module.name !== 'Signatures')
  const activeModule = navigationModules.find((module) => module.id === activeModuleId) ?? navigationModules[0]
  const navigationGroups = groupPlanModules(navigationModules)
  const activeNavigationGroup = navigationGroups.find(group => group.modules.some(module => module.id === activeModule?.id)) ?? navigationGroups[0]
  const studentDetailsModule = selectedModules.find(module => module.name === 'Student Details')
  const signaturesModule = selectedModules.find(module => module.name === 'Signatures')
  const isOpeningSection = activeModule?.name === 'Student Details' || activeModule?.name === 'Signatures'
  const signatureManagerVisible = signatureManagerOpen && isOpeningSection
  useEffect(() => {
    if (!isOpeningSection) setSignatureManagerOpen(false)
  }, [isOpeningSection])
  const activeModuleDescription = activeModule?.name === 'Reflection and Transition'
    && normalizePlanDescription(activeModule.frontFacingDescription || activeModule.description).trim() === activeModule.name ? '' : activeModule
    ? normalizePlanDescription(activeModule.frontFacingDescription || activeModule.description)
    : ''
  const teacherCommentSectionOptions = selectedModules.filter((module) => !new Set([
    'Student Details',
    'Student Conditions and Coding',
    'Writing Snapshot',
    'Teacher Comment and Next Steps',
    'Signatures',
  ]).has(module.name))

  useEffect(() => {
    if (!planId || activeModule?.name !== 'Screener Results') return
    const controller = new AbortController()
    setScreenersLoading(true)
    setScreenersError(null)
    void fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/screeners`,
      { credentials: 'include', signal: controller.signal },
    ).then(async (response) => {
      if (!response.ok) throw new Error(await readError(response))
      setScreeners(await response.json() as StudentPlanScreenersResponse)
    }).catch((requestError) => {
      if (requestError instanceof DOMException && requestError.name === 'AbortError') return
      setScreenersError(requestError instanceof Error ? requestError.message : 'Screener results could not be loaded.')
    }).finally(() => { if (!controller.signal.aborted) setScreenersLoading(false) })
    return () => controller.abort()
  }, [activeModule?.name, context.studentId, context.teacherSectionId, planId, screenersRefreshKey])

  useEffect(() => {
    if (!planId || activeModule?.name !== 'Oral Reading Fluency (ORF)' || oralReadingFluency?.planId === planId) return
    const controller = new AbortController()
    setOralReadingFluencyLoading(true)
    setOralReadingFluencyError(null)
    void fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/oral-reading-fluency`,
      { credentials: 'include', signal: controller.signal },
    ).then(async (response) => {
      if (!response.ok) throw new Error(await readError(response))
      setOralReadingFluency(await response.json() as StudentPlanOralReadingFluencyResponse)
    }).catch((requestError) => {
      if (requestError instanceof DOMException && requestError.name === 'AbortError') return
      setOralReadingFluencyError(requestError instanceof Error
        ? requestError.message
        : 'Oral reading fluency results could not be loaded.')
    }).finally(() => setOralReadingFluencyLoading(false))
    return () => controller.abort()
  }, [activeModule?.name, context.studentId, context.teacherSectionId, oralReadingFluency?.planId, planId])

  useEffect(() => {
    if (!planId || activeModule?.name !== 'Word Study' || wordStudy?.planId === planId) return
    const controller = new AbortController()
    setWordStudyLoading(true)
    setWordStudyError(null)
    void fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/word-study`,
      { credentials: 'include', signal: controller.signal },
    ).then(async (response) => {
      if (!response.ok) throw new Error(await readError(response))
      setWordStudy(await response.json() as StudentPlanWordStudyResponse)
    }).catch((requestError) => {
      if (requestError instanceof DOMException && requestError.name === 'AbortError') return
      setWordStudyError(requestError instanceof Error ? requestError.message : 'Word Study records could not be loaded.')
    }).finally(() => setWordStudyLoading(false))
    return () => controller.abort()
  }, [activeModule?.name, context.studentId, context.teacherSectionId, planId, wordStudy?.planId])

  useEffect(() => {
    if (!planId || activeModule?.name !== 'Empower Reading' || empowerReading?.planId === planId) return
    const controller = new AbortController()
    setEmpowerReadingLoading(true)
    setEmpowerReadingError(null)
    void fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/empower-reading`,
      { credentials: 'include', signal: controller.signal },
    ).then(async (response) => {
      if (!response.ok) throw new Error(await readError(response))
      setEmpowerReading(await response.json() as StudentPlanEmpowerResponse)
    }).catch((requestError) => {
      if (requestError instanceof DOMException && requestError.name === 'AbortError') return
      setEmpowerReadingError(requestError instanceof Error
        ? requestError.message
        : 'Empower Reading goals could not be loaded.')
    }).finally(() => setEmpowerReadingLoading(false))
    return () => controller.abort()
  }, [activeModule?.name, context.studentId, context.teacherSectionId, empowerReading?.planId, planId])

  useEffect(() => {
    if (!planId || activeModule?.name !== 'Mathematics' || mathematics?.planId === planId) return
    const controller = new AbortController()
    setMathematicsLoading(true)
    setMathematicsError(null)
    void fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/mathematics`,
      { credentials: 'include', signal: controller.signal },
    ).then(async (response) => {
      if (!response.ok) throw new Error(await readError(response))
      setMathematics(await response.json() as StudentPlanMathematicsResponse)
    }).catch((requestError) => {
      if (requestError instanceof DOMException && requestError.name === 'AbortError') return
      setMathematicsError(requestError instanceof Error
        ? requestError.message
        : 'Mathematics goals could not be loaded.')
    }).finally(() => setMathematicsLoading(false))
    return () => controller.abort()
  }, [activeModule?.name, context.studentId, context.teacherSectionId, mathematics?.planId, planId])

  useEffect(() => {
    if (!planId || activeModule?.name !== 'FMCS Foundations' || fmcsFoundations?.planId === planId) return
    const controller = new AbortController()
    setFmcsFoundationsLoading(true)
    setFmcsFoundationsError(null)
    void fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/fmcs-foundations`,
      { credentials: 'include', signal: controller.signal },
    ).then(async (response) => {
      if (!response.ok) throw new Error(await readError(response))
      setFmcsFoundations(await response.json() as StudentPlanFmcsResponse)
    }).catch((requestError) => {
      if (requestError instanceof DOMException && requestError.name === 'AbortError') return
      setFmcsFoundationsError(requestError instanceof Error
        ? requestError.message
        : 'FMCS Foundations goals could not be loaded.')
    }).finally(() => setFmcsFoundationsLoading(false))
    return () => controller.abort()
  }, [activeModule?.name, context.studentId, context.teacherSectionId, fmcsFoundations?.planId, planId])

  useEffect(() => {
    if (!planId || activeModule?.name !== 'Writing Snapshot' || writingSnapshots?.planId === planId) return
    const controller = new AbortController()
    setWritingSnapshotsLoading(true)
    setWritingSnapshotsError(null)
    void fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/writing-snapshots`,
      { credentials: 'include', signal: controller.signal },
    ).then(async (response) => {
      if (!response.ok) throw new Error(await readError(response))
      setWritingSnapshots(await response.json() as StudentPlanWritingSnapshotsResponse)
    }).catch((requestError) => {
      if (requestError instanceof DOMException && requestError.name === 'AbortError') return
      setWritingSnapshotsError(requestError instanceof Error
        ? requestError.message
        : 'Writing Snapshot records could not be loaded.')
    }).finally(() => setWritingSnapshotsLoading(false))
    return () => controller.abort()
  }, [activeModule?.name, context.studentId, context.teacherSectionId, planId, writingSnapshots?.planId])

  useEffect(() => {
    if (!planId || activeModule?.name !== 'Teacher Comment and Next Steps' || teacherComments?.planId === planId) return
    const controller = new AbortController()
    setTeacherCommentsLoading(true)
    setTeacherCommentsError(null)
    void fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/teacher-comments`,
      { credentials: 'include', signal: controller.signal },
    ).then(async (response) => {
      if (!response.ok) throw new Error(await readError(response))
      setTeacherComments(await response.json() as StudentPlanTeacherCommentsResponse)
    }).catch((requestError) => {
      if (requestError instanceof DOMException && requestError.name === 'AbortError') return
      setTeacherCommentsError(requestError instanceof Error
        ? requestError.message
        : 'Teacher Comments could not be loaded.')
    }).finally(() => setTeacherCommentsLoading(false))
    return () => controller.abort()
  }, [activeModule?.name, context.studentId, context.teacherSectionId, planId, teacherComments?.planId])

  useEffect(() => {
    if (!planId || activeModule?.name !== 'Intervention Focus' || interventions?.planId === planId) return
    const controller = new AbortController()
    setInterventionsLoading(true)
    setInterventionsError(null)
    void fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/interventions`,
      { credentials: 'include', signal: controller.signal },
    ).then(async (response) => {
      if (!response.ok) throw new Error(await readError(response))
      setInterventions(await response.json() as StudentPlanInterventionsResponse)
    }).catch((requestError) => {
      if (requestError instanceof DOMException && requestError.name === 'AbortError') return
      setInterventionsError(requestError instanceof Error ? requestError.message : 'Interventions could not be loaded.')
    }).finally(() => setInterventionsLoading(false))
    return () => controller.abort()
  }, [activeModule?.name, context.studentId, context.teacherSectionId, interventions?.planId, planId])

  useEffect(() => {
    if (!planId || (!(isOpeningSection && signaturesModule) && !documentsOpen) || signatures?.planId === planId) return
    const controller = new AbortController()
    setSignaturesLoading(true)
    setSignaturesError(null)
    void fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/signatures`,
      { credentials: 'include', signal: controller.signal },
    ).then(async (response) => {
      if (!response.ok) throw new Error(await readError(response))
      const next = await response.json() as StudentPlanSignaturesResponse
      if (!controller.signal.aborted) {
        setSignaturesLoading(false)
        setSignatures(next)
      }
    }).catch((requestError) => {
      if (controller.signal.aborted) return
      setSignaturesError(requestError instanceof Error ? requestError.message : 'Signatures could not be loaded.')
    }).finally(() => { if (!controller.signal.aborted) setSignaturesLoading(false) })
    return () => controller.abort()
  }, [isOpeningSection, signaturesModule?.id, documentsOpen, context.studentId, context.teacherSectionId, planId, signatures?.planId])

  useEffect(() => {
    if (!planId || activeModule?.name !== 'Student Conditions and Coding' || coding?.planId === planId) return
    const controller = new AbortController()
    setCodingLoading(true)
    setCodingError(null)
    void fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/coding`,
      { credentials: 'include', signal: controller.signal },
    ).then(async (response) => {
      if (!response.ok) throw new Error(await readError(response))
      setCoding(await response.json() as StudentPlanCodingResponse)
    }).catch((requestError) => {
      if (requestError instanceof DOMException && requestError.name === 'AbortError') return
      setCodingError(requestError instanceof Error
        ? requestError.message
        : 'Student coding and conditions could not be loaded.')
    }).finally(() => setCodingLoading(false))
    return () => controller.abort()
  }, [activeModule?.name, coding?.planId, context.studentId, context.teacherSectionId, planId])
  const moduleGroups = useMemo(() => groupPlanModules(moduleState?.modules ?? []), [moduleState])

  const createPlan = async () => {
    setCreating(true)
    setError(null)
    setNotice(null)
    try {
      const response = await fetch(
        `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans`,
        { method: 'POST', credentials: 'include' },
      )
      if (!response.ok) throw new Error(await readError(response))
      const plan = await response.json() as StudentPlanHistoryRecord
      setPlanId(plan.id)
      setNotice(`The ${plan.schoolYear} annual plan was created with its required modules.`)
    } catch (requestError) {
      setError(requestError instanceof Error ? requestError.message : 'The annual plan could not be created.')
    } finally {
      setCreating(false)
    }
  }

  const changeModule = async (module: StudentPlanModule, add: boolean) => {
    if (!planId || !moduleState) return
    if (add && module.locksWhenSelected && !window.confirm(
      `${module.name} is configured to lock after it is added. Add it to this annual plan?`,
    )) return
    if (!add && !window.confirm(
      `Remove ${module.name} from this plan? Its source records will not be deleted.`,
    )) return

    setChangingModuleId(module.id)
    setError(null)
    setNotice(null)
    try {
      const response = await fetch(
        `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/modules/${module.id}`,
        {
          method: add ? 'PUT' : 'DELETE',
          credentials: 'include',
          headers: { 'If-Match': moduleState.eTag },
        },
      )
      if (!response.ok) {
        const message = await readError(response)
        if (response.status === 409) {
          await loadModules(planId)
          throw new Error(`${message} The current module selection has been reloaded.`)
        }
        throw new Error(message)
      }
      const next = await response.json() as StudentPlanModulesResponse
      setModuleState(next)
      setExcludedExportModuleIds((current) => {
        if (!current.has(module.id)) return current
        const nextExcluded = new Set(current)
        nextExcluded.delete(module.id)
        return nextExcluded
      })
      setNotesAfterSectionModuleIds((current) => {
        if (!current.has(module.id)) return current
        const nextNotes = new Set(current)
        nextNotes.delete(module.id)
        return nextNotes
      })
      if (add) {
        setActiveModuleId(module.name === 'Signatures'
          ? next.modules.find((item) => item.selected && item.name === 'Student Details')?.id ?? null
          : module.id)
        setNotice(`${module.name} was added to the plan.`)
      } else {
        setActiveModuleId((current) => current === module.id
          ? next.modules.find((item) => item.selected)?.id ?? null
          : current)
        setNotice(`${module.name} was removed from the plan.`)
      }
    } catch (requestError) {
      setError(requestError instanceof Error ? requestError.message : 'The module selection could not be saved.')
    } finally {
      setChangingModuleId(null)
    }
  }

  const toggleModuleExport = (moduleId: string) => {
    setExcludedExportModuleIds((current) => {
      const next = new Set(current)
      if (next.has(moduleId)) next.delete(moduleId)
      else next.add(moduleId)
      return next
    })
  }

  const toggleModuleNotesPlacement = (moduleId: string) => {
    setNotesAfterSectionModuleIds((current) => {
      const next = new Set(current)
      if (next.has(moduleId)) next.delete(moduleId)
      else next.add(moduleId)
      return next
    })
  }

  const loadDocuments = async () => {
    if (!planId) return
    setDocumentsLoading(true)
    setDocumentsError(null)
    try {
      const response = await fetch(
        `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/documents`,
        { credentials: 'include' },
      )
      if (!response.ok) throw new Error(await readError(response))
      setDocuments(await response.json() as StudentPlanDocument[])
    } catch (requestError) {
      setDocumentsError(requestError instanceof Error
        ? requestError.message
        : 'Documents could not be loaded.')
    } finally {
      setDocumentsLoading(false)
    }
  }

  const openDocuments = () => {
    setManageOpen(false)
    setDocumentRail('exports')
    setSelectedDocumentId(null)
    void loadDocuments()
  }

  const closeDocuments = () => {
    setDocumentRail(null)
    setSelectedDocumentId(null)
  }

  const documentContentUrl = (documentId: string, download: boolean) =>
    `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/documents/${documentId}/content?download=${download}`

  const saveConsentSupport = async (command: StudentPlanConsentSupportCommand) => {
    if (!planId || !moduleState) throw new Error('Reload the plan before updating consent and support.')

    const response = await fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/consent-support`,
      {
        method: 'PATCH',
        credentials: 'include',
        headers: {
          'Content-Type': 'application/json',
          'If-Match': moduleState.eTag,
        },
        body: JSON.stringify(command),
      },
    )
    if (!response.ok) {
      const message = await readError(response)
      if (response.status === 409) {
        await loadModules(planId)
        throw new Error(`${message} The current consent and support values have been reloaded.`)
      }
      throw new Error(message)
    }

    const next = await response.json() as StudentPlanModulesResponse
    setModuleState(next)
    setNotice('Consent and support were updated.')
    setError(null)
  }

  const saveAttendance = async (command: StudentPlanAttendanceCommand) => {
    if (!planId || !moduleState) throw new Error('Reload the plan before updating attendance.')

    const response = await fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/attendance`,
      {
        method: 'PATCH',
        credentials: 'include',
        headers: {
          'Content-Type': 'application/json',
          'If-Match': moduleState.eTag,
        },
        body: JSON.stringify(command),
      },
    )
    if (!response.ok) {
      const message = await readError(response)
      if (response.status === 409) {
        await loadModules(planId)
        throw new Error(`${message} The current attendance values have been reloaded.`)
      }
      throw new Error(message)
    }

    const next = await response.json() as StudentPlanModulesResponse
    setModuleState(next)
    setNotice('Student attendance was updated.')
    setError(null)
  }

  const loadSignatureOptions = async () => {
    if (!planId) throw new Error('Open the annual plan before changing signatures.')
    setSignatureOptionsLoading(true)
    setSignatureOptionsError(null)
    try {
      const response = await fetch(
        `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/signatures/options`,
        { credentials: 'include' },
      )
      if (!response.ok) throw new Error(await readError(response))
      const next = await response.json() as StudentPlanSignatureOptionsResponse
      setSignatureOptions(next)
      return next
    } catch (requestError) {
      const message = requestError instanceof Error ? requestError.message : 'Signature choices could not be loaded.'
      setSignatureOptionsError(message)
      throw new Error(message)
    } finally {
      setSignatureOptionsLoading(false)
    }
  }

  const openSignatureDialog = (signature: StudentPlanSignatureRecord | null,
    prefill: StudentPlanSignaturePrefill | null = null) => {
    setEditingSignature(signature)
    setSignaturePrefill(prefill)
    setSignatureDialogOpen(true)
    if (!signatureOptions) void loadSignatureOptions().catch(() => undefined)
  }

  const addExternalTeamSignatory = async (contact: { fullName: string; emailAddress: string }) => {
    if (!planId) throw new Error('Open the annual plan before adding a signatory.')
    const scope = moduleScope
    const response = await fetch(`/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/signatures`,
      { credentials: 'include' })
    if (!response.ok) throw new Error(await readError(response))
    const current = await response.json() as StudentPlanSignaturesResponse
    if (scope !== moduleScopeRef.current) return
    setSignatures(current)
    const order = Math.max(0, ...current.signatures.map(signature => signature.signatoryOrder)) + 1
    openSignatureDialog(null, { signatoryName: contact.fullName, signatoryEmail: contact.emailAddress, signatoryRole: 4, signatoryOrder: order })
  }

  const saveSignature = async (
    command: StudentPlanSignatureCommand,
    signature: StudentPlanSignatureRecord | null,
  ) => {
    if (!planId) throw new Error('Reload the annual plan before saving this signature.')
    const url = `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/signatures${signature ? `/${signature.id}` : ''}`
    const headers: Record<string, string> = { 'Content-Type': 'application/json' }
    if (signature) {
      if (!signature.eTag) throw new Error('Reload the signature before saving your changes.')
      headers['If-Match'] = signature.eTag
    }

    const response = await fetch(url, {
      method: signature ? 'PATCH' : 'POST',
      credentials: 'include',
      headers,
      body: JSON.stringify(command),
    })
    if (!response.ok) {
      const message = await readError(response)
      if (response.status === 409) setSignatures(null)
      throw new Error(message)
    }

    setSignatures(await response.json() as StudentPlanSignaturesResponse)
    setSignaturesError(null)
    setNotice(signature ? 'The signature assignment was updated.' : 'The signature was added to the annual plan.')
    setError(null)
  }

  const deleteSignature = async (signature: StudentPlanSignatureRecord) => {
    if (!planId || !signature.eTag) throw new Error('Reload the signature before deleting it.')
    const response = await fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/signatures/${signature.id}`,
      {
        method: 'DELETE',
        credentials: 'include',
        headers: { 'If-Match': signature.eTag },
      },
    )
    if (!response.ok) {
      const message = await readError(response)
      if (response.status === 409) setSignatures(null)
      throw new Error(message)
    }

    const next = await response.json() as StudentPlanSignaturesResponse
    setSignatures(next)
    setSignaturesError(null)
    setNotice('The signature was removed from the annual plan.')
    setError(next.warnings?.length ? next.warnings.join(' ') : null)
  }

  const reorderSignatures = async (ordered: StudentPlanSignatureRecord[]) => {
    if (!planId) throw new Error('Reload the annual plan before changing the signature order.')
    if (ordered.some((signature) => !signature.eTag)) {
      throw new Error('Reload the signatures before changing their order.')
    }

    const response = await fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/signatures/order`,
      {
        method: 'PATCH',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          signatures: ordered.map((signature) => ({ id: signature.id, eTag: signature.eTag })),
        }),
      },
    )
    if (!response.ok) {
      const message = await readError(response)
      if (response.status === 409) setSignatures(null)
      throw new Error(message)
    }

    const next = await response.json() as StudentPlanSignaturesResponse
    setSignatures(next)
    setSignaturesError(null)
    setNotice('The signature routing order was updated.')
    setError(null)
    return next
  }

  const checkSignatureEnvelopeStatus = async (signal: AbortSignal) => {
    if (!planId) throw new Error('Open the annual plan before checking signature status.')
    const response = await fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/signatures/envelope-status`,
      { method: 'POST', credentials: 'include', signal, headers: { 'X-FVSD-Nexus-Integration': '1' } },
    )
    if (!response.ok) {
      const message = await readError(response)
      if (response.status === 409) setSignatures(null)
      throw new Error(message)
    }
    const next = await response.json() as StudentPlanEnvelopeStatusResponse
    if (next.signatures) setSignatures(next.signatures)
    return next
  }

  const loadOralReadingFluencyOptions = async () => {
    if (!planId) throw new Error('Open the annual plan before changing oral reading fluency results.')
    setOralReadingFluencyOptionsLoading(true)
    setOralReadingFluencyOptionsError(null)
    try {
      const response = await fetch(
        `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/oral-reading-fluency/options`,
        { credentials: 'include' },
      )
      if (!response.ok) throw new Error(await readError(response))
      const next = await response.json() as StudentPlanOralReadingFluencyOptionsResponse
      setOralReadingFluencyOptions(next)
      return next
    } catch (requestError) {
      const message = requestError instanceof Error
        ? requestError.message
        : 'Level of Reading choices could not be loaded.'
      setOralReadingFluencyOptionsError(message)
      throw new Error(message)
    } finally {
      setOralReadingFluencyOptionsLoading(false)
    }
  }

  const openOralReadingFluencyDialog = (result: StudentPlanOralReadingFluencyResult | null) => {
    setEditingOralReadingFluency(result)
    setOralReadingFluencyDialogOpen(true)
    if (!oralReadingFluencyOptions) void loadOralReadingFluencyOptions().catch(() => undefined)
  }

  const saveOralReadingFluency = async (
    command: StudentPlanOralReadingFluencyCommand,
    result: StudentPlanOralReadingFluencyResult | null,
  ) => {
    if (!planId) throw new Error('Reload the annual plan before saving this result.')
    const url = `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/oral-reading-fluency${result ? `/${result.id}` : ''}`
    const headers: Record<string, string> = { 'Content-Type': 'application/json' }
    if (result) {
      if (!result.eTag) throw new Error('Reload the result before saving your changes.')
      headers['If-Match'] = result.eTag
    }
    const response = await fetch(url, {
      method: result ? 'PATCH' : 'POST',
      credentials: 'include',
      headers,
      body: JSON.stringify(command),
    })
    if (!response.ok) {
      const message = await readError(response)
      if (response.status === 409) setOralReadingFluency(null)
      throw new Error(message)
    }
    setOralReadingFluency(await response.json() as StudentPlanOralReadingFluencyResponse)
    setOralReadingFluencyError(null)
    setNotice(result ? 'The oral reading fluency result was updated.' : 'The oral reading fluency result was added.')
    setError(null)
  }

  const deleteOralReadingFluency = async (result: StudentPlanOralReadingFluencyResult) => {
    if (!planId || !result.eTag) throw new Error('Reload the result before deleting it.')
    const response = await fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/oral-reading-fluency/${result.id}`,
      { method: 'DELETE', credentials: 'include', headers: { 'If-Match': result.eTag } },
    )
    if (!response.ok) {
      const message = await readError(response)
      if (response.status === 409) setOralReadingFluency(null)
      throw new Error(message)
    }
    setOralReadingFluency(await response.json() as StudentPlanOralReadingFluencyResponse)
    setOralReadingFluencyError(null)
    setNotice('The oral reading fluency result was deleted.')
    setError(null)
  }

  const loadWordStudyOptions = async () => {
    if (!planId) throw new Error('Open the annual plan before changing Word Study records.')
    setWordStudyOptionsLoading(true)
    setWordStudyOptionsError(null)
    try {
      const response = await fetch(
        `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/word-study/options`,
        { credentials: 'include' },
      )
      if (!response.ok) throw new Error(await readError(response))
      const next = await response.json() as StudentPlanWordStudyOptionsResponse
      setWordStudyOptions(next)
      return next
    } catch (requestError) {
      const message = requestError instanceof Error
        ? requestError.message
        : 'Words Their Way stages could not be loaded.'
      setWordStudyOptionsError(message)
      throw new Error(message)
    } finally {
      setWordStudyOptionsLoading(false)
    }
  }

  const openWordStudyDialog = (record: StudentPlanWordStudyRecord | null) => {
    setEditingWordStudy(record)
    setWordStudyDialogOpen(true)
    if (!wordStudyOptions) void loadWordStudyOptions().catch(() => undefined)
  }

  const saveWordStudy = async (
    command: StudentPlanWordStudyCommand,
    record: StudentPlanWordStudyRecord | null,
  ) => {
    if (!planId) throw new Error('Reload the annual plan before saving this Word Study record.')
    const url = `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/word-study${record ? `/${record.id}` : ''}`
    const headers: Record<string, string> = { 'Content-Type': 'application/json' }
    if (record) {
      if (!record.eTag) throw new Error('Reload the Word Study record before saving your changes.')
      headers['If-Match'] = record.eTag
    }
    const response = await fetch(url, {
      method: record ? 'PATCH' : 'POST',
      credentials: 'include',
      headers,
      body: JSON.stringify(command),
    })
    if (!response.ok) {
      const message = await readError(response)
      if (response.status === 409) setWordStudy(null)
      throw new Error(message)
    }
    setWordStudy(await response.json() as StudentPlanWordStudyResponse)
    setWordStudyError(null)
    setNotice(record ? 'The Word Study record was updated.' : 'The Word Study record was added.')
    setError(null)
  }

  const deleteWordStudy = async (record: StudentPlanWordStudyRecord) => {
    if (!planId || !record.eTag) throw new Error('Reload the Word Study record before deleting it.')
    const response = await fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/word-study/${record.id}`,
      { method: 'DELETE', credentials: 'include', headers: { 'If-Match': record.eTag } },
    )
    if (!response.ok) {
      const message = await readError(response)
      if (response.status === 409) setWordStudy(null)
      throw new Error(message)
    }
    setWordStudy(await response.json() as StudentPlanWordStudyResponse)
    setWordStudyError(null)
    setNotice('The Word Study record was deleted.')
    setError(null)
  }

  const saveEmpowerProgress = async (
    goal: StudentPlanEmpowerGoal,
    command: StudentPlanEmpowerProgressCommand,
  ) => {
    if (!planId) throw new Error('Reload the annual plan before saving this Empower goal.')
    const headers: Record<string, string> = { 'Content-Type': 'application/json' }
    if (goal.progressId) {
      if (!goal.eTag) throw new Error('Reload the Empower goal before saving your changes.')
      headers['If-Match'] = goal.eTag
    }
    setSavingEmpowerGoalId(goal.goalId)
    try {
      const response = await fetch(
        `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/empower-reading/goals/${goal.goalId}`,
        {
          method: 'PUT',
          credentials: 'include',
          headers,
          body: JSON.stringify(command),
        },
      )
      if (!response.ok) {
        const message = await readError(response)
        if (response.status === 409) setEmpowerReading(null)
        throw new Error(message)
      }
      setEmpowerReading(await response.json() as StudentPlanEmpowerResponse)
      setEmpowerReadingError(null)
      setNotice(`${goal.name} was updated.`)
      setError(null)
    } finally {
      setSavingEmpowerGoalId(null)
    }
  }

  const saveMathematicsProgress = async (
    goal: StudentPlanMathematicsGoal,
    command: StudentPlanMathematicsProgressCommand,
  ) => {
    if (!planId) throw new Error('Reload the annual plan before saving this Mathematics goal.')
    const headers: Record<string, string> = { 'Content-Type': 'application/json' }
    if (goal.progressId) {
      if (!goal.eTag) throw new Error('Reload the Mathematics goal before saving your changes.')
      headers['If-Match'] = goal.eTag
    }
    setSavingMathematicsGoalId(goal.goalId)
    try {
      const response = await fetch(
        `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/mathematics/goals/${goal.goalId}`,
        {
          method: 'PUT',
          credentials: 'include',
          headers,
          body: JSON.stringify(command),
        },
      )
      if (!response.ok) {
        const message = await readError(response)
        if (response.status === 409) setMathematics(null)
        throw new Error(message)
      }
      setMathematics(await response.json() as StudentPlanMathematicsResponse)
      setMathematicsError(null)
      setNotice(`${goal.name} was updated.`)
      setError(null)
    } finally {
      setSavingMathematicsGoalId(null)
    }
  }

  const saveFmcsProgress = async (
    goal: StudentPlanFmcsGoal,
    command: StudentPlanFmcsProgressCommand,
  ) => {
    if (!planId) throw new Error('Reload the annual plan before saving this FMCS Foundations goal.')
    const headers: Record<string, string> = { 'Content-Type': 'application/json' }
    if (goal.progressId) {
      if (!goal.eTag) throw new Error('Reload the FMCS Foundations goal before saving your changes.')
      headers['If-Match'] = goal.eTag
    }
    setSavingFmcsGoalId(goal.goalId)
    try {
      const response = await fetch(
        `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/fmcs-foundations/goals/${goal.goalId}`,
        {
          method: 'PUT',
          credentials: 'include',
          headers,
          body: JSON.stringify(command),
        },
      )
      if (!response.ok) {
        const message = await readError(response)
        if (response.status === 409) setFmcsFoundations(null)
        throw new Error(message)
      }
      setFmcsFoundations(await response.json() as StudentPlanFmcsResponse)
      setFmcsFoundationsError(null)
      setNotice(`${goal.name} was updated.`)
      setError(null)
    } finally {
      setSavingFmcsGoalId(null)
    }
  }

  const initializeFmcsOutcomeRecords = async (outcome: string) => {
    if (!planId) throw new Error('Reload the annual plan before selecting an FMCS Foundations Outcome.')
    setInitializingFmcsOutcome(true)
    try {
      const response = await fetch(
        `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/fmcs-foundations/outcomes`,
        {
          method: 'POST',
          credentials: 'include',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ outcome }),
        },
      )
      if (!response.ok) throw new Error(await readError(response))
      setFmcsFoundations(await response.json() as StudentPlanFmcsResponse)
      setFmcsFoundationsError(null)
      setNotice(`${outcome} is ready for progress entry.`)
      setError(null)
    } finally {
      setInitializingFmcsOutcome(false)
    }
  }

  const openWritingSnapshotDialog = (snapshot: StudentPlanWritingSnapshotRecord | null) => {
    setEditingWritingSnapshot(snapshot)
    setWritingSnapshotDialogOpen(true)
  }

  const saveWritingSnapshot = async (
    command: StudentPlanWritingSnapshotCommand,
    snapshot: StudentPlanWritingSnapshotRecord | null,
  ) => {
    if (!planId) throw new Error('Reload the annual plan before saving this Writing Snapshot.')
    const form = new FormData()
    form.append('commentDate', command.commentDate)
    form.append('evidenceOfDevelopment', command.evidenceOfDevelopment)
    form.append('includeInExport', String(command.includeInExport))
    if (command.writingSampleFile) form.append('writingSampleFile', command.writingSampleFile)
    if (command.writingSampleImage) form.append('writingSampleImage', command.writingSampleImage)
    const headers: Record<string, string> = {}
    if (snapshot) {
      if (!snapshot.eTag) throw new Error('Reload the Writing Snapshot before saving your changes.')
      headers['If-Match'] = snapshot.eTag
    }
    const response = await fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/writing-snapshots${snapshot ? `/${snapshot.id}` : ''}`,
      {
        method: snapshot ? 'PATCH' : 'POST',
        credentials: 'include',
        headers,
        body: form,
      },
    )
    if (!response.ok) {
      const message = await readError(response)
      if (response.status === 409) setWritingSnapshots(null)
      throw new Error(message)
    }
    setWritingSnapshots(await response.json() as StudentPlanWritingSnapshotsResponse)
    setWritingSnapshotsError(null)
    setNotice(snapshot ? 'The Writing Snapshot was updated.' : 'The Writing Snapshot was added.')
    setError(null)
  }

  const deleteWritingSnapshot = async (snapshot: StudentPlanWritingSnapshotRecord) => {
    if (!planId || !snapshot.eTag) throw new Error('Reload the Writing Snapshot before deleting it.')
    const response = await fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/writing-snapshots/${snapshot.id}`,
      { method: 'DELETE', credentials: 'include', headers: { 'If-Match': snapshot.eTag } },
    )
    if (!response.ok) {
      const message = await readError(response)
      if (response.status === 409) setWritingSnapshots(null)
      throw new Error(message)
    }
    setWritingSnapshots(await response.json() as StudentPlanWritingSnapshotsResponse)
    setWritingSnapshotsError(null)
    setNotice('The Writing Snapshot was deleted.')
    setError(null)
  }

  const writingSnapshotContentUrl = (snapshotId: string, kind: 'file' | 'image') =>
    `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/writing-snapshots/${snapshotId}/${kind}`

  const openTeacherCommentDialog = (comment: StudentPlanTeacherCommentRecord | null) => {
    setEditingTeacherComment(comment)
    setTeacherCommentDialogOpen(true)
  }

  const saveTeacherComment = async (
    command: StudentPlanTeacherCommentCommand,
    comment: StudentPlanTeacherCommentRecord | null,
  ) => {
    if (!planId) throw new Error('Reload the annual plan before saving this Teacher Comment.')
    const headers: Record<string, string> = { 'Content-Type': 'application/json' }
    if (comment) {
      if (!comment.eTag) throw new Error('Reload the Teacher Comment before saving your changes.')
      headers['If-Match'] = comment.eTag
    }
    const response = await fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/teacher-comments${comment ? `/${comment.id}` : ''}`,
      {
        method: comment ? 'PATCH' : 'POST',
        credentials: 'include',
        headers,
        body: JSON.stringify(command),
      },
    )
    if (!response.ok) {
      const message = await readError(response)
      if (response.status === 409) setTeacherComments(null)
      throw new Error(message)
    }
    setTeacherComments(await response.json() as StudentPlanTeacherCommentsResponse)
    setTeacherCommentsError(null)
    setNotice(comment ? 'The Teacher Comment was updated.' : 'The Teacher Comment was added.')
    setError(null)
  }

  const deleteTeacherComment = async (comment: StudentPlanTeacherCommentRecord) => {
    if (!planId || !comment.eTag) throw new Error('Reload the Teacher Comment before deleting it.')
    const response = await fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/teacher-comments/${comment.id}`,
      { method: 'DELETE', credentials: 'include', headers: { 'If-Match': comment.eTag } },
    )
    if (!response.ok) {
      const message = await readError(response)
      if (response.status === 409) setTeacherComments(null)
      throw new Error(message)
    }
    setTeacherComments(await response.json() as StudentPlanTeacherCommentsResponse)
    setTeacherCommentsError(null)
    setNotice('The Teacher Comment was deleted.')
    setError(null)
  }

  const fetchCurrentCoding = async () => {
    if (!planId) throw new Error('Reload the plan before editing coding and conditions.')
    const response = await fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/coding`,
      { credentials: 'include' },
    )
    if (!response.ok) throw new Error(await readError(response))
    return await response.json() as StudentPlanCodingResponse
  }

  const openCodingDialog = async () => {
    setCodingLoading(true)
    setCodingError(null)
    try {
      setCoding(await fetchCurrentCoding())
      setCodingDialogOpen(true)
    } catch (requestError) {
      setCodingError(requestError instanceof Error ? requestError.message : 'Coding and conditions could not be loaded.')
    } finally {
      setCodingLoading(false)
    }
  }

  const saveCoding = async (command: StudentPlanCodingCommand) => {
    if (!planId || !coding) throw new Error('Reload the coding and conditions section before saving changes.')

    const response = await fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/coding`,
      {
        method: 'PATCH',
        credentials: 'include',
        headers: {
          'Content-Type': 'application/json',
          'If-Match': coding.eTag,
        },
        body: JSON.stringify(command),
      },
    )
    if (!response.ok) {
      const message = await readError(response)
      if (response.status === 409) {
        setCoding(null)
        throw new Error(`${message} Reopen this section to load the current student details.`)
      }
      throw new Error(message)
    }

    setCoding(await response.json() as StudentPlanCodingResponse)
    setNotice('Student coding and conditions were updated.')
    setError(null)
  }

  const loadInterventionOptions = async () => {
    if (!planId) throw new Error('Open the annual plan before changing interventions.')
    setInterventionOptionsLoading(true)
    setInterventionOptionsError(null)
    try {
      const response = await fetch(
        `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/interventions/options`,
        { credentials: 'include' },
      )
      if (!response.ok) throw new Error(await readError(response))
      const next = await response.json() as StudentPlanInterventionOptionsResponse
      setInterventionOptions(next)
      return next
    } catch (requestError) {
      const message = requestError instanceof Error
        ? requestError.message
        : 'Intervention choices could not be loaded.'
      setInterventionOptionsError(message)
      throw new Error(message)
    } finally {
      setInterventionOptionsLoading(false)
    }
  }

  const openInterventionDialog = (intervention: StudentPlanIntervention | null) => {
    setEditingIntervention(intervention)
    setInterventionDialogOpen(true)
    if (!interventionOptions) void loadInterventionOptions().catch(() => undefined)
  }

  const saveIntervention = async (
    command: StudentPlanInterventionCommand,
    intervention: StudentPlanIntervention | null,
  ) => {
    if (!planId) throw new Error('Reload the annual plan before saving this intervention.')
    const url = `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/interventions${intervention ? `/${intervention.id}` : ''}`
    const headers: Record<string, string> = { 'Content-Type': 'application/json' }
    if (intervention) {
      if (!intervention.eTag) throw new Error('Reload the intervention before saving your changes.')
      headers['If-Match'] = intervention.eTag
    }

    const response = await fetch(url, {
      method: intervention ? 'PATCH' : 'POST',
      credentials: 'include',
      headers,
      body: JSON.stringify(command),
    })
    if (!response.ok) {
      const message = await readError(response)
      if (response.status === 409) setInterventions(null)
      throw new Error(message)
    }

    setInterventions(await response.json() as StudentPlanInterventionsResponse)
    setInterventionsError(null)
    setNotice(intervention ? 'The intervention was updated.' : 'The intervention was added to the annual plan.')
    setError(null)
  }

  const deleteIntervention = async (intervention: StudentPlanIntervention) => {
    if (!planId || !intervention.eTag) {
      throw new Error('Reload the intervention before deleting it.')
    }

    const response = await fetch(
      `/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/interventions/${intervention.id}`,
      {
        method: 'DELETE',
        credentials: 'include',
        headers: { 'If-Match': intervention.eTag },
      },
    )
    if (!response.ok) {
      const message = await readError(response)
      if (response.status === 409) setInterventions(null)
      throw new Error(message)
    }

    setInterventions(await response.json() as StudentPlanInterventionsResponse)
    setInterventionsError(null)
    setNotice('The intervention was deleted.')
    setError(null)
  }

  if (!planId) {
    return (
      <section className="ipp-workspace" aria-labelledby="ipp-workspace-title">
        <div className="ipp-workspace-topbar">
          <Button variant="secondary" size="small" icon={<ArrowLeft size={16} aria-hidden="true" />} onClick={onBackToClassAssignment}>{backLabel}</Button>
          <span className="ipp-workspace-status">New annual plan</span>
        </div>
        <article className="ipp-create-card">
          <div className="ipp-create-icon"><FilePlus2 size={28} /></div>
          <span className="eyebrow">Individual Education / Program Plan</span>
          <h2 id="ipp-workspace-title">Create {context.studentName}&apos;s annual plan?</h2>
          <p>This creates one master plan for {context.schoolYear ?? 'the current school year'} and adds the required Student Details and Screener Results modules. Student Conditions and Coding is also added automatically when the student is SPED Coded.</p>
          <dl className="ipp-create-context">
            <div><dt>Student</dt><dd>{context.studentName}</dd></div>
            <div><dt>Grade</dt><dd>{context.grade ?? 'Not recorded'}</dd></div>
            <div><dt>School</dt><dd>{context.schoolName ?? 'Not recorded'}</dd></div>
            <div><dt>Class</dt><dd>{context.courseName ?? 'Not recorded'}</dd></div>
          </dl>
          {error ? <div className="error-banner"><CircleAlert size={18} />{error}</div> : null}
          <div className="ipp-create-actions">
            <Button variant="secondary" size="small" type="button"  onClick={onBackToClassAssignment}>Cancel</Button>
            <Button variant="primary" size="small" type="button"  onClick={() => void createPlan()} disabled={creating}>
              {creating ? <RefreshCw className="spin" size={16} /> : <FilePlus2 size={16} />}
              {creating ? 'Creating annual plan…' : 'Create annual plan'}
            </Button>
          </div>
        </article>
      </section>
    )
  }

  return (
    <section className={`ipp-workspace has-plan${manageOpen && moduleState ? ' is-managing' : ''}`} aria-label={`${context.studentName} annual plan`}>
      {notice ? <div className="ipp-success-banner" role="status"><Check size={17} />{notice}</div> : null}
      {error ? <div className="error-banner"><CircleAlert size={18} />{error}</div> : null}

      <section className={`ipp-module-shell${documentsOpen ? ' documents-open' : ''}`} aria-label="Annual plan modules">
        <div className="ipp-module-navigation-heading">
          <div className="ipp-module-navigation-context">
            <Button variant="secondary" size="small" className="ipp-no-print" icon={<ArrowLeft size={16} aria-hidden="true" />} onClick={onBackToClassAssignment}>{backLabel}</Button>
            <div className="ipp-module-navigation-summary">
              <span className="eyebrow">Plan sections</span>
              <strong>{selectedModules.length} modules in this plan</strong>
            </div>
            <span className="ipp-workspace-status">{context.schoolYear ?? 'Current year'} · Annual plan</span>
          </div>
          <div className="ipp-module-heading-actions ipp-no-print">
            <Button
              variant={manageOpen ? 'primary' : 'secondary'} size="small"
              icon={<PanelsTopLeft size={16} aria-hidden="true" />}
              aria-expanded={manageOpen}
              aria-controls={moduleManagerId}
              disabled={documentsOpen}
              title={documentsOpen ? 'Close the document panel before managing modules.' : undefined}
              onClick={() => setManageOpen((current) => !current)}
            >
              Manage Modules {manageOpen ? <ChevronUp size={15} aria-hidden="true" /> : <ChevronDown size={15} aria-hidden="true" />}
            </Button>
            <Button
              variant={composeOpen ? 'primary' : 'secondary'} size="small"
              icon={<FileSearch size={16} aria-hidden="true" />}
              aria-haspopup="dialog" aria-expanded={composeOpen} aria-controls={composeDialogId}
              disabled={loading || !moduleState || changingModuleId !== null}
              onClick={async () => {
                if (!planId) return
                setManageOpen(false)
                closeDocuments()
                if (await loadModules(planId)) setComposeOpen(true)
              }}
            >
              Compose Plan
            </Button>
            <Button
              variant={documentRail === 'exports' ? 'primary' : 'secondary'} size="small"
              icon={<Files size={16} aria-hidden="true" />}
              aria-expanded={documentRail === 'exports'} aria-controls={documentRailId}
              onClick={documentRail === 'exports' ? closeDocuments : openDocuments}
            >
              Document Management
            </Button>
          </div>
        </div>

        {loading && !moduleState ? <div className="ipp-module-loading"><RefreshCw className="spin" size={18} />Loading plan modules…</div> : (
          <div className="ipp-grouped-module-selector">
          <nav className="ipp-module-group-tabs" aria-label="Plan module groups">
            {navigationGroups.map(group => <Button key={group.name} variant={group.name === activeNavigationGroup?.name ? 'primary' : 'secondary'} size="small" aria-current={group.name === activeNavigationGroup?.name ? 'true' : undefined} aria-controls={moduleGroupNavigationId} disabled={documentsOpen} title={documentsOpen ? 'Close the document panel before changing sections.' : undefined} onClick={() => { if (group.name !== activeNavigationGroup?.name) { setSignatureManagerOpen(false); setActiveModuleId(group.modules[0].id) } }}>{group.name} <span className="ipp-group-module-count">{group.modules.length}</span></Button>)}
          </nav>
          <nav className="ipp-module-tabs" id={moduleGroupNavigationId} aria-label={`${activeNavigationGroup?.name ?? 'Selected'} plan modules`}>
            {(activeNavigationGroup?.modules ?? []).map((module) => (
              <Button
                variant={module.id === activeModule?.id ? 'primary' : 'secondary'} size="small"
                key={module.id}
                icon={module.locked ? <LockKeyhole size={16} aria-label="Locked" /> : undefined}
                aria-current={module.id === activeModule?.id ? 'page' : undefined}
                disabled={documentsOpen}
                title={documentsOpen ? 'Close the document panel before changing sections.' : undefined}
                onClick={() => { setSignatureManagerOpen(false); setActiveModuleId(module.id) }}
              >
                {module.name}
              </Button>
            ))}
          </nav>
          </div>
        )}

        {manageOpen && moduleState ? (
          <div className="ipp-module-manager" id={moduleManagerId}>
            <div className="ipp-module-manager-heading">
              <div>
                <h3>Choose plan modules</h3>
                <p>Adding or removing a module changes this plan&apos;s structure. Opening a module above does not change the selection.</p>
              </div>
              <label className="ipp-description-toggle">
                <input type="checkbox" checked={showDescriptions} onChange={(event) => setShowDescriptions(event.target.checked)} />
                Show full descriptions
              </label>
            </div>
            <div
              className={`ipp-module-groups${showDescriptions ? ' show-descriptions' : ''}`}
              role="region"
              aria-label="Available plan modules"
              tabIndex={0}
            >
              {moduleGroups.map(({ name: group, modules }) => (
                <section key={group} className="ipp-module-group">
                  <h4>{group}</h4>
                  <div className="ipp-module-options">
                    {modules.map((module) => {
                      const includedInExport = !excludedExportModuleIds.has(module.id)
                      const notesAfterSection = notesAfterSectionModuleIds.has(module.id)
                      return (
                      <article className={`ipp-module-option${module.selected ? ' selected' : ''}`} key={module.id}>
                        <div className="ipp-module-option-copy">
                          <div className="ipp-module-option-title">
                            <strong>{module.name}</strong>
                            {module.locked ? <span><LockKeyhole size={12} /> Locked</span> : module.selected ? <span><Check size={12} /> Included</span> : null}
                          </div>
                          {showDescriptions && (module.frontFacingDescription || module.description) ? (
                            <p>{module.frontFacingDescription || module.description}</p>
                          ) : null}
                          {module.stateReason || (!module.selected && module.locksWhenSelected) ? (
                            <small>{module.stateReason ?? 'Locks when selected by module configuration.'}</small>
                          ) : null}
                        </div>
                        <div className="ipp-module-option-actions">
                            {module.selected ? (
                              <Button variant={includedInExport ? 'primary' : 'danger-soft'} size="small"
                                type="button"

                                aria-pressed={includedInExport}
                                aria-label={`${module.name}: ${includedInExport ? 'included in' : 'excluded from'} the final document`}
                                title={includedInExport ? 'Included in final document' : 'Excluded from final document'}
                                onClick={() => toggleModuleExport(module.id)}
                              >
                                {includedInExport ? <FileCheck2 size={16} /> : <FileX2 size={16} />}
                              </Button>
                            ) : null}
                            {module.selected && sectionNoteModuleNames.has(module.name) ? (
                              <Button variant={notesAfterSection ? 'primary' : 'secondary'} size="small"
                                type="button"

                                aria-pressed={notesAfterSection}
                                aria-label={`${module.name} notes: ${notesAfterSection ? 'print after this section' : 'print within Teacher Comments and Next Steps'}`}
                                title={notesAfterSection
                                  ? 'Notes print after this section'
                                  : 'Notes print within Teacher Comments and Next Steps'}
                                onClick={() => toggleModuleNotesPlacement(module.id)}
                              >
                                {notesAfterSection ? <StickyNoteCheck size={16} /> : <StickyNoteOff size={16} />}
                              </Button>
                            ) : null}
                          {module.selected ? (
                            <Button variant={module.locked ? 'secondary' : 'danger-soft'} size="small"
                              type="button"

                              disabled={!module.canRemove || changingModuleId === module.id}
                              onClick={() => void changeModule(module, false)}
                            >
                              {changingModuleId === module.id ? <RefreshCw className="spin" size={16} /> : module.locked ? <LockKeyhole size={16} /> : <Trash2 size={16} />}
                              {module.locked ? 'Required' : 'Remove'}
                            </Button>
                          ) : (
                            <Button variant="primary" size="small"
                              type="button"

                              disabled={!module.available || changingModuleId === module.id}
                              onClick={() => void changeModule(module, true)}
                            >
                              {changingModuleId === module.id ? <RefreshCw className="spin" size={16} /> : <Plus size={16} />}
                              Add
                            </Button>
                          )}
                        </div>
                      </article>
                      )
                    })}
                  </div>
                </section>
              ))}
            </div>
          </div>
        ) : null}
      </section>

      <div className={`ipp-document-layout${documentsOpen ? ' documents-open' : ''}${signatureManagerVisible ? ' signature-manager-open' : ''}`} hidden={manageOpen && Boolean(moduleState)}>
      {activeModule ? (
        <article className={isOpeningSection ? 'ipp-active-module ipp-plan-opening' : 'ipp-active-module ipp-plan-single'}>
          <div className={isOpeningSection ? 'ipp-opening-content' : 'ipp-single-module'}>
          {!isOpeningSection ? <PlanSectionHeader
            title={activeModule.name}
            description={activeModuleDescription || (activeModule.name === 'Empower Reading' ? empowerReading?.sectionDescription : activeModule.name === 'Mathematics' ? mathematics?.sectionDescription : activeModule.name === 'FMCS Foundations' ? fmcsFoundations?.sectionDescription : activeModule.name === 'Goals and Objectives' ? 'Long-term goals and short-term objectives that guide learning, support, and progress.' : '') || ''}
            icon={activeModule.name === 'Screener Results'
                ? <ChartNoAxesCombined size={20} />
                : activeModule.name === 'Oral Reading Fluency (ORF)'
                  ? <BookOpen size={20} />
                : activeModule.name === 'Word Study'
                  ? <FileCheck2 size={20} />
                : activeModule.name === 'Empower Reading'
                  ? <Target size={20} />
                : activeModule.name === 'Mathematics'
                  ? <ChartNoAxesCombined size={20} />
                : activeModule.name === 'FMCS Foundations'
                  ? <Target size={20} />
                : (activeModule.name === 'Writing Snapshot' || activeModule.name === 'Strengths')
                  ? <Star size={20} />
                : activeModule.name === 'Teacher Comment and Next Steps'
                  ? <StickyNoteCheck size={20} />
                : activeModule.name === 'Intervention Focus' || activeModule.name === 'Goals and Objectives'
                  ? <Target size={20} />
                : activeModule.name === 'Student Conditions and Coding'
                  ? <Accessibility size={20} />
                : activeModule.name === 'Signatures'
                  ? <Signature size={20} />
                  : <UserRound size={20} />}
            action={
              activeModule.name === 'Student Conditions and Coding' ? <Button variant="secondary" size="small" icon={<PencilLine size={16} />} onClick={() => void openCodingDialog()} disabled={codingLoading}>Update coding and conditions</Button> :
              activeModule.name === 'Oral Reading Fluency (ORF)' ? <Button variant="secondary" size="small" icon={<Plus size={16} />} onClick={() => openOralReadingFluencyDialog(null)}>Add ORF result</Button> :
              activeModule.name === 'Word Study' ? <Button variant="secondary" size="small" icon={<Plus size={16} />} onClick={() => openWordStudyDialog(null)}>Add Word Study record</Button> :
              activeModule.name === 'Writing Snapshot' ? <Button variant="secondary" size="small" icon={<Plus size={16} />} onClick={() => openWritingSnapshotDialog(null)}>Add writing snapshot</Button> :
              activeModule.name === 'Teacher Comment and Next Steps' ? <Button variant="secondary" size="small" icon={<Plus size={16} />} onClick={() => openTeacherCommentDialog(null)}>Add comment</Button> :
              activeModule.name === 'Intervention Focus' ? <Button variant="secondary" size="small" icon={<Plus size={16} />} onClick={() => openInterventionDialog(null)}>Add intervention</Button> : null
            }
          /> : null}
          {isOpeningSection ? (
            <div className="ipp-opening-sections">
              {studentDetailsModule ? <section className="ipp-opening-section ipp-opening-details" aria-labelledby="ipp-opening-details-heading">
                <PlanSectionHeader title="Student Details" titleId="ipp-opening-details-heading" icon={<UserRound size={20} aria-hidden="true" />} description={normalizePlanDescription(studentDetailsModule.frontFacingDescription || studentDetailsModule.description)} />
                <StudentDetailsDocument
                  context={context}
                  details={moduleState?.details}
                  onUpdateAttendance={() => setAttendanceDialogOpen(true)}
                  onUpdateConsentSupport={() => setConsentSupportDialogOpen(true)}
                />
              </section> : null}
              {studentDetailsModule && planId ? <StudentPlanExternalTeamMembers
                key={`${context.teacherSectionId}:${context.studentId}:${planId}`}
                onAddSignatory={addExternalTeamSignatory}
                baseUrl={`/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}`} /> : null}
              {signaturesModule ? <section className="ipp-opening-section ipp-opening-signatures" aria-labelledby="ipp-opening-signatures-heading">
                <PlanSectionHeader title="Signatures" titleId="ipp-opening-signatures-heading" icon={<Signature size={20} aria-hidden="true" />} description={normalizePlanDescription(signaturesModule.frontFacingDescription || signaturesModule.description)} action={!signatureManagerVisible ? <Button ref={manageSignaturesButtonRef} variant="secondary" size="small" icon={<Signature size={16} aria-hidden="true" />} aria-expanded={false} onClick={() => setSignatureManagerOpen(true)}>Manage signatures</Button> : null} />
                <SignaturesDocument
                  managerOpen={signatureManagerVisible}
                  onManagerOpenChange={(open) => {
                    setSignatureManagerOpen(open)
                    if (!open) {
                      setActiveModuleId(studentDetailsModule?.id ?? null)
                      requestAnimationFrame(() => manageSignaturesButtonRef.current?.focus({ preventScroll: true }))
                    }
                  }}
                  onCheckStatus={checkSignatureEnvelopeStatus}
                  response={signatures}
                  loading={signaturesLoading || (!signatures && !signaturesError)}
                  error={signaturesError}
                  onAdd={() => openSignatureDialog(null)}
                  onEdit={openSignatureDialog}
                  onReorder={reorderSignatures}
                />
              </section> : null}
            </div>
          ) : activeModule.name === 'Screener Results' ? (
            <ScreenerResultsDocument
              key={`${context.teacherSectionId}:${context.studentId}:${planId}`}
              context={context}
              response={screeners?.planId === planId ? screeners : null}
              loading={screenersLoading}
              error={screenersError}
              onRefresh={() => setScreenersRefreshKey(value => value + 1)}
            />
          ) : activeModule.name === 'Oral Reading Fluency (ORF)' ? (
            <OralReadingFluencyDocument
              response={oralReadingFluency}
              loading={oralReadingFluencyLoading}
              error={oralReadingFluencyError}
              onEdit={openOralReadingFluencyDialog}
            />
          ) : activeModule.name === 'Word Study' ? (
            <WordStudyDocument
              response={wordStudy}
              loading={wordStudyLoading}
              error={wordStudyError}
              onEdit={openWordStudyDialog}
            />
          ) : activeModule.name === 'Empower Reading' ? (
            <EmpowerReadingDocument
              response={empowerReading}
              loading={empowerReadingLoading}
              error={empowerReadingError}
              savingGoalId={savingEmpowerGoalId}
              onSave={saveEmpowerProgress}
            />
          ) : activeModule.name === 'Mathematics' ? (
            <MathematicsDocument
              preferredGrade={moduleState?.details.gradeAtPlan}
              response={mathematics}
              loading={mathematicsLoading}
              error={mathematicsError}
              savingGoalId={savingMathematicsGoalId}
              onSave={saveMathematicsProgress}
            />
          ) : activeModule.name === 'FMCS Foundations' ? (
            <FmcsFoundationsDocument
              response={fmcsFoundations}
              loading={fmcsFoundationsLoading}
              error={fmcsFoundationsError}
              savingGoalId={savingFmcsGoalId}
              initializingOutcome={initializingFmcsOutcome}
              onSelectOutcome={initializeFmcsOutcomeRecords}
              onSave={saveFmcsProgress}
            />
          ) : activeModule.name === 'Writing Snapshot' ? (
            <WritingSnapshotDocument
              response={writingSnapshots}
              loading={writingSnapshotsLoading}
              error={writingSnapshotsError}
              onEdit={openWritingSnapshotDialog}
              contentUrl={writingSnapshotContentUrl}
            />
          ) : activeModule.name === 'Teacher Comment and Next Steps' ? (
            <TeacherCommentsDocument
              response={teacherComments}
              loading={teacherCommentsLoading}
              error={teacherCommentsError}
              sections={teacherCommentSectionOptions}
              onEdit={openTeacherCommentDialog}
            />
          ) : activeModule.name === 'Student Conditions and Coding' ? (
            <CodingConditionsDocument
              key={`${context.studentId}:${planId}`}
              response={coding}
              loading={codingLoading}
              error={codingError}
            />
          ) : activeModule.name === 'Reflection and Transition' ? (
            <StudentPlanReflectionTransition key={`${context.teacherSectionId}:${context.studentId}:${planId}`} baseUrl={`/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}`} />
          ) : activeModule.name === 'Behaviour Plan' ? (
            <StudentPlanBehaviourPlans key={`${context.teacherSectionId}:${context.studentId}:${planId}`} baseUrl={`/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}`} />
          ) : activeModule.name === 'Strengths' ? (
            <StudentPlanStrengths key={`${context.teacherSectionId}:${context.studentId}:${planId}`} baseUrl={`/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}`} />
          ) : activeModule.name === 'Goals and Objectives' ? (
            <StudentPlanGoals studentGrade={context.grade ?? moduleState?.details.gradeAtPlan} key={`${context.teacherSectionId}:${context.studentId}:${planId}`} baseUrl={`/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}`} />
          ) : activeModule.name === 'Intervention Focus' ? (
            <InterventionFocusDocument
              response={interventions}
              loading={interventionsLoading}
              error={interventionsError}
              onEdit={(intervention) => openInterventionDialog(intervention)}
            />
          ) : (
            <div className="ipp-module-document-body">
              <div className="ipp-module-content-placeholder">
                <PanelsTopLeft size={24} />
                <div>
                  <strong>{activeModule.name} is now part of this annual plan.</strong>
                  <span>The section renderer and its governed source records will be connected as that module is migrated from the Power App.</span>
                </div>
              </div>
            </div>
          )}
          </div>
        </article>
      ) : !loading ? (
        <div className="ipp-module-content-placeholder"><CircleAlert size={22} /><span>No selected module is available to open.</span></div>
      ) : null}

      {documentRail === 'exports' ? (
        <DocumentManagementPanel
          key={planId}
          id={documentRailId}
          documents={documents}
          loading={documentsLoading}
          error={documentsError}
          signatureState={signatures?.planId === planId ? signatures : null}
          onRequestSignatures={() => { if (selectedDocumentId) setSignatureReviewDocumentId(selectedDocumentId) }}
          selectedDocumentId={selectedDocumentId}
          onSelect={setSelectedDocumentId}
          onRefresh={() => void loadDocuments()}
          onClose={closeDocuments}
          contentUrl={documentContentUrl}
          uploadUrl={`/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/documents/upload`}
          onUploaded={document => {
            if (documentPlanScope.current !== planId) return
            setDocuments(current => [document, ...current.filter(item => item.id !== document.id)])
            setDocumentsError(null)
          }}
        />
      ) : null}
      </div>

      {signatureReviewDocumentId && planId ? <StudentPlanSignatureRequest
        key={`${planId}:${signatureReviewDocumentId}`}
        reviewUrl={`/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/documents/${signatureReviewDocumentId}/signature-review`}
        sendUrl={`/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/signatures/send`}
        onClose={() => setSignatureReviewDocumentId(null)}
        onSent={next => { setSignatures(next as StudentPlanSignaturesResponse); setSignaturesError(null) }} /> : null}

      {composeOpen && moduleState ? (
        <StudentPlanComposer key={`${context.teacherSectionId}:${context.studentId}:${planId}`}
          id={composeDialogId} studentName={context.studentName} schoolYear={moduleState.details.schoolYear}
          modules={moduleState.modules} planVersion={moduleState.eTag}
          endpoint={`/api/class-assignments/teacher-sections/${context.teacherSectionId}/students/${context.studentId}/plans/${planId}/document-preview`}
          onClose={() => setComposeOpen(false)} />
      ) : null}

      {consentSupportDialogOpen && moduleState ? (
        <ConsentSupportDialog details={moduleState.details} onClose={() => setConsentSupportDialogOpen(false)} onSave={saveConsentSupport} />
      ) : null}

      {attendanceDialogOpen && moduleState ? (
        <AttendanceDialog
          details={moduleState.details}
          onClose={() => setAttendanceDialogOpen(false)}
          onSave={saveAttendance}
        />
      ) : null}

      {signatureDialogOpen ? (
        <SignatureDialog
          signature={editingSignature}
          prefill={signaturePrefill}
          existingDesignatedName={signatures?.signatures.find((signer) => signer.designatedInPersonAccount && signer.id !== editingSignature?.id)?.signatoryName ?? null}
          options={signatureOptions}
          optionsLoading={signatureOptionsLoading}
          optionsError={signatureOptionsError}
          onRetryOptions={() => void loadSignatureOptions().catch(() => undefined)}
          onClose={() => {
            setSignatureDialogOpen(false)
            setEditingSignature(null)
            setSignaturePrefill(null)
          }}
          onSave={saveSignature}
          onDelete={deleteSignature}
        />
      ) : null}

      {oralReadingFluencyDialogOpen ? (
        <OralReadingFluencyDialog
          result={editingOralReadingFluency}
          options={oralReadingFluencyOptions}
          optionsLoading={oralReadingFluencyOptionsLoading}
          optionsError={oralReadingFluencyOptionsError}
          onRetryOptions={() => void loadOralReadingFluencyOptions().catch(() => undefined)}
          onClose={() => {
            setOralReadingFluencyDialogOpen(false)
            setEditingOralReadingFluency(null)
          }}
          onSave={saveOralReadingFluency}
          onDelete={deleteOralReadingFluency}
        />
      ) : null}

      {wordStudyDialogOpen ? (
        <WordStudyDialog
          record={editingWordStudy}
          options={wordStudyOptions}
          optionsLoading={wordStudyOptionsLoading}
          optionsError={wordStudyOptionsError}
          onRetryOptions={() => void loadWordStudyOptions().catch(() => undefined)}
          onClose={() => {
            setWordStudyDialogOpen(false)
            setEditingWordStudy(null)
          }}
          onSave={saveWordStudy}
          onDelete={deleteWordStudy}
        />
      ) : null}

      {writingSnapshotDialogOpen ? (
        <WritingSnapshotDialog
          snapshot={editingWritingSnapshot}
          onClose={() => {
            setWritingSnapshotDialogOpen(false)
            setEditingWritingSnapshot(null)
          }}
          onSave={saveWritingSnapshot}
          onDelete={deleteWritingSnapshot}
        />
      ) : null}

      {teacherCommentDialogOpen ? (
        <TeacherCommentDialog
          comment={editingTeacherComment}
          sections={teacherCommentSectionOptions}
          onClose={() => {
            setTeacherCommentDialogOpen(false)
            setEditingTeacherComment(null)
          }}
          onSave={saveTeacherComment}
          onDelete={deleteTeacherComment}
        />
      ) : null}

      {codingDialogOpen && coding ? (
        <CodingConditionsDialog
          response={coding}
          onLoadAccommodationOptions={async () => (await fetchCurrentCoding()).accommodationOptions}
          onClose={() => setCodingDialogOpen(false)}
          onSave={saveCoding}
        />
      ) : null}

      {interventionDialogOpen ? (
        <InterventionDialog
          intervention={editingIntervention}
          options={interventionOptions}
          optionsLoading={interventionOptionsLoading}
          optionsError={interventionOptionsError}
          onRetryOptions={() => void loadInterventionOptions().catch(() => undefined)}
          onClose={() => {
            setInterventionDialogOpen(false)
            setEditingIntervention(null)
          }}
          onSave={saveIntervention}
          onDelete={deleteIntervention}
        />
      ) : null}
    </section>
  )
}

function DocumentManagementPanel({
  id,
  documents,
  loading,
  error,
  selectedDocumentId,
  onSelect,
  onRefresh,
  onClose,
  contentUrl,
  signatureState,
  onRequestSignatures,
  uploadUrl,
  onUploaded,
}: {
  id: string
  documents: StudentPlanDocument[]
  loading: boolean
  error: string | null
  selectedDocumentId: string | null
  onSelect: (documentId: string | null) => void
  onRefresh: () => void
  onClose: () => void
  contentUrl: (documentId: string, download: boolean) => string
  signatureState: StudentPlanSignaturesResponse | null
  onRequestSignatures: () => void
  uploadUrl: string
  onUploaded: (document: StudentPlanDocument) => void
}) {
  const [uploadOpen, setUploadOpen] = useState(false)
  const [uploadNotice, setUploadNotice] = useState('')
  const [documentFilter, setDocumentFilter] = useState<PlanDocumentFilter>('all')
  const filteredDocuments = filterPlanDocuments(documents, documentFilter)
  useEffect(() => {
    if (!uploadNotice) return
    const timer = window.setTimeout(() => setUploadNotice(''), 5000)
    return () => window.clearTimeout(timer)
  }, [uploadNotice])
  const selectedDocument = documents.find((document) => document.id === selectedDocumentId) ?? null
  const isPdf = selectedDocument?.mimeType.toLowerCase() === 'application/pdf'
  const signatureSendDisabledReason = signatureState?.envelope?.hasIncompleteEnvelope
    ? 'A signature request is already in progress. Check its status or contact a System Admin if the saved envelope is incorrect.'
    : !signatureState ? 'Signature request eligibility has not been loaded.'
      : !signatureState.canSendForSignature ? signatureState.signatureReadinessIssues.join(' ') : undefined
  const selectedDocumentDownloadUrl = selectedDocument
    ? isPdf ? `https://fvsdef.crm3.dynamics.com/WebResources/fvsd_ippnotedownload?data=${encodeURIComponent(selectedDocument.id.replaceAll('{', '').replaceAll('}', '').trim())}`
      : contentUrl(selectedDocument.id, true)
    : null

  return (
    <aside id={id} className="ipp-documents-panel ipp-no-print" aria-label="Document Management">
      <header>
        <div>
          <span>Annual plan files</span>
          <h3>{selectedDocument ? selectedDocument.fileName : 'Document Management'}</h3>
        </div>
        <Button variant="ghost" size="small" aria-label="Close Document Management" icon={<X size={16} aria-hidden="true" />} onClick={onClose} />
        {uploadNotice ? <Notice tone="success" className="ipp-document-upload-notice" action={
          <Button variant="ghost" size="small" aria-label="Dismiss upload notification" icon={<X size={16} />} onClick={() => setUploadNotice('')} />
        }>{uploadNotice}</Notice> : null}
      </header>

      <div className={`ipp-documents-panel-body${selectedDocument ? '' : ' ipp-document-management-list'}`}>
        {!selectedDocument ? <div className="ipp-document-filter" role="group" aria-label="Filter documents">
          <label htmlFor={`${id}-filter`}>Show</label>
          <select id={`${id}-filter`} value={documentFilter} onChange={event => setDocumentFilter(event.target.value as PlanDocumentFilter)}>
            {planDocumentCategories.map(category => <option key={category.value} value={category.value}>
              {category.label} ({filterPlanDocuments(documents, category.value).length})
            </option>)}
          </select>
        </div> : null}
        {selectedDocument ? (
          <div className="ipp-document-viewer">
            <div className="ipp-document-viewer-toolbar">
              <Button variant="secondary" size="small" icon={<ArrowLeft size={16} aria-hidden="true" />} onClick={() => onSelect(null)}>All documents</Button>
              <span>{selectedDocument.fileName}</span>
            </div>
            {isPdf ? <iframe
              src={contentUrl(selectedDocument.id, false)}
              title={`Preview ${selectedDocument.fileName}`}
            /> : <div className="ipp-documents-state ipp-document-download-state">
              <DocumentFileIcon fileName={selectedDocument.fileName} mimeType={selectedDocument.mimeType} />
              <strong>{selectedDocument.title || selectedDocument.fileName}</strong>
              {selectedDocument.description ? <span>{selectedDocument.description}</span> : null}
              <span>Download this document to open it in its application.</span>
            </div>}
          </div>
        ) : loading ? (
          <div className="ipp-documents-state"><RefreshCw className="spin" size={22} /><strong>Loading documents…</strong></div>
        ) : error ? (
          <div className="ipp-documents-state error">
            <CircleAlert size={22} />
            <strong>Documents could not be loaded.</strong>
            <span>{error}</span>
            <Button variant="secondary" size="small" icon={<RefreshCw size={16} aria-hidden="true" />} onClick={onRefresh}>Try again</Button>
          </div>
        ) : filteredDocuments.length === 0 ? (
          <div className="ipp-documents-state">
            <Files size={25} />
            <strong>{documents.length ? 'No documents match this filter' : 'No documents yet'}</strong>
            <span>{documents.length ? 'Choose another document category to see the other files.' : 'Upload a document or save a composed plan to see it here.'}</span>
          </div>
        ) : (
          <div className="ipp-document-gallery" role="list">
            {filteredDocuments.map((document) => (
              <button
                type="button"
                className="ipp-document-card"
                key={document.id}
                onClick={() => onSelect(document.id)}
                role="listitem"
              >
                <DocumentFileIcon fileName={document.fileName} mimeType={document.mimeType} />
                <span className="ipp-document-card-copy">
                  <strong>{document.fileName}</strong>
                  <small>{planDocumentKindLabel(document)}</small>
                  {document.title && document.title !== document.fileName && document.title !== document.fileName.replace(/\.[^.]+$/, '') ? <span>{document.title}</span> : null}
                  {document.description ? <span>{document.description}</span> : null}
                </span>
              </button>
            ))}
          </div>
        )}
      </div>

      <footer>
        {selectedDocument ? (
          <>
          <a
            className="ui-button ui-button--primary ui-button--small"
            href={selectedDocumentDownloadUrl ?? undefined}
            target="_blank"
            rel="noreferrer"
          >
            <Download size={16} /> {isPdf ? 'Download PDF' : 'Download document'}
          </a>
          {isPdf ? <Button variant="primary" size="small" disabled={!signatureState?.canSendForSignature}
            onClick={onRequestSignatures}
            title={signatureSendDisabledReason}
            icon={<Signature size={16} aria-hidden="true" />}>Get Signatures</Button> : null}
          </>
        ) : null}
        <Button variant="primary" size="small" icon={<Upload size={16} />} onClick={() => setUploadOpen(true)}>Upload Document</Button>
        <Button variant="secondary" size="small" onClick={onClose}>Close</Button>
      </footer>
      {uploadOpen ? <StudentPlanDocumentUpload endpoint={uploadUrl} onClose={() => setUploadOpen(false)} onSaved={document => {
        onUploaded(document); setDocumentFilter('uploaded'); setUploadOpen(false); setUploadNotice(`Uploaded ${document.fileName}.`)
      }} /> : null}
    </aside>
  )
}

function DocumentFileIcon({ fileName, mimeType }: { fileName: string; mimeType: string }) {
  const extension = fileName.split('.').pop()?.toLowerCase()
  const type = mimeType === 'application/pdf' || extension === 'pdf'
    ? 'pdf'
    : extension === 'doc' || extension === 'docx'
      ? 'word'
      : extension === 'xls' || extension === 'xlsx'
        ? 'excel'
        : 'file'
  const label = type === 'pdf' ? 'PDF' : type === 'word' ? 'DOC' : type === 'excel' ? 'XLS' : 'FILE'

  return (
    <span className={`ipp-document-card-icon ${type}`} aria-label={`${label} document`}>
      <svg viewBox="0 0 32 40" aria-hidden="true">
        <path d="M6 1.5h13l7 7V38.5H6z" />
        <path d="M19 1.5v7h7" />
      </svg>
      <span>{label}</span>
    </span>
  )
}

function PlanSectionHeader({ title, titleId, description, icon, action }: {
  title: string
  titleId?: string
  description: string
  icon: ReactNode
  action?: ReactNode
}) {
  return (
    <header className="ipp-section-header">
      <div className="ipp-active-module-icon">{icon}</div>
      <div className="ipp-section-header-copy">
        <h3 id={titleId}>{title}</h3>
        {description ? <p>{description}</p> : null}
      </div>
      {action ? <div className="ipp-section-header-actions ipp-no-print">{action}</div> : null}
    </header>
  )
}

function StudentDetailsDocument({ context, details, onUpdateAttendance, onUpdateConsentSupport }: {
  context: IppPreviewContext
  details?: StudentPlanDetails
  onUpdateAttendance: () => void
  onUpdateConsentSupport: () => void
}) {
  const display = (value?: string | null) => value?.trim() || '—'
  const rows = [
    ['Student Name', context.studentName, 'ASN', context.studentAsn],
    ['Student Grade', details?.gradeAtPlan ?? context.grade, 'School', details?.schoolAtPlan ?? context.schoolName],
    ['School Year', details?.schoolYear ?? context.schoolYear, 'Course', details?.courseName ?? context.courseName],
    ['Teacher', details?.teacherAtPlan ?? context.teacherName, 'Principal', details?.principalAtPlan],
  ]

  return (
    <div className="ipp-module-document-body ipp-student-details-document">
      <dl className="ipp-student-detail-rows">
        {rows.map(([leftLabel, leftValue, rightLabel, rightValue]) => (
          <div className="ipp-student-detail-row" key={leftLabel}>
            <dt>{leftLabel}</dt><dd>{display(leftValue)}</dd>
            <dt>{rightLabel}</dt><dd>{display(rightValue)}</dd>
          </div>
        ))}
      </dl>
      <section className="ipp-attendance" aria-labelledby="ipp-consent-support-title">
        <div className="ipp-attendance-heading">
          <h4 id="ipp-consent-support-title">Consent and Support</h4>
          <Button variant="secondary" size="small" className="ipp-no-print" icon={<PencilLine size={16} aria-hidden="true" />} onClick={onUpdateConsentSupport}>
            Update Consent and Support
          </Button>
        </div>
        <dl className="ipp-student-detail-rows">
          <div className="ipp-student-detail-row">
            <dt>Parent or guardian consent</dt><dd>{details?.parentalGuardianConsent == null ? '—' : details.parentalGuardianConsent ? 'Yes' : 'No'}</dd>
            <dt>Behaviour support plan in place</dt><dd>{details?.behaviourSupportPlanInPlace == null ? '—' : details.behaviourSupportPlanInPlace ? 'Yes' : 'No'}</dd>
          </div>
        </dl>
      </section>
      <section className="ipp-attendance" aria-labelledby="ipp-attendance-title">
        <div className="ipp-attendance-heading">
          <h4 id="ipp-attendance-title">Attendance</h4>
          <Button variant="secondary" size="small" className="ipp-no-print" icon={<PencilLine size={16} aria-hidden="true" />} onClick={onUpdateAttendance}>
            Update Attendance
          </Button>
        </div>
        <div className="ipp-attendance-grid">
          <div><span>Fall</span><strong>{formatAttendance(details?.fallAttendance)}</strong></div>
          <div><span>Winter</span><strong>{formatAttendance(details?.winterAttendance)}</strong></div>
          <div><span>Spring</span><strong>{formatAttendance(details?.springAttendance)}</strong></div>
        </div>
      </section>
      <footer className="ipp-module-last-updated">Last Updated: {formatPlanDate(details?.modifiedOn)}</footer>
    </div>
  )
}

function CodingConditionsDocument({ response, loading, error }: {
  response: StudentPlanCodingResponse | null
  loading: boolean
  error: string | null
}) {
  const disclosureId = useId()
  const [details, setDetails] = useState<Set<string>>(() => new Set())
  const [additionalOpen, setAdditionalOpen] = useState(false)
  const additionalGroups = response?.additionalGroups.filter(group => group.categoryName || group.categoryId || group.conditions.length || plainTextFromHtml(group.observations)) ?? []
  const hasPrimary = Boolean(response?.primary.categoryName || response?.primary.categoryId || response?.primary.conditions.length || plainTextFromHtml(response?.primary.observations))

  function toggleDetails(key: string) {
    setDetails(current => {
      const next = new Set(current)
      if (next.has(key)) next.delete(key)
      else next.add(key)
      return next
    })
  }
  function toggleAdditional() {
    if (additionalOpen) setDetails(current => {
      const next = new Set(current)
      additionalGroups.forEach(group => next.delete(group.key))
      return next
    })
    setAdditionalOpen(value => !value)
  }
  function codingLabel(group: StudentPlanCodingGroup) {
    const option = response?.categories.find(option => option.id === group.categoryId)
    const name = group.categoryName || option?.name || 'Not recorded'
    return /^Code\s+\d+\s*:/i.test(name) || !option?.code?.trim() ? name : `Code ${option.code.trim()}: ${name}`
  }
  function detailsButton(group: StudentPlanCodingGroup) {
    return <Button variant="secondary" size="small" icon={<Eye size={16} />} aria-label={`${details.has(group.key) ? 'Hide' : 'View'} details for ${group.title}`} aria-expanded={details.has(group.key)} aria-controls={`${disclosureId}-${group.key}`} onClick={() => toggleDetails(group.key)}>{details.has(group.key) ? 'Hide details' : 'View details'}</Button>
  }
  function summary(group: StudentPlanCodingGroup) {
    return <div className="ipp-coding-card-summary">
      <strong className="ipp-coding-card-field-label">Coding</strong>
      <p>{codingLabel(group)}</p>
      <div className="ipp-coding-card-meta"><span>{group.conditions.length} {group.conditions.length === 1 ? 'condition' : 'conditions'}</span>{plainTextFromHtml(group.observations) ? <span>Goals recorded</span> : null}</div>
    </div>
  }
  function codingDetails(group: StudentPlanCodingGroup) {
    return <div className="ipp-coding-card-details" id={`${disclosureId}-${group.key}`} hidden={!details.has(group.key)}>
      <section><h6>Conditions</h6>{group.conditions.length ? <ul>{group.conditions.map(name => <li key={name}>{name}</li>)}</ul> : <p>Not recorded</p>}</section>
      {plainTextFromHtml(group.observations) ? <section><h6>Goals</h6><p>{plainTextFromHtml(group.observations)}</p></section> : null}
    </div>
  }

  return <div className="ipp-module-document-body ipp-coding-document">
    {loading ? <div className="ipp-module-content-placeholder"><RefreshCw className="spin" size={20} /><span>Loading student coding and conditions…</span></div>
      : error ? <div className="error-banner" role="alert"><CircleAlert size={18} />{error}</div>
      : response ? <>
        <div className="ipp-coding-card-toolbar"><span>{hasPrimary ? '1 primary code' : 'No primary code'} · {additionalGroups.length} additional {additionalGroups.length === 1 ? 'code' : 'codes'} · {response.accommodations.length} {response.accommodations.length === 1 ? 'accommodation' : 'accommodations'}</span></div>
        <section className="ipp-coding-card ipp-coding-primary-card" aria-label="Primary SPED coding and accommodations">
          <header className="ipp-coding-card-header"><div><span className="ipp-coding-card-code" aria-hidden="true">SPED</span><h4>{response.primary.title}</h4></div>{detailsButton(response.primary)}</header>
          {summary(response.primary)}
          {codingDetails(response.primary)}
          {!hasPrimary ? <p className="ipp-coding-primary-empty">The primary SPED category is synchronized from Student Details.</p> : null}
          <section className="ipp-coding-card-accommodations" aria-labelledby={`${disclosureId}-accommodations`}>
            <h5 id={`${disclosureId}-accommodations`}>Accommodations</h5>
            {response.accommodations.length ? <ul>{response.accommodations.map(name => <li key={name}>{name}</li>)}</ul> : <p>Not recorded</p>}
          </section>
          <div className="ipp-coding-additional-heading"><Button variant="ghost" size="small" icon={additionalOpen ? <ChevronUp size={16} /> : <ChevronDown size={16} />} aria-expanded={additionalOpen} aria-controls={`${disclosureId}-additional`} disabled={!additionalGroups.length} onClick={toggleAdditional}>{additionalOpen ? 'Hide' : 'Show'} additional coding ({additionalGroups.length})</Button></div>
          <div className="ipp-coding-additional-region" id={`${disclosureId}-additional`} hidden={!additionalOpen}>
            <div className="ipp-coding-card-list">{additionalGroups.map(group => <section className="ipp-coding-card ipp-coding-additional-card" key={group.key} aria-label={group.title}>
              <header className="ipp-coding-card-header"><h5>{group.title}</h5>{detailsButton(group)}</header>
              {summary(group)}
              {codingDetails(group)}
            </section>)}</div>
          </div>
        </section>
      </> : null}
  </div>
}

type CodingEditorGroup = {
  categoryId: string
  conditions: string[]
  observations: string
}

function CodingConditionsDialog({ response, onClose, onSave, onLoadAccommodationOptions }: {
  response: StudentPlanCodingResponse
  onLoadAccommodationOptions: () => Promise<StudentPlanAccommodationOption[]>
  onClose: () => void
  onSave: (command: StudentPlanCodingCommand) => Promise<void>
}) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const [primaryConditions, setPrimaryConditions] = useState([...response.primary.conditions])
  const [groups, setGroups] = useState<CodingEditorGroup[]>(() => [0, 1, 2, 3].map((index) => {
    const group = response.additionalGroups[index]
    return {
      categoryId: group?.categoryId ?? '',
      conditions: [...(group?.conditions ?? [])],
      observations: plainTextFromHtml(group?.observations),
    }
  }))
  const [accommodations, setAccommodations] = useState<string[]>(response.accommodations ?? [])
  const [picker, setPicker] = useState<'primary' | 'accommodations' | number | null>(null)
  const [pickerSearch, setPickerSearch] = useState('')
  const pickerId = useId()
  const pickerCloseRef = useRef<HTMLButtonElement>(null)
  const pickerTriggerRef = useRef<HTMLButtonElement | null>(null)
  const openPicker = (target: 'primary' | 'accommodations' | number, trigger: HTMLButtonElement) => {
    pickerTriggerRef.current = trigger
    setPickerSearch('')
    setPicker(target)
    if (target === 'accommodations') void refreshAccommodationOptions()
  }
  const closePicker = () => {
    setPicker(null)
    requestAnimationFrame(() => pickerTriggerRef.current?.focus({ preventScroll: true }))
  }
  useEffect(() => {
    if (picker !== null) pickerCloseRef.current?.focus({ preventScroll: true })
  }, [picker])
  const [loadedAccommodationOptions, setLoadedAccommodationOptions] = useState(response.accommodationOptions ?? [])
  const [accommodationOptionsLoading, setAccommodationOptionsLoading] = useState(false)
  const [accommodationOptionsError, setAccommodationOptionsError] = useState<string | null>(null)
  const refreshAccommodationOptions = async () => {
    setAccommodationOptionsLoading(true)
    setAccommodationOptionsError(null)
    try {
      setLoadedAccommodationOptions(await onLoadAccommodationOptions())
    } catch (error) {
      setAccommodationOptionsError(error instanceof Error ? error.message : 'Accommodation choices could not be loaded.')
    } finally {
      setAccommodationOptionsLoading(false)
    }
  }
  const accommodationOptions = [...loadedAccommodationOptions]
  for (const name of response.accommodations ?? []) {
    if (!accommodationOptions.some((option) => option.name.toLocaleLowerCase() === name.toLocaleLowerCase())) accommodationOptions.push({ id: name, name, category: 'Previously selected' })
  }
  const visibleAccommodations = accommodationOptions.filter((option) => `${option.category} ${option.name}`.toLocaleLowerCase().includes(pickerSearch.trim().toLocaleLowerCase()))
  const accommodationCategories = [...new Set(visibleAccommodations.map((option) => option.category))].sort((a, b) => a.localeCompare(b))
  const [saving, setSaving] = useState(false)
  const [dialogError, setDialogError] = useState<string | null>(null)

  useEffect(() => {
    const dialog = dialogRef.current
    if (dialog && !dialog.open) dialog.showModal()
  }, [])

  const conditionOptions = (categoryId: string | null | undefined, categoryName?: string | null, retained: string[] = []) => {
    const options = response.conditionOptions.filter((condition) => categoryId
      ? condition.categoryId === categoryId
      : condition.categoryName.localeCompare(categoryName ?? '', undefined, { sensitivity: 'accent' }) === 0)
    const names = new Set(options.map((condition) => condition.name))
    const merged = [...options]
    for (const name of retained) {
      if (!names.has(name)) merged.push({ id: name, categoryId, categoryName: categoryName ?? '', name, details: null })
    }
    return merged
  }

  const highestAdditionalIndex = groups.reduce((highest, group, index) => group.categoryId ? index : highest, -1)
  const codingSelectRefs = useRef<Array<HTMLSelectElement | null>>([])
  const removeAdditionalCoding = (index: number) => {
    if (saving || index !== highestAdditionalIndex) return
    setGroups((current) => current.some((group, groupIndex) => groupIndex > index && group.categoryId)
      ? current
      : current.map((group, groupIndex) => groupIndex === index ? { categoryId: '', conditions: [], observations: '' } : group))
    if (picker === index) setPicker(null)
    requestAnimationFrame(() => codingSelectRefs.current[index]?.focus({ preventScroll: true }))
  }

  const togglePrimaryCondition = (name: string) => {
    setPrimaryConditions((current) => current.includes(name)
      ? current.filter((condition) => condition !== name)
      : [...current, name])
  }

  const updateGroup = (index: number, update: Partial<CodingEditorGroup>) => {
    setGroups((current) => current.map((group, groupIndex) => groupIndex === index ? { ...group, ...update } : group))
  }

  const toggleGroupCondition = (index: number, name: string) => {
    const current = groups[index]
    updateGroup(index, {
      conditions: current.conditions.includes(name)
        ? current.conditions.filter((condition) => condition !== name)
        : [...current.conditions, name],
    })
  }

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setDialogError(null)
    const commandGroup = (group: CodingEditorGroup): StudentPlanCodingGroupCommand => ({
      categoryId: group.categoryId || null,
      conditions: group.categoryId ? group.conditions : [],
      observations: group.categoryId && group.observations.trim() ? group.observations.trim() : null,
    })
    try {
      setSaving(true)
      await onSave({
        primaryConditions,
        accommodations,
        additionalOne: commandGroup(groups[0]),
        additionalTwo: commandGroup(groups[1]),
        additionalThree: commandGroup(groups[2]),
        additionalFour: commandGroup(groups[3]),
      })
      dialogRef.current?.close()
      onClose()
    } catch (requestError) {
      setDialogError(requestError instanceof Error
        ? requestError.message
        : 'Student coding and conditions could not be updated.')
    } finally {
      setSaving(false)
    }
  }

  const close = () => {
    if (saving) return
    dialogRef.current?.close()
    onClose()
  }

  const renderSelectedConditions = (target: 'primary' | number, selected: string[], hasOptions: boolean, label: string) => (
    <div className="ipp-coding-selection">
      <div className="ipp-coding-selection-heading">
        <span className="ipp-coding-field-label">{label}</span>
        {hasOptions ? <Button variant="secondary" size="small" icon={<ListChecks size={16} aria-hidden="true" />} aria-label={target === 'primary' ? 'Choose primary conditions' : `Choose additional conditions ${target + 1}`} aria-expanded={picker === target} aria-controls={picker === target ? pickerId : undefined} onClick={(event) => openPicker(target, event.currentTarget)} disabled={saving}>Choose conditions</Button> : null}
      </div>
      {selected.length ? <ul className="ipp-coding-selected-names">{selected.map((name) => <li key={name}>{name}</li>)}</ul> : <p className="ipp-coding-picker-hint">No conditions selected.</p>}
    </div>
  )
  const pickerGroup = typeof picker === 'number' ? groups[picker] : null
  const pickerCategory = pickerGroup ? response.categories.find((category) => category.id === pickerGroup.categoryId) : null
  const pickerConditions = picker === 'primary'
    ? conditionOptions(response.primary.categoryId, response.primary.categoryName, primaryConditions)
    : pickerGroup ? conditionOptions(pickerGroup.categoryId, pickerCategory?.name, pickerGroup.conditions) : []
  const selectedConditions = picker === 'primary' ? primaryConditions : pickerGroup?.conditions ?? []
  const visibleConditions = pickerConditions.filter((condition) => `${condition.name} ${plainTextFromHtml(condition.details)}`.toLocaleLowerCase().includes(pickerSearch.trim().toLocaleLowerCase()))
  const pickerTitle = picker === 'accommodations' ? 'Choose accommodations' : picker === 'primary' ? 'Primary SPED conditions' : `${typeof picker === 'number' ? ['1st', '2nd', '3rd', '4th'][picker] : ''} additional SPED conditions`

  return (
    <dialog
      ref={dialogRef}
      className={`ipp-attendance-dialog ipp-coding-dialog${picker !== null ? ' has-picker' : ''}`}
      aria-labelledby="ipp-coding-dialog-title"
      onCancel={(event) => {
        event.preventDefault()
        if (saving) return
        if (picker !== null) closePicker()
        else close()
      }}
    >
      <form method="dialog" onSubmit={(event) => void submit(event)}>
        <header>
          <div>
            <span>Student Conditions and Coding</span>
            <h2 id="ipp-coding-dialog-title">Update coding and conditions</h2>
          </div>
          <Button variant="ghost" size="small" className="ipp-button-on-dark" type="button" aria-label="Close coding and conditions form" onClick={close} disabled={saving}><X size={16} /></Button>
        </header>
        <div className="ipp-coding-dialog-layout">
        <div className="ipp-attendance-dialog-body ipp-coding-dialog-body">
          <p>The primary category is synchronized from Student Details. Select its conditions and add up to four additional SPED coding groups.</p>
          {dialogError ? <div className="error-banner" role="alert"><CircleAlert size={18} />{dialogError}</div> : null}

          <section className="ipp-coding-editor-group">
            <div className="ipp-coding-editor-heading"><strong>Primary SPED coding</strong><span>{response.primary.categoryName ?? 'Not recorded'}</span></div>
            {renderSelectedConditions('primary', primaryConditions, Boolean(response.primary.categoryName) && conditionOptions(response.primary.categoryId, response.primary.categoryName).length > 0, 'Conditions')}
          </section>

          <div className="ipp-coding-additional-grid">
          {groups.map((group, index) => {
            if (index > 0 && !groups[index - 1].categoryId && !group.categoryId) return null
            const category = response.categories.find((item) => item.id === group.categoryId)
            return (
              <section className="ipp-coding-editor-group" key={index}>
                <div className="ipp-coding-editor-heading">
                  <strong>{['1st', '2nd', '3rd', '4th'][index]} additional SPED coding</strong>
                  {group.categoryId ? <span>{group.conditions.length} conditions selected</span> : null}
                </div>
                <label className="ipp-coding-category-field">
                  <span>Coding</span>
                  <select
                    ref={(element) => { codingSelectRefs.current[index] = element }}
                    value={group.categoryId}
                    disabled={saving}
                    onChange={(event) => {
                      const categoryId = event.target.value
                      if (!categoryId) return
                      setPicker(null)
                      updateGroup(index, { categoryId, conditions: [] })
                    }}
                  >
                    <option value="" disabled>Select coding</option>
                    {response.categories.map((option) => <option value={option.id} key={option.id}>{/^Code\s+\d+\s*:/i.test(option.name) || !option.code?.trim() ? option.name : `Code ${option.code.trim()}: ${option.name}`}</option>)}
                  </select>
                </label>
                {group.categoryId ? (
                  <>
                    {renderSelectedConditions(index, group.conditions, conditionOptions(group.categoryId, category?.name).length > 0, 'Conditions')}
                    <label className="ipp-coding-observations-field">
                      <span>Goals</span>
                      <textarea
                        rows={4}
                        value={group.observations}
                        disabled={saving}
                        onChange={(event) => updateGroup(index, { observations: event.target.value })}
                      />
                    </label>
                    {index === highestAdditionalIndex ? (
                      <Button variant="danger-soft" size="small" className="ipp-coding-remove" icon={<Trash2 size={16} aria-hidden="true" />} aria-label={`Remove additional coding ${index + 1}`} onClick={() => removeAdditionalCoding(index)} disabled={saving}>
                        Remove coding
                      </Button>
                    ) : null}
                  </>
                ) : null}
              </section>
            )
          })}
          </div>
          <section className="ipp-coding-editor-group" aria-labelledby="ipp-accommodation-picker-title">
            <div className="ipp-coding-selection-heading">
              <strong id="ipp-accommodation-picker-title">Accommodations</strong>
              <Button variant="secondary" size="small" icon={<ListChecks size={16} aria-hidden="true" />} aria-expanded={picker === 'accommodations'} aria-controls={picker === 'accommodations' ? pickerId : undefined} onClick={(event) => openPicker('accommodations', event.currentTarget)} disabled={saving}>Choose accommodations</Button>
            </div>
            {accommodations.length ? <ul className="ipp-coding-selected-names">{accommodations.map((name) => <li key={name}>{name}</li>)}</ul> : <p className="ipp-coding-picker-hint">No accommodations selected.</p>}
          </section>
        </div>
        {picker !== null ? (
          <aside id={pickerId} className="ipp-coding-picker-rail" aria-labelledby={`${pickerId}-title`}>
            <header>
              <div><h3 id={`${pickerId}-title`}>{pickerTitle}</h3><p>{picker === 'accommodations' ? 'Tick or untick accommodations to update the selected names.' : 'Tick or untick conditions to update the selected names.'}</p></div>
              <Button ref={pickerCloseRef} variant="ghost" size="small" className="ipp-button-on-dark" icon={<X size={16} aria-hidden="true" />} aria-label="Close selection picker" onClick={closePicker} disabled={saving} />
            </header>
            <div className="ipp-coding-picker-search">
              <label className="ipp-coding-category-field"><span>Search {picker === 'accommodations' ? 'accommodations' : 'conditions'}</span><input type="search" value={pickerSearch} onChange={(event) => setPickerSearch(event.target.value)} onKeyDown={(event) => { if (event.key === 'Enter') event.preventDefault() }} disabled={saving} /></label>
            </div>
            <div className="ipp-coding-picker-options">
              {picker === 'accommodations' && accommodationOptionsLoading ? <p className="ipp-coding-picker-hint" role="status">Loading accommodation choices…</p> : null}
              {picker === 'accommodations' && accommodationOptionsError ? <div className="error-banner" role="alert">{accommodationOptionsError}<Button variant="secondary" size="small" onClick={() => void refreshAccommodationOptions()} disabled={accommodationOptionsLoading}>Retry</Button></div> : null}
              {picker === 'accommodations' ? accommodationCategories.map((category) => (
                <fieldset className="ipp-accommodation-options-group" key={category}>
                  <legend>{category}</legend>
                  <div className="ipp-coding-condition-options">
                    {visibleAccommodations.filter((option) => option.category === category).sort((a, b) => a.name.localeCompare(b.name)).map((option) => (
                      <label key={option.id} className={accommodations.some((name) => name.toLocaleLowerCase() === option.name.toLocaleLowerCase()) ? 'is-selected' : undefined}><input type="checkbox" checked={accommodations.some((name) => name.toLocaleLowerCase() === option.name.toLocaleLowerCase())} onChange={() => setAccommodations((current) => current.some((name) => name.toLocaleLowerCase() === option.name.toLocaleLowerCase()) ? current.filter((name) => name.toLocaleLowerCase() !== option.name.toLocaleLowerCase()) : [...current, option.name])} disabled={saving} /><span><strong>{option.name}</strong></span></label>
                    ))}
                  </div>
                </fieldset>
              )) : <div className="ipp-coding-condition-options">
                {visibleConditions.map((condition) => (
                  <label key={`${condition.id}-${condition.name}`} className={selectedConditions.includes(condition.name) ? 'is-selected' : undefined}>
                    <input type="checkbox" checked={selectedConditions.includes(condition.name)} onChange={() => picker === 'primary' ? togglePrimaryCondition(condition.name) : typeof picker === 'number' && toggleGroupCondition(picker, condition.name)} disabled={saving} />
                    <span><strong>{condition.name}</strong>{condition.details ? <small>{plainTextFromHtml(condition.details)}</small> : null}</span>
                  </label>
                ))}
              </div>}
              {(picker === 'accommodations' ? visibleAccommodations.length : visibleConditions.length) === 0 && !(picker === 'accommodations' && (accommodationOptionsLoading || accommodationOptionsError)) ? <p className="ipp-coding-no-conditions">{picker === 'accommodations' && !pickerSearch.trim() ? 'No active accommodations are available in SPED Accommodation.' : 'No matching options.'}</p> : null}
            </div>
            <div className="ipp-coding-picker-footer"><span>Selections are saved with the form.</span><Button variant="secondary" size="small" onClick={closePicker} disabled={saving}>Done</Button></div>
          </aside>
        ) : null}
        </div>
        <footer>
          <Button variant="secondary" size="small" type="button"  onClick={close} disabled={saving}>Cancel</Button>
          <Button variant="primary" size="small" type="submit"  disabled={saving}>
            {saving ? <RefreshCw className="spin" size={16} /> : <Save size={16} />}
            {saving ? 'Saving…' : 'Save coding and conditions'}
          </Button>
        </footer>
      </form>
    </dialog>
  )
}

function InterventionDialog({
  intervention,
  options,
  optionsLoading,
  optionsError,
  onRetryOptions,
  onClose,
  onSave,
  onDelete,
}: {
  intervention: StudentPlanIntervention | null
  options: StudentPlanInterventionOptionsResponse | null
  optionsLoading: boolean
  optionsError: string | null
  onRetryOptions: () => void
  onClose: () => void
  onSave: (command: StudentPlanInterventionCommand, intervention: StudentPlanIntervention | null) => Promise<void>
  onDelete: (intervention: StudentPlanIntervention) => Promise<void>
}) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const [curriculum, setCurriculum] = useState('')
  const [sourceTeacherSectionId, setSourceTeacherSectionId] = useState('')
  const [interventionTypeId, setInterventionTypeId] = useState(intervention?.interventionTypeId ?? '')
  const [dateStarted, setDateStarted] = useState(
    toPlanDateInput(intervention?.dateStarted) || new Date().toISOString().slice(0, 10),
  )
  const [interventionist, setInterventionist] = useState(intervention?.interventionist ?? '')
  const [dateWithdrawn, setDateWithdrawn] = useState(toPlanDateInput(intervention?.dateWithdrawn))
  const [withdrawnReason, setWithdrawnReason] = useState(
    intervention?.withdrawnReason?.toLocaleLowerCase().startsWith('complete')
      ? '1'
      : intervention?.withdrawnReason?.toLocaleLowerCase().startsWith('incomplete') ? '2' : '',
  )
  const [additionalInformation, setAdditionalInformation] = useState(intervention?.additionalInformation ?? '')
  const [saving, setSaving] = useState(false)
  const [deleting, setDeleting] = useState(false)
  const [dialogError, setDialogError] = useState<string | null>(null)
  const editing = intervention !== null

  useEffect(() => {
    const dialog = dialogRef.current
    if (dialog && !dialog.open) dialog.showModal()
  }, [])

  useEffect(() => {
    if (!intervention || interventionTypeId || !options) return
    const match = options.interventionTypes.find((option) =>
      option.name.toLocaleLowerCase() === intervention.interventionType.toLocaleLowerCase())
    if (match) setInterventionTypeId(match.id)
  }, [intervention, interventionTypeId, options])

  const visibleSections = options?.studentSections.filter((section) => section.curriculum === curriculum) ?? []
  const visibleTypes = options?.interventionTypes.filter((type) =>
    !options.requiresSourceSection || !curriculum || type.curriculum === curriculum) ?? []
  const selectedType = options?.interventionTypes.find((type) => type.id === interventionTypeId)
  const selectedSection = options?.studentSections.find((section) => section.teacherSectionId === sourceTeacherSectionId)
  const currentInterventionistMissing = Boolean(interventionist)
    && !options?.interventionists.some((option) => option.name === interventionist)

  const close = () => {
    if (saving || deleting) return
    dialogRef.current?.close()
    onClose()
  }

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setDialogError(null)
    try {
      if (!interventionTypeId) throw new Error('Select an Intervention Type.')
      if (!dateStarted) throw new Error('Enter a Date Started.')
      if (!editing && options?.requiresSourceSection && !sourceTeacherSectionId) {
        throw new Error('Select the student\'s Curriculum and Student Section.')
      }
      if (dateWithdrawn && dateWithdrawn < dateStarted) {
        throw new Error('Date Withdrawn cannot be before Date Started.')
      }
      if (dateWithdrawn && !withdrawnReason) {
        throw new Error('Select Completed or Incomplete when a Date Withdrawn is entered.')
      }

      setSaving(true)
      await onSave({
        interventionTypeId,
        dateStarted,
        interventionist: interventionist.trim() || null,
        dateWithdrawn: dateWithdrawn || null,
        withdrawnReason: dateWithdrawn && withdrawnReason ? Number(withdrawnReason) : null,
        additionalInformation: additionalInformation.trim() || null,
        sourceTeacherSectionId: !editing && options?.requiresSourceSection ? sourceTeacherSectionId : null,
      }, intervention)
      dialogRef.current?.close()
      onClose()
    } catch (requestError) {
      setDialogError(requestError instanceof Error ? requestError.message : 'The intervention could not be saved.')
    } finally {
      setSaving(false)
    }
  }

  const remove = async () => {
    if (!intervention || !window.confirm(`Delete ${intervention.interventionType} from this annual plan?`)) return
    setDialogError(null)
    setDeleting(true)
    try {
      await onDelete(intervention)
      dialogRef.current?.close()
      onClose()
    } catch (requestError) {
      setDialogError(requestError instanceof Error ? requestError.message : 'The intervention could not be deleted.')
    } finally {
      setDeleting(false)
    }
  }

  return (
    <dialog
      ref={dialogRef}
      className="ipp-attendance-dialog ipp-intervention-dialog ipp-intervention-editor"
      aria-labelledby="ipp-intervention-dialog-title"
      onCancel={(event) => { event.preventDefault(); close() }}
    >
      <form method="dialog" onSubmit={(event) => void submit(event)}>
        <header>
          <div>
            <span>Intervention Focus</span>
            <h2 id="ipp-intervention-dialog-title">{editing ? 'Update intervention' : 'Add intervention'}</h2>
          </div>
          <Button variant="ghost" size="small" className="ipp-button-on-dark" type="button" aria-label="Close intervention form" onClick={close} disabled={saving || deleting}>
            <X size={16} />
          </Button>
        </header>
        <div className="ipp-attendance-dialog-body ipp-intervention-dialog-body">
          <p>{editing
            ? 'Update the intervention details or record its closure. The original class and curriculum context will remain unchanged.'
            : options?.requiresSourceSection
              ? 'Choose the curriculum and one of this student\'s matching sections. That section supplies the course and teacher context stored with the intervention.'
              : 'The selected Foundation section supplies the course and teacher context stored with this intervention.'}</p>

          {optionsLoading && !options ? (
            <div className="ipp-module-loading"><RefreshCw className="spin" size={18} />Loading intervention choices…</div>
          ) : optionsError && !options ? (
            <div className="error-banner" role="alert">
              <CircleAlert size={18} />
              <span>{optionsError}</span>
              <Button variant="secondary" size="small" type="button"  onClick={onRetryOptions}>Try again</Button>
            </div>
          ) : null}
          {dialogError ? <div className="error-banner" role="alert"><CircleAlert size={18} />{dialogError}</div> : null}

          {options ? (
            <div className="ipp-intervention-fields">
              {!editing && options.requiresSourceSection ? (
                <>
                  <label>
                    <span>Curriculum</span>
                    <select
                      value={curriculum}
                      required
                      onChange={(event) => {
                        setCurriculum(event.target.value)
                        setSourceTeacherSectionId('')
                        setInterventionTypeId('')
                      }}
                    >
                      <option value="">Select curriculum</option>
                      {options.curricula.map((option) => <option value={option} key={option}>{option}</option>)}
                    </select>
                  </label>
                  <label>
                    <span>Student section</span>
                    <select
                      value={sourceTeacherSectionId}
                      required
                      disabled={!curriculum}
                      onChange={(event) => setSourceTeacherSectionId(event.target.value)}
                    >
                      <option value="">Select course and teacher</option>
                      {visibleSections.map((section) => (
                        <option value={section.teacherSectionId} key={section.teacherSectionId}>
                          {section.courseName} · {section.teacherName}
                        </option>
                      ))}
                    </select>
                    {selectedSection ? <small>{selectedSection.sectionGroup} · {selectedSection.courseNumber || 'Course number not recorded'}</small> : null}
                  </label>
                </>
              ) : null}

              <label>
                <span>Intervention type</span>
                <select
                  value={interventionTypeId}
                  required
                  disabled={editing || (!editing && options.requiresSourceSection && !curriculum)}
                  onChange={(event) => setInterventionTypeId(event.target.value)}
                >
                  <option value="">Select intervention type</option>
                  {visibleTypes.map((type) => <option value={type.id} key={type.id}>{type.name}</option>)}
                </select>
                {editing && selectedType?.curriculum ? <small>{selectedType.curriculum}</small> : null}
              </label>

              <label>
                <span>Date started</span>
                <input type="date" value={dateStarted} required onChange={(event) => setDateStarted(event.target.value)} />
              </label>

              <label>
                <span>Interventionist</span>
                <select value={interventionist} onChange={(event) => setInterventionist(event.target.value)}>
                  <option value="">No interventionist selected</option>
                  {currentInterventionistMissing ? <option value={interventionist}>{interventionist}</option> : null}
                  {options.interventionists.map((option) => (
                    <option value={option.name} key={option.display}>{option.display}</option>
                  ))}
                </select>
              </label>

              <label>
                <span>Date withdrawn</span>
                <input
                  type="date"
                  value={dateWithdrawn}
                  min={dateStarted || undefined}
                  onChange={(event) => {
                    setDateWithdrawn(event.target.value)
                    if (!event.target.value) setWithdrawnReason('')
                  }}
                />
              </label>

              <label>
                <span>Withdrawal reason</span>
                <select value={withdrawnReason} disabled={!dateWithdrawn} required={Boolean(dateWithdrawn)} onChange={(event) => setWithdrawnReason(event.target.value)}>
                  <option value="">Select reason</option>
                  <option value="1">Completed</option>
                  <option value="2">Incomplete</option>
                </select>
              </label>

              <label className="full-width">
                <span>Additional information</span>
                <textarea value={additionalInformation} rows={5} onChange={(event) => setAdditionalInformation(event.target.value)} />
              </label>
            </div>
          ) : null}
        </div>
        <footer>
          {intervention ? (
            <Button variant="danger-soft" size="small" type="button"  onClick={() => void remove()} disabled={saving || deleting}>
              {deleting ? <RefreshCw className="spin" size={16} /> : <Trash2 size={16} />}
              {deleting ? 'Deleting…' : 'Delete'}
            </Button>
          ) : null}
          <span className="ipp-dialog-footer-spacer" />
          <Button variant="secondary" size="small" type="button"  onClick={close} disabled={saving || deleting}>Cancel</Button>
          <Button variant="primary" size="small" type="submit"  disabled={saving || deleting || !options}>
            {saving ? <RefreshCw className="spin" size={16} /> : <Save size={16} />}
            {saving ? 'Saving…' : editing ? 'Save intervention' : 'Add intervention'}
          </Button>
        </footer>
      </form>
    </dialog>
  )
}

function ConsentSupportDialog({ details, onClose, onSave }: {
  details: StudentPlanDetails
  onClose: () => void
  onSave: (command: StudentPlanConsentSupportCommand) => Promise<void>
}) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const [consent, setConsent] = useState(details.parentalGuardianConsent == null ? '' : String(details.parentalGuardianConsent))
  const [support, setSupport] = useState(details.behaviourSupportPlanInPlace == null ? '' : String(details.behaviourSupportPlanInPlace))
  const [saving, setSaving] = useState(false)
  const [dialogError, setDialogError] = useState<string | null>(null)

  useEffect(() => {
    if (dialogRef.current && !dialogRef.current.open) dialogRef.current.showModal()
  }, [])

  const close = () => {
    if (saving) return
    dialogRef.current?.close()
    onClose()
  }
  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    if (!consent || !support || saving) return
    setDialogError(null)
    setSaving(true)
    try {
      await onSave({ parentalGuardianConsent: consent === 'true', behaviourSupportPlanInPlace: support === 'true' })
      dialogRef.current?.close()
      onClose()
    } catch (error) {
      setDialogError(error instanceof Error ? error.message : 'Consent and support could not be updated.')
    } finally {
      setSaving(false)
    }
  }

  return (
    <dialog ref={dialogRef} className="ipp-attendance-dialog" aria-labelledby="ipp-consent-support-dialog-title" onCancel={(event) => { event.preventDefault(); close() }}>
      <form method="dialog" onSubmit={(event) => void submit(event)}>
        <header>
          <div><span>Student Details</span><h2 id="ipp-consent-support-dialog-title">Update consent and support</h2></div>
          <Button variant="ghost" size="small" className="ipp-button-on-dark" type="button" aria-label="Close consent and support form" onClick={close} disabled={saving} icon={<X size={16} />} />
        </header>
        <div className="ipp-attendance-dialog-body">
          <p>Update the consent and support recorded for this student’s plan.</p>
          {dialogError ? <div className="error-banner" role="alert"><CircleAlert size={18} />{dialogError}</div> : null}
          <div className="ipp-signature-fields">
            <label><span>Parent or guardian consent</span>
              <select required value={consent} onChange={(event) => setConsent(event.target.value)} disabled={saving}>
                <option value="" disabled>Select Yes or No</option><option value="true">Yes</option><option value="false">No</option>
              </select>
            </label>
            <label><span>Behaviour support plan in place</span>
              <select required value={support} onChange={(event) => setSupport(event.target.value)} disabled={saving}>
                <option value="" disabled>Select Yes or No</option><option value="true">Yes</option><option value="false">No</option>
              </select>
            </label>
          </div>
        </div>
        <footer>
          <Button variant="secondary" size="small" type="button" onClick={close} disabled={saving}>Cancel</Button>
          <Button variant="primary" size="small" type="submit" disabled={saving || !consent || !support} icon={saving ? <RefreshCw className="spin" size={16} /> : <Save size={16} />}>
            {saving ? 'Saving…' : 'Save consent and support'}
          </Button>
        </footer>
      </form>
    </dialog>
  )
}

function AttendanceDialog({ details, onClose, onSave }: {
  details: StudentPlanDetails
  onClose: () => void
  onSave: (command: StudentPlanAttendanceCommand) => Promise<void>
}) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const [fallAttendance, setFallAttendance] = useState(details.fallAttendance?.toString() ?? '')
  const [winterAttendance, setWinterAttendance] = useState(details.winterAttendance?.toString() ?? '')
  const [springAttendance, setSpringAttendance] = useState(details.springAttendance?.toString() ?? '')
  const [saving, setSaving] = useState(false)
  const [dialogError, setDialogError] = useState<string | null>(null)

  useEffect(() => {
    const dialog = dialogRef.current
    if (dialog && !dialog.open) dialog.showModal()
  }, [])

  const parseAttendance = (value: string, period: string) => {
    if (!value.trim()) return null
    const parsed = Number(value)
    if (!Number.isInteger(parsed) || parsed < 0 || parsed > 100) {
      throw new Error(`${period} Attendance must be a whole number from 0 to 100.`)
    }
    return parsed
  }

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setDialogError(null)
    try {
      const command = {
        fallAttendance: parseAttendance(fallAttendance, 'Fall'),
        winterAttendance: parseAttendance(winterAttendance, 'Winter'),
        springAttendance: parseAttendance(springAttendance, 'Spring'),
      }
      setSaving(true)
      await onSave(command)
      dialogRef.current?.close()
      onClose()
    } catch (requestError) {
      setDialogError(requestError instanceof Error ? requestError.message : 'Student attendance could not be updated.')
    } finally {
      setSaving(false)
    }
  }

  const close = () => {
    if (saving) return
    dialogRef.current?.close()
    onClose()
  }

  return (
    <dialog
      ref={dialogRef}
      className="ipp-attendance-dialog"
      aria-labelledby="ipp-attendance-dialog-title"
      onCancel={(event) => {
        event.preventDefault()
        close()
      }}
    >
      <form method="dialog" onSubmit={(event) => void submit(event)}>
        <header>
          <div>
            <span>Student Details</span>
            <h2 id="ipp-attendance-dialog-title">Update Student Attendance</h2>
          </div>
          <Button variant="ghost" size="small" className="ipp-button-on-dark" type="button" aria-label="Close attendance form" onClick={close} disabled={saving}>
            <X size={16} />
          </Button>
        </header>
        <div className="ipp-attendance-dialog-body">
          <p>Enter a whole-number attendance percentage for each reporting period. Leave a field blank when no value is available.</p>
          {dialogError ? <div className="error-banner" role="alert"><CircleAlert size={18} />{dialogError}</div> : null}
          <div className="ipp-attendance-fields">
            <label>
              <span>Fall Attendance %</span>
              <input
                type="number"
                inputMode="numeric"
                min="0"
                max="100"
                step="1"
                value={fallAttendance}
                onChange={(event) => setFallAttendance(event.target.value)}
                disabled={saving}
              />
            </label>
            <label>
              <span>Winter Attendance %</span>
              <input
                type="number"
                inputMode="numeric"
                min="0"
                max="100"
                step="1"
                value={winterAttendance}
                onChange={(event) => setWinterAttendance(event.target.value)}
                disabled={saving}
              />
            </label>
            <label>
              <span>Spring Attendance %</span>
              <input
                type="number"
                inputMode="numeric"
                min="0"
                max="100"
                step="1"
                value={springAttendance}
                onChange={(event) => setSpringAttendance(event.target.value)}
                disabled={saving}
              />
            </label>
          </div>
        </div>
        <footer>
          <Button variant="secondary" size="small" type="button"  onClick={close} disabled={saving}>Cancel</Button>
          <Button variant="primary" size="small" type="submit"  disabled={saving}>
            {saving ? <RefreshCw className="spin" size={16} /> : <Save size={16} />}
            {saving ? 'Saving…' : 'Save attendance'}
          </Button>
        </footer>
      </form>
    </dialog>
  )
}

function SignatureDialog({ signature, prefill, existingDesignatedName, options, optionsLoading, optionsError, onRetryOptions, onClose, onSave, onDelete }: {
  signature: StudentPlanSignatureRecord | null
  prefill: StudentPlanSignaturePrefill | null
  existingDesignatedName: string | null
  options: StudentPlanSignatureOptionsResponse | null
  optionsLoading: boolean
  optionsError: string | null
  onRetryOptions: () => void
  onClose: () => void
  onSave: (command: StudentPlanSignatureCommand, signature: StudentPlanSignatureRecord | null) => Promise<void>
  onDelete: (signature: StudentPlanSignatureRecord) => Promise<void>
}) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const [recipientType, setRecipientType] = useState(signature?.recipientType ?? 1)
  const [signatoryRole, setSignatoryRole] = useState(signature?.signatoryRole ?? prefill?.signatoryRole ?? 1)
  const [signatoryName, setSignatoryName] = useState(signature?.signatoryName ?? prefill?.signatoryName ?? '')
  const [signatoryEmail, setSignatoryEmail] = useState(signature?.signatoryEmail ?? prefill?.signatoryEmail ?? '')
  const [signatoryOrder, setSignatoryOrder] = useState(String(signature?.signatoryOrder ?? prefill?.signatoryOrder ?? 1))
  const [allowComments, setAllowComments] = useState(signature?.allowComments ?? true)
  const [designatedInPersonAccount, setDesignatedInPersonAccount] = useState(signature?.designatedInPersonAccount ?? false)
  const canDesignate = signatoryRole === 2 || signatoryRole === 3
  const [saving, setSaving] = useState(false)
  const [deleting, setDeleting] = useState(false)
  const [dialogError, setDialogError] = useState<string | null>(null)

  useEffect(() => {
    const dialog = dialogRef.current
    if (dialog && !dialog.open) dialog.showModal()
  }, [])

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setDialogError(null)
    const normalizedName = signatoryName.trim()
    const normalizedEmail = signatoryEmail.trim()
    const normalizedOrder = Number(signatoryOrder)
    if (!normalizedName) {
      setDialogError('Enter the Signatory Name.')
      return
    }
    if (!/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(normalizedEmail)) {
      setDialogError('Enter a valid Signatory Email address.')
      return
    }
    if (!Number.isInteger(normalizedOrder) || normalizedOrder < 1) {
      setDialogError('Signatory Order must be a whole number greater than zero.')
      return
    }

    try {
      setSaving(true)
      await onSave({
        recipientType,
        signatoryRole,
        signatoryName: normalizedName,
        signatoryEmail: normalizedEmail,
        signatoryOrder: normalizedOrder,
        allowComments,
        designatedInPersonAccount: canDesignate && designatedInPersonAccount,
      }, signature)
      dialogRef.current?.close()
      onClose()
    } catch (requestError) {
      setDialogError(requestError instanceof Error ? requestError.message : 'The signature could not be saved.')
    } finally {
      setSaving(false)
    }
  }

  const remove = async () => {
    if (!signature || !window.confirm(`Remove ${signature.signatoryName} from this annual plan?`)) return
    setDialogError(null)
    try {
      setDeleting(true)
      await onDelete(signature)
      dialogRef.current?.close()
      onClose()
    } catch (requestError) {
      setDialogError(requestError instanceof Error ? requestError.message : 'The signature could not be removed.')
    } finally {
      setDeleting(false)
    }
  }

  const close = () => {
    if (saving || deleting) return
    dialogRef.current?.close()
    onClose()
  }

  return (
    <dialog
      ref={dialogRef}
      className="ipp-attendance-dialog ipp-signature-dialog ipp-signature-record-dialog"
      aria-labelledby="ipp-signature-dialog-title"
      onCancel={(event) => {
        event.preventDefault()
        close()
      }}
    >
      <form method="dialog" onSubmit={(event) => void submit(event)}>
        <header>
          <div>
            <span>Signatures</span>
            <h2 id="ipp-signature-dialog-title">{signature ? 'Update Signature' : 'Add Signature'}</h2>
          </div>
          <Button variant="ghost" size="small" className="ipp-button-on-dark" type="button" aria-label="Close signature form" onClick={close} disabled={saving || deleting}>
            <X size={16} />
          </Button>
        </header>
        <div className="ipp-attendance-dialog-body">
          <p>Assign a recipient and routing order for the annual plan. DocuSign status and dates will be updated by automation.</p>
          {dialogError ? <div className="error-banner" role="alert"><CircleAlert size={18} />{dialogError}</div> : null}
          {optionsError ? (
            <div className="error-banner" role="alert">
              <CircleAlert size={18} /><span>{optionsError}</span>
              <Button variant="secondary" size="small" type="button" onClick={onRetryOptions}>Retry</Button>
            </div>
          ) : null}
          <div className="ipp-signature-fields">
            <label>
              <span>Recipient Type</span>
              <select value={recipientType} onChange={(event) => setRecipientType(Number(event.target.value))} disabled={saving || deleting || optionsLoading || !options}>
                {options?.recipientTypes.map((option) => <option value={option.value} key={option.value}>{option.label}</option>)}
              </select>
            </label>
            <label>
              <span>Signatory Role</span>
              <select value={signatoryRole} onChange={(event) => {
                const nextRole = Number(event.target.value)
                setSignatoryRole(nextRole)
                if (nextRole !== 2 && nextRole !== 3) setDesignatedInPersonAccount(false)
              }} disabled={saving || deleting || optionsLoading || !options}>
                {options?.signatoryRoles.map((option) => <option value={option.value} key={option.value}>{option.label}</option>)}
              </select>
            </label>
            <label>
              <span>Signatory Name</span>
              <input
                type="text"
                autoComplete="name"
                value={signatoryName}
                onChange={(event) => setSignatoryName(event.target.value)}
                disabled={saving || deleting}
                required
              />
            </label>
            <label>
              <span>Signatory Email</span>
              <input
                type="email"
                inputMode="email"
                autoComplete="email"
                pattern="[^@\s]+@[^@\s]+\.[^@\s]+"
                value={signatoryEmail}
                onChange={(event) => setSignatoryEmail(event.target.value)}
                disabled={saving || deleting}
                required
              />
            </label>
            <label>
              <span>Signatory Order</span>
              <input type="number" min="1" step="1" value={signatoryOrder} onChange={(event) => setSignatoryOrder(event.target.value)} disabled={saving || deleting} required />
              <small>Controls the DocuSign routing order.</small>
            </label>
            <label className="ipp-signature-checkbox">
              <input type="checkbox" checked={allowComments} onChange={(event) => setAllowComments(event.target.checked)} disabled={saving || deleting} />
              <span>
                Allow Comments
                <small>Adds a comment area to the rendered document and the future DocuSign payload.</small>
              </span>
            </label>
            {canDesignate ? (
              <label className="ipp-signature-checkbox">
                <input type="checkbox" checked={designatedInPersonAccount} onChange={(event) => setDesignatedInPersonAccount(event.target.checked)} disabled={saving || deleting} />
                <span>
                  Designated in-person account
                  <small>{existingDesignatedName
                    ? `Selecting this account replaces ${existingDesignatedName} as the designated in-person account for this IPP.`
                    : 'Designate this Teacher or Principal account for in-person signing. Only one account can be designated per IPP.'}</small>
                </span>
              </label>
            ) : null}
            {signature ? (
              <div className="ipp-signature-record-meta">
                <span>Added order <strong>{signature.signatoryAddedOrder}</strong></span>
                <span>Status <strong>{signature.statusLabel}</strong></span>
                {signature.dateRequested ? <span>Requested <strong>{formatPlanDate(signature.dateRequested)}</strong></span> : null}
                {signature.dateSigned ? <span>Signed <strong>{formatPlanDate(signature.dateSigned)}</strong></span> : null}
              </div>
            ) : null}
          </div>
        </div>
        <footer>
          {signature ? (
            <Button variant="danger-soft" size="small" type="button"  onClick={() => void remove()} disabled={saving || deleting}>
              {deleting ? <RefreshCw className="spin" size={16} /> : <Trash2 size={16} />}
              {deleting ? 'Removing…' : 'Remove'}
            </Button>
          ) : null}
          <span className="ipp-dialog-footer-spacer" />
          <Button variant="secondary" size="small" type="button"  onClick={close} disabled={saving || deleting}>Cancel</Button>
          <Button variant="primary" size="small" type="submit"  disabled={saving || deleting || optionsLoading || !options}>
            {saving ? <RefreshCw className="spin" size={16} /> : <Save size={16} />}
            {saving ? 'Saving…' : signature ? 'Save signature' : 'Add signature'}
          </Button>
        </footer>
      </form>
    </dialog>
  )
}

const screenerPeriods = ['Fall', 'Winter', 'Spring'] as const
// Each assessment owns its displayed measures as further result formats are connected.
type ScreenerMeasure = { key: 'rawScore' | 'standardScore' | 'descriptiveTerm'; label: string }
const screenerMeasures: Record<string, ScreenerMeasure[]> = Object.fromEntries(
  ['CTOPP', 'TOSREC', 'TOWRE', 'TOWRE RW', 'TOWRE NW', 'WRAT-5', 'PNSA'].map(type => [type, [
    { key: 'rawScore', label: 'Raw score' }, { key: 'standardScore', label: 'Standard score' },
    { key: 'descriptiveTerm', label: 'Descriptive term' },
  ]]),
)

function ScreenerResultsDocument({ context, response, loading, error, onRefresh }: {
  context: IppPreviewContext
  response: StudentPlanScreenersResponse | null
  loading: boolean
  error: string | null
  onRefresh: () => void
}) {
  const [entryOpen, setEntryOpen] = useState(false)
  const [subscoresOpen, setSubscoresOpen] = useState(true)
  const [notice, setNotice] = useState('')
  const addButton = useRef<HTMLButtonElement>(null)
  const subscoresId = useId()
  const entry = response?.assessmentEntry
  const closeEntry = () => { setEntryOpen(false); requestAnimationFrame(() => addButton.current?.focus()) }
  const assessmentSaved = () => { closeEntry(); setNotice('TOSREC assessment added.'); onRefresh() }
  const assessmentTypes = response?.availableAssessments ?? [...new Set(response?.results.map(result => result.assessmentType.startsWith('TOWRE ') ? 'TOWRE' : result.assessmentType) ?? [])]
  function periods(assessmentType: string) {
    const measures = screenerMeasures[assessmentType] ?? []
    return <div className="ipp-screener-periods">{screenerPeriods.map(period => {
      const result = response?.results.find(item => item.assessmentType === assessmentType && item.period === period)
      return <section className="ipp-screener-period" key={period} aria-label={`${assessmentType} ${period}`}>
        <h6>{period}{result?.assessmentDate ? <span className="ipp-screener-date"> (Assessed {formatPlanDate(result.assessmentDate)})</span> : null}</h6>
        <table className="ipp-screener-measures" aria-label={`${assessmentType} ${period} scores`}>
          <thead><tr>{measures.map(measure => <th scope="col" key={measure.key}>{measure.label}</th>)}</tr></thead>
          <tbody><tr>{!result || result.exempt || !measures.length
            ? <td colSpan={Math.max(1, measures.length)}>{result?.exempt ? <><strong className="ipp-screener-exempt">Exempt</strong>{result.exemptReason ? <span> · {result.exemptReason}</span> : null}</> : <span className="ipp-screener-no-score">{result ? 'Results not connected' : 'Not recorded'}</span>}</td>
            : measures.map(measure => <td key={measure.key}>{measure.key === 'descriptiveTerm'
              ? result.descriptiveTerm ? <span className="ipp-screener-term" style={{ backgroundColor: result.descriptiveTermFill || '#edf3f7', color: result.descriptiveTermFont || '#143b58' }}>{result.descriptiveTerm}</span> : '—'
              : <strong className="ipp-screener-score">{result[measure.key] ?? '—'}</strong>}</td>)}</tr></tbody>
        </table>
      </section>
    })}</div>
  }
  function recordedCount(assessmentType: string) { return response?.results.filter(result => result.assessmentType === assessmentType).length ?? 0 }

  return <div className="ipp-module-document-body ipp-screener-document" aria-busy={loading}>
    <div className="ipp-screeners-toolbar">
      <Button variant="secondary" size="small" icon={<RefreshCw size={16} />} disabled={loading} onClick={onRefresh}>Refresh</Button>
      <Button ref={addButton} variant="primary" size="small" icon={<Plus size={16} />} disabled={loading || !entry?.canAddTosrec || Boolean(error)} title={entry?.unavailableReason || 'Add a TOSREC assessment for this student'} onClick={() => { setNotice(''); setEntryOpen(true) }}>Add assessment</Button>
    </div>
    {notice ? <p role="status" className="ipp-screeners-notice">{notice}</p> : null}
    {loading && !response ? <div className="ipp-module-loading"><RefreshCw className="spin" size={18} />Loading screener results…</div>
      : error ? <div className="error-banner" role="alert"><CircleAlert size={18} />{error}</div>
      : response ? <div className="ipp-screeners-cards">{assessmentTypes.map(assessmentType => <section className="ipp-screener-card" key={assessmentType} aria-label={`${assessmentType} results`}>
        <header><h4>{assessmentType}</h4><span>{recordedCount(assessmentType)} of 3 periods recorded</span></header>
        {periods(assessmentType)}
        {assessmentType === 'TOWRE' ? <>
          <div className="ipp-screener-subscores-heading"><Button variant="ghost" size="small" icon={subscoresOpen ? <ChevronUp size={16} /> : <ChevronDown size={16} />} aria-expanded={subscoresOpen} aria-controls={subscoresId} onClick={() => setSubscoresOpen(value => !value)}>{subscoresOpen ? 'Hide' : 'Show'} TOWRE subscores</Button></div>
          <div className="ipp-screener-subscores" id={subscoresId} hidden={!subscoresOpen}>{[{ type: 'TOWRE RW', label: 'Real Word (RW)' }, { type: 'TOWRE NW', label: 'Non Word (NW)' }].map(subscore => <section className="ipp-screener-subscore-card" key={subscore.type} aria-label={subscore.label}><header><h5>{subscore.label}</h5></header>{periods(subscore.type)}</section>)}</div>
        </> : null}
      </section>)}</div> : null}
    {entryOpen && entry?.canAddTosrec ? <AssessmentEntryModal className="ipp-screener-assessment-dialog" initialAssessmentType="TOSREC"
      student={{ id: context.studentId, name: context.studentName, grade: entry.studentGrade ?? undefined, dateOfBirth: entry.studentDateOfBirth ?? undefined }} studentDisplayMode="real"
      teacherSection={{ id: context.teacherSectionId, schoolName: entry.schoolName, courseNumber: entry.courseNumber, courseName: entry.courseName, teacherName: entry.teacherName }}
      focusArea={entry.sectionGroup} currentSchoolYear={entry.currentSchoolYear} existingRecord={null} canDeleteAssessment={false} onClose={closeEntry} onSaved={assessmentSaved} onDeleted={closeEntry} /> : null}
  </div>
}

function OralReadingFluencyDocument({ response, loading, error, onEdit }: {
  response: StudentPlanOralReadingFluencyResponse | null
  loading: boolean
  error: string | null
  onEdit: (result: StudentPlanOralReadingFluencyResult) => void
}) {
  const results = response?.results ?? []

  return (
    <div className="ipp-module-document-body ipp-orf-document" aria-busy={loading}>
      {loading && !response ? (
        <div className="ipp-module-loading"><RefreshCw className="spin" size={18} />Loading oral reading fluency results…</div>
      ) : error ? (
        <div className="error-banner" role="alert"><CircleAlert size={18} />{error}</div>
      ) : results.length === 0 ? (
        <div className="ipp-intervention-empty">No oral reading fluency assessments have been recorded.</div>
      ) : (
        <>
          <p className="ipp-orf-summary">{results.length} {results.length === 1 ? 'result' : 'results'}</p>
          <div className="ipp-module-scroll-area ipp-orf-scroll">
            <div className="ipp-orf-cards">
                {results.map((result, index) => {
                  const currentDate = result.assessmentDate ? new Date(result.assessmentDate).getTime() : Number.NaN
                  const previous = results.slice(index + 1).find((candidate) => {
                    if (!candidate.assessmentDate || candidate.wordsPerMinute === null || result.wordsPerMinute === null || Number.isNaN(currentDate)) return false
                    return new Date(candidate.assessmentDate).getTime() < currentDate
                  })
                  const change = previous?.wordsPerMinute != null && result.wordsPerMinute !== null ? result.wordsPerMinute - previous.wordsPerMinute : null
                  const readingLevelChanged = previous && previous.levelOfReading !== null && result.levelOfReading !== null
                    ? previous.levelOfReading !== result.levelOfReading
                    : false
                  const changeLabel = change === null
                    ? null
                    : (change > 0 ? '↑ +' + change : change < 0 ? '↓ ' + change : '→ 0') + ' WPM'
                  return (
                    <section className="ipp-orf-card" key={result.id} aria-label={`ORF assessed ${formatPlanDate(result.assessmentDate)}`}>
                      <header><h4>{formatPlanDate(result.assessmentDate)}</h4></header>
                      <div className="ipp-orf-card-body">
                        <table className="ipp-orf-measures" aria-label={`ORF scores for ${formatPlanDate(result.assessmentDate)}`}>
                          <thead><tr><th scope="col">Reading level</th><th scope="col">Words per minute</th><th scope="col">WPM change</th></tr></thead>
                          <tbody><tr>
                            <td>{result.levelOfReadingLabel}</td>
                            <td><strong className="ipp-orf-card-score">{result.wordsPerMinute ?? '—'}</strong></td>
                            <td>{changeLabel === null ? <span className="ipp-orf-card-first">{result.wordsPerMinute === null || !result.assessmentDate ? '—' : 'First result'}</span> : <strong className="ipp-orf-card-change">{changeLabel}</strong>}</td>
                          </tr></tbody>
                        </table>
                      </div>
                      <footer>
                        <div>{previous ? <span>Compared with {formatPlanDate(previous.assessmentDate)}</span> : null}{readingLevelChanged ? <strong>Reading level changed</strong> : null}</div>
                        <Button variant="secondary" size="small" type="button" icon={<PencilLine size={16} />} aria-label={`Edit ORF result from ${formatPlanDate(result.assessmentDate)}`} onClick={() => onEdit(result)}>Edit</Button>
                      </footer>
                    </section>
                  )
                })}
            </div>
            <p className="ipp-orf-card-note">Changes compare words per minute with the previous earlier-dated result. Reading levels may differ between assessments.</p>
          </div>
        </>
      )}
    </div>
  )
}

function OralReadingFluencyDialog({
  result,
  options,
  optionsLoading,
  optionsError,
  onRetryOptions,
  onClose,
  onSave,
  onDelete,
}: {
  result: StudentPlanOralReadingFluencyResult | null
  options: StudentPlanOralReadingFluencyOptionsResponse | null
  optionsLoading: boolean
  optionsError: string | null
  onRetryOptions: () => void
  onClose: () => void
  onSave: (
    command: StudentPlanOralReadingFluencyCommand,
    result: StudentPlanOralReadingFluencyResult | null,
  ) => Promise<void>
  onDelete: (result: StudentPlanOralReadingFluencyResult) => Promise<void>
}) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const [assessmentDate, setAssessmentDate] = useState(
    toPlanDateInput(result?.assessmentDate),
  )
  const [levelOfReading, setLevelOfReading] = useState(result?.levelOfReading != null ? String(result.levelOfReading) : '')
  const [wordsPerMinute, setWordsPerMinute] = useState(result?.wordsPerMinute != null ? String(result.wordsPerMinute) : '')
  const [saving, setSaving] = useState(false)
  const [deleting, setDeleting] = useState(false)
  const [dialogError, setDialogError] = useState<string | null>(null)

  useEffect(() => {
    const dialog = dialogRef.current
    if (dialog && !dialog.open) dialog.showModal()
  }, [])

  const close = () => {
    if (saving || deleting) return
    dialogRef.current?.close()
    onClose()
  }

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setDialogError(null)
    const level = Number(levelOfReading)
    const wpm = Number(wordsPerMinute)
    if (!assessmentDate) {
      setDialogError('Enter an Assessment Date.')
      return
    }
    if (!Number.isInteger(level) || !options?.levelsOfReading.some((option) => option.value === level)) {
      setDialogError('Select a valid Level of Reading.')
      return
    }
    if (!Number.isInteger(wpm) || wpm < 0) {
      setDialogError('Words per Minute must be a whole number of zero or greater.')
      return
    }

    try {
      setSaving(true)
      await onSave({ assessmentDate, levelOfReading: level, wordsPerMinute: wpm }, result)
      dialogRef.current?.close()
      onClose()
    } catch (requestError) {
      setDialogError(requestError instanceof Error
        ? requestError.message
        : 'The oral reading fluency result could not be saved.')
    } finally {
      setSaving(false)
    }
  }

  const remove = async () => {
    if (!result || !window.confirm('Delete the oral reading fluency result from ' + formatPlanDate(result.assessmentDate) + '?')) return
    setDialogError(null)
    try {
      setDeleting(true)
      await onDelete(result)
      dialogRef.current?.close()
      onClose()
    } catch (requestError) {
      setDialogError(requestError instanceof Error
        ? requestError.message
        : 'The oral reading fluency result could not be deleted.')
    } finally {
      setDeleting(false)
    }
  }

  return (
    <dialog
      ref={dialogRef}
      className="ipp-attendance-dialog ipp-intervention-dialog ipp-orf-dialog"
      aria-labelledby="ipp-orf-dialog-title"
      onCancel={(event) => { event.preventDefault(); close() }}
    >
      <form method="dialog" onSubmit={(event) => void submit(event)}>
        <header>
          <div>
            <span>Oral Reading Fluency (ORF)</span>
            <h2 id="ipp-orf-dialog-title">{result ? 'Update ORF result' : 'Add ORF result'}</h2>
          </div>
          <Button variant="ghost" size="small" className="ipp-button-on-dark" type="button" aria-label="Close oral reading fluency form" onClick={close} disabled={saving || deleting}>
            <X size={16} />
          </Button>
        </header>
        <div className="ipp-attendance-dialog-body ipp-intervention-dialog-body">
          <p>Record the student’s reading level and the number of words read correctly in one minute.</p>
          {optionsLoading && !options ? (
            <div className="ipp-module-loading"><RefreshCw className="spin" size={18} />Loading reading levels…</div>
          ) : optionsError && !options ? (
            <div className="error-banner" role="alert">
              <CircleAlert size={18} />
              <span>{optionsError}</span>
              <Button variant="secondary" size="small" type="button"  onClick={onRetryOptions}>Try again</Button>
            </div>
          ) : null}
          {dialogError ? <div className="error-banner" role="alert"><CircleAlert size={18} />{dialogError}</div> : null}
          {options ? (
            <div className="ipp-intervention-fields ipp-orf-fields">
              <label>
                <span>Assessment date</span>
                <input type="date" value={assessmentDate} required onChange={(event) => setAssessmentDate(event.target.value)} />
              </label>
              <label>
                <span>Reading level</span>
                <select value={levelOfReading} required onChange={(event) => setLevelOfReading(event.target.value)}>
                  <option value="">Select level of reading</option>
                  {options.levelsOfReading.map((option) => (
                    <option value={option.value} key={option.value}>{option.label}</option>
                  ))}
                </select>
              </label>
              <label>
                <span>Words per minute</span>
                <input
                  type="number"
                  inputMode="numeric"
                  min="0"
                  step="1"
                  value={wordsPerMinute}
                  required
                  onChange={(event) => setWordsPerMinute(event.target.value)}
                />
              </label>
            </div>
          ) : null}
        </div>
        <footer>
          {result ? (
            <Button variant="danger-soft" size="small" type="button"  onClick={() => void remove()} disabled={saving || deleting}>
              {deleting ? <RefreshCw className="spin" size={16} /> : <Trash2 size={16} />}
              {deleting ? 'Deleting…' : 'Delete'}
            </Button>
          ) : null}
          <span className="ipp-dialog-footer-spacer" />
          <Button variant="secondary" size="small" type="button"  onClick={close} disabled={saving || deleting}>Cancel</Button>
          <Button variant="primary" size="small" type="submit"  disabled={saving || deleting || !options}>
            {saving ? <RefreshCw className="spin" size={16} /> : <Save size={16} />}
            {saving ? 'Saving…' : result ? 'Save result' : 'Add result'}
          </Button>
        </footer>
      </form>
    </dialog>
  )
}

function WordStudyDocument({ response, loading, error, onEdit }: {
  response: StudentPlanWordStudyResponse | null
  loading: boolean
  error: string | null
  onEdit: (record: StudentPlanWordStudyRecord) => void
}) {
  const records = response?.records ?? []

  return (
    <div className="ipp-module-document-body ipp-word-study-document" aria-busy={loading}>
      {loading && !response ? (
        <div className="ipp-module-loading"><RefreshCw className="spin" size={18} />Loading Word Study records…</div>
      ) : error ? (
        <div className="error-banner" role="alert"><CircleAlert size={18} />{error}</div>
      ) : records.length === 0 ? (
        <div className="ipp-intervention-empty">No Word Study term records have been recorded.</div>
      ) : (
        <>
          <p className="ipp-word-study-summary">{records.length} {records.length === 1 ? 'record' : 'records'}</p>
          <div className="ipp-module-scroll-area ipp-word-study-scroll">
            <div className="ipp-word-study-cards">
              {records.map(record => <section className="ipp-word-study-card" key={record.id} aria-label={`Word Study starting ${formatPlanDate(record.termStartDate)}`}>
                <header><h4>{formatPlanDate(record.termStartDate)}</h4><span>Start date</span></header>
                <div className="ipp-word-study-card-body">
                  <table className="ipp-word-study-measures" aria-label={`Word Study stages from ${formatPlanDate(record.termStartDate)}`}>
                    <thead><tr><th scope="col">Starting stage and skill</th><th scope="col">Finishing stage and skill</th></tr></thead>
                    <tbody><tr>
                      <td><WordStudyStageDetail name={record.startingLevelName} section={record.startingStageReference} expectedGrade={record.startingExpectedGrade} /></td>
                      <td>{record.finishingLevelName ? <WordStudyStageDetail name={record.finishingLevelName} section={record.finishingStageReference} expectedGrade={record.finishingExpectedGrade} /> : <span className="ipp-word-study-not-recorded">Not recorded</span>}</td>
                    </tr></tbody>
                  </table>
                </div>
                <footer><span>End date: {record.termEndDate ? formatPlanDate(record.termEndDate) : 'Not recorded'}</span><Button variant="secondary" size="small" type="button" icon={<PencilLine size={16} />} aria-label={`Edit Word Study record from ${formatPlanDate(record.termStartDate)}`} onClick={() => onEdit(record)}>Edit</Button></footer>
              </section>)}
            </div>
          </div>
        </>
      )}
    </div>
  )
}

function WordStudyStageDetail({ name, section, expectedGrade }: {
  name: string
  section?: string | null
  expectedGrade?: string | null
}) {
  return (
    <div className="ipp-word-study-stage">
      <strong>{name}</strong>
      {section ? <span>Stage reference: {section}</span> : null}
      {expectedGrade ? <span>Expected grade: {expectedGrade}</span> : null}
    </div>
  )
}

function EmpowerReadingDocument({ response, loading, error, savingGoalId, onSave }: {
  response: StudentPlanEmpowerResponse | null
  loading: boolean
  error: string | null
  savingGoalId: string | null
  onSave: (goal: StudentPlanEmpowerGoal, command: StudentPlanEmpowerProgressCommand) => Promise<void>
}) {
  const foundationLevels = useMemo(
    () => [...new Set((response?.goals ?? []).map((goal) => goal.foundationLevel))],
    [response],
  )
  const [foundationLevel, setFoundationLevel] = useState('')
  const [division, setDivision] = useState('')
  const divisions = useMemo(
    () => [...new Set((response?.goals ?? [])
      .filter((goal) => goal.foundationLevel === foundationLevel)
      .map((goal) => goal.division))],
    [foundationLevel, response],
  )

  useEffect(() => {
    if (!foundationLevels.length) return
    setFoundationLevel((current) => foundationLevels.includes(current) ? current : foundationLevels[0])
  }, [foundationLevels])

  useEffect(() => {
    if (!divisions.length) {
      setDivision('')
      return
    }
    setDivision((current) => divisions.includes(current) ? current : divisions[0])
  }, [divisions])

  const goals = (response?.goals ?? []).filter((goal) =>
    goal.foundationLevel === foundationLevel && goal.division === division)
  const subsection = goals.find((goal) => goal.subsection)?.subsection

  return (
    <div className="ipp-module-document-body ipp-empower-document">
      {loading && !response ? (
        <div className="ipp-module-loading"><RefreshCw className="spin" size={18} />Loading Empower Reading goals…</div>
      ) : error ? (
        <div className="error-banner"><CircleAlert size={18} />{error}</div>
      ) : response ? (
        <>
          <div className="ipp-empower-filters ipp-no-print">
            <label>
              <span>Foundation Level</span>
              <select value={foundationLevel} onChange={(event) => setFoundationLevel(event.target.value)}>
                {foundationLevels.map((value) => <option value={value} key={value}>{value}</option>)}
              </select>
            </label>
            <label>
              <span>Division</span>
              <select value={division} onChange={(event) => setDivision(event.target.value)}>
                {divisions.map((value) => <option value={value} key={value}>{value}</option>)}
              </select>
            </label>
          </div>

          <div className="ipp-goal-scroll-area" role="region" aria-label="Empower goals" tabIndex={0}>
          <section className="ipp-empower-group" aria-labelledby="ipp-empower-group-title">
            <header>
              <div>
                <span>Empower Reading</span>
                <h4 id="ipp-empower-group-title">
                  {[subsection, foundationLevel, division].filter(Boolean).join(' · ')}
                </h4>
              </div>
              <strong>{goals.length} goals</strong>
            </header>

            <div className="ipp-empower-rating-key" aria-label="Empower rating levels">
              {response.levels.map((level) => (
                <div key={level.id} style={{ backgroundColor: level.fillHex, color: level.fontHex }}>
                  <strong>{level.name}</strong>
                  <span>{level.description}</span>
                </div>
              ))}
            </div>

            <div className="ipp-empower-goals">
              {goals.map((goal) => (
                <EmpowerGoalCard
                  key={goal.goalId}
                  goal={goal}
                  levels={response.levels}
                  saving={savingGoalId === goal.goalId}
                  disabled={savingGoalId !== null && savingGoalId !== goal.goalId}
                  onSave={onSave}
                />
              ))}
            </div>
          </section>
          </div>
        </>
      ) : null}
    </div>
  )
}

function EmpowerGoalCard({ goal, levels, saving, disabled, onSave }: {
  goal: StudentPlanEmpowerGoal
  levels: StudentPlanEmpowerLevelOption[]
  saving: boolean
  disabled: boolean
  onSave: (goal: StudentPlanEmpowerGoal, command: StudentPlanEmpowerProgressCommand) => Promise<void>
}) {
  const [levelId, setLevelId] = useState(goal.currentLevelId ?? '')
  const [dateAchieved, setDateAchieved] = useState(toPlanDateInput(goal.currentDate))
  const [cardError, setCardError] = useState<string | null>(null)

  useEffect(() => {
    setLevelId(goal.currentLevelId ?? '')
    setDateAchieved(toPlanDateInput(goal.currentDate))
    setCardError(null)
  }, [goal.currentDate, goal.currentLevelId, goal.eTag])

  const save = async () => {
    if (!levelId || !dateAchieved) {
      setCardError('Select a rating and Date Achieved.')
      return
    }
    setCardError(null)
    try {
      await onSave(goal, { levelId, dateAchieved })
    } catch (requestError) {
      setCardError(requestError instanceof Error ? requestError.message : 'This goal could not be saved.')
    }
  }

  return (
    <article className="ipp-empower-goal-card">
      <div className="ipp-empower-goal-copy">
        <strong>{goal.name}</strong>
        {goal.description ? <p>{goal.description}</p> : null}
      </div>
      <div className="ipp-empower-progress" aria-label={`${goal.name} progress`}>
        <EmpowerLevelValue
          label="Initial"
          level={goal.initialLevelName}
          date={goal.initialDate}
          fill={goal.initialLevelFillHex}
          font={goal.initialLevelFontHex}
        />
        <span className="ipp-empower-progress-arrow" aria-hidden="true">→</span>
        <EmpowerLevelValue
          label="Current"
          level={goal.currentLevelName}
          date={goal.currentDate}
          fill={goal.currentLevelFillHex}
          font={goal.currentLevelFontHex}
        />
      </div>
      <div className="ipp-empower-entry ipp-no-print">
        <label>
          <span>Level Achieved</span>
          <select value={levelId} disabled={saving || disabled} onChange={(event) => setLevelId(event.target.value)}>
            <option value="">Select goal level</option>
            {levels.map((level) => <option value={level.id} key={level.id}>{level.name}</option>)}
          </select>
        </label>
        <label>
          <span>Date Achieved</span>
          <input
            type="date"
            value={dateAchieved}
            disabled={saving || disabled}
            onChange={(event) => setDateAchieved(event.target.value)}
          />
        </label>
        <Button variant="primary" size="small"
          type="button"

          disabled={saving || disabled || !levelId || !dateAchieved}
          onClick={() => void save()}
        >
          {saving ? <RefreshCw className="spin" size={16} /> : <Save size={16} />}
          {saving ? 'Saving…' : goal.currentLevelId ? 'Save progress' : 'Add progress'}
        </Button>
        {cardError ? <span className="ipp-empower-card-error" role="alert">{cardError}</span> : null}
      </div>
    </article>
  )
}

function EmpowerLevelValue({ label, level, date, fill, font }: {
  label: string
  level?: string | null
  date?: string | null
  fill?: string | null
  font?: string | null
}) {
  return (
    <div className="ipp-empower-level-value">
      <span>{label}</span>
      <strong style={{ backgroundColor: fill ?? '#f4f7f9', color: font ?? '#596f7d' }}>{level ?? '—'}</strong>
      <small>{date ? formatPlanDate(date) : '—'}</small>
    </div>
  )
}

function MathematicsDocument({ preferredGrade, response, loading, error, savingGoalId, onSave }: {
  preferredGrade?: string | null
  response: StudentPlanMathematicsResponse | null
  loading: boolean
  error: string | null
  savingGoalId: string | null
  onSave: (goal: StudentPlanMathematicsGoal, command: StudentPlanMathematicsProgressCommand) => Promise<void>
}) {
  const outcomes = useMemo(
    () => [...new Set((response?.goals ?? []).map((goal) => goal.outcome))],
    [response],
  )
  const [outcome, setOutcome] = useState('')
  const [grade, setGrade] = useState('')
  const [layout, setLayout] = useState<'single' | 'dual'>('single')
  const grades = useMemo(
    () => [...new Set((response?.goals ?? [])
      .filter((goal) => goal.outcome === outcome)
      .map((goal) => goal.grade))].sort(compareProgressionGrades),
    [outcome, response],
  )

  useEffect(() => {
    if (!outcomes.length) return
    setOutcome((current) => outcomes.includes(current) ? current : outcomes[0])
  }, [outcomes])

  useEffect(() => {
    if (!grades.length) {
      setGrade('')
      return
    }
    setGrade((current) => {
      if (grades.includes(current)) return current
      if (preferredGrade && grades.includes(preferredGrade)) return preferredGrade
      return grades[0]
    })
  }, [grades, preferredGrade])

  const goals = (response?.goals ?? []).filter((goal) => goal.outcome === outcome && goal.grade === grade)
  const gradeDescription = goals.find((goal) => goal.description)?.description ?? ''

  return (
    <div className="ipp-module-document-body ipp-mathematics-document">
      {loading && !response ? (
        <div className="ipp-module-loading"><RefreshCw className="spin" size={18} />Loading Mathematics goals…</div>
      ) : error ? (
        <div className="error-banner"><CircleAlert size={18} />{error}</div>
      ) : response ? (
        <>
          <div className="ipp-mathematics-toolbar ipp-no-print">
            <div className="ipp-mathematics-filters">
              <label>
                <span>Outcome</span>
                <select value={outcome} onChange={(event) => setOutcome(event.target.value)}>
                  {outcomes.map((value) => <option value={value} key={value}>{value}</option>)}
                </select>
              </label>
              <label>
                <span>Progression Grade</span>
                <select value={grade} onChange={(event) => setGrade(event.target.value)}>
                  {grades.map((value) => <option value={value} key={value}>{value}</option>)}
                </select>
              </label>
            </div>
            <fieldset className="ipp-mathematics-layout-toggle">
              <legend>Visual and document layout</legend>
              <Button variant={layout === 'single' ? 'primary' : 'secondary'} size="small" aria-pressed={layout === 'single'} type="button"  onClick={() => setLayout('single')}>
                Single Value
              </Button>
              <Button variant={layout === 'dual' ? 'primary' : 'secondary'} size="small" aria-pressed={layout === 'dual'} type="button"  onClick={() => setLayout('dual')}>
                Dual Value
              </Button>
            </fieldset>
          </div>

          <div className="ipp-goal-scroll-area" role="region" aria-label="Mathematics goals and plan visual" tabIndex={0}>
          <section className="ipp-mathematics-entry" aria-labelledby="ipp-mathematics-entry-title">
            <header>
              <div>
                <span>Record progress</span>
                <h4 id="ipp-mathematics-entry-title">{outcome} · {grade}</h4>
              </div>
              <strong>{goals.length} goals</strong>
            </header>
            <div className="ipp-mathematics-entry-list">
              {goals.map((goal) => (
                <MathematicsGoalEntry
                  key={goal.goalId}
                  goal={goal}
                  levels={response.levels}
                  saving={savingGoalId === goal.goalId}
                  disabled={savingGoalId !== null && savingGoalId !== goal.goalId}
                  onSave={onSave}
                />
              ))}
            </div>
          </section>

          <section className="ipp-mathematics-preview" aria-labelledby="ipp-mathematics-preview-title">
            <header>
              <div>
                <span>Plan visual</span>
                <h4 id="ipp-mathematics-preview-title">Mathematics: {outcome}</h4>
                <p>{grade}{gradeDescription ? `: ${gradeDescription}` : ''}</p>
              </div>
              <strong>{layout === 'single' ? 'Current achievement and date' : 'Initial and current achievement'}</strong>
            </header>
            <div className="ipp-mathematics-rating-key">
              {response.levels.map((level) => (
                <span key={level.id} style={{ backgroundColor: level.fillHex, color: level.fontHex }}>{level.name}</span>
              ))}
            </div>
            <div className="ipp-mathematics-card-grid">
              {goals.map((goal) => (
                <MathematicsPreviewCard key={goal.goalId} goal={goal} layout={layout} />
              ))}
            </div>
          </section>
          </div>
        </>
      ) : null}
    </div>
  )
}

function MathematicsGoalEntry({ goal, levels, saving, disabled, onSave }: {
  goal: StudentPlanMathematicsGoal
  levels: StudentPlanMathematicsLevelOption[]
  saving: boolean
  disabled: boolean
  onSave: (goal: StudentPlanMathematicsGoal, command: StudentPlanMathematicsProgressCommand) => Promise<void>
}) {
  const [levelId, setLevelId] = useState(goal.currentLevelId ?? '')
  const [dateAchieved, setDateAchieved] = useState(toPlanDateInput(goal.currentDate))
  const [entryError, setEntryError] = useState<string | null>(null)

  useEffect(() => {
    setLevelId(goal.currentLevelId ?? '')
    setDateAchieved(toPlanDateInput(goal.currentDate))
    setEntryError(null)
  }, [goal.currentDate, goal.currentLevelId, goal.eTag])

  const save = async () => {
    if (!levelId || !dateAchieved) {
      setEntryError('Select a rating and Date Achieved.')
      return
    }
    setEntryError(null)
    try {
      await onSave(goal, { levelId, dateAchieved })
    } catch (requestError) {
      setEntryError(requestError instanceof Error ? requestError.message : 'This Mathematics goal could not be saved.')
    }
  }

  return (
    <article className="ipp-mathematics-entry-row">
      <div>
        <strong>{goal.name}</strong>
        <span>{goal.columnTitle}</span>
      </div>
      <EmpowerLevelValue
        label="Current"
        level={goal.currentLevelName}
        date={goal.currentDate}
        fill={goal.currentLevelFillHex}
        font={goal.currentLevelFontHex}
      />
      <label>
        <span>Level Achieved</span>
        <select value={levelId} disabled={saving || disabled} onChange={(event) => setLevelId(event.target.value)}>
          <option value="">Select goal level</option>
          {levels.map((level) => <option value={level.id} key={level.id}>{level.name}</option>)}
        </select>
      </label>
      <label>
        <span>Date Achieved</span>
        <input type="date" value={dateAchieved} disabled={saving || disabled} onChange={(event) => setDateAchieved(event.target.value)} />
      </label>
      <Button variant="primary" size="small"
        type="button"

        disabled={saving || disabled || !levelId || !dateAchieved}
        onClick={() => void save()}
      >
        {saving ? <RefreshCw className="spin" size={16} /> : <Save size={16} />}
        {saving ? 'Saving…' : goal.currentLevelId ? 'Save' : 'Add'}
      </Button>
      {entryError ? <span className="ipp-empower-card-error" role="alert">{entryError}</span> : null}
    </article>
  )
}

function MathematicsPreviewCard({ goal, layout }: {
  goal: StudentPlanMathematicsGoal
  layout: 'single' | 'dual'
}) {
  return (
    <article className="ipp-mathematics-preview-card">
      <span>{goal.columnTitle}</span>
      <strong>{goal.name}</strong>
      {layout === 'single' ? (
        <EmpowerLevelValue
          label="Current"
          level={goal.currentLevelName}
          date={goal.currentDate}
          fill={goal.currentLevelFillHex}
          font={goal.currentLevelFontHex}
        />
      ) : (
        <div className="ipp-empower-progress">
          <EmpowerLevelValue
            label="Initial"
            level={goal.initialLevelName}
            date={goal.initialDate}
            fill={goal.initialLevelFillHex}
            font={goal.initialLevelFontHex}
          />
          <span className="ipp-empower-progress-arrow" aria-hidden="true">→</span>
          <EmpowerLevelValue
            label="Current"
            level={goal.currentLevelName}
            date={goal.currentDate}
            fill={goal.currentLevelFillHex}
            font={goal.currentLevelFontHex}
          />
        </div>
      )}
    </article>
  )
}

function FmcsFoundationsDocument({ response, loading, error, savingGoalId, initializingOutcome, onSelectOutcome, onSave }: {
  response: StudentPlanFmcsResponse | null
  loading: boolean
  error: string | null
  savingGoalId: string | null
  initializingOutcome: boolean
  onSelectOutcome: (outcome: string) => Promise<void>
  onSave: (goal: StudentPlanFmcsGoal, command: StudentPlanFmcsProgressCommand) => Promise<void>
}) {
  const outcomes = useMemo(
    () => [...new Set((response?.goals ?? []).map((goal) => goal.outcome))],
    [response],
  )
  const [outcome, setOutcome] = useState('')
  const [layout, setLayout] = useState<'single' | 'multi'>('single')
  const [outcomeError, setOutcomeError] = useState<string | null>(null)

  const selectOutcome = async (nextOutcome: string) => {
    setOutcome(nextOutcome)
    setOutcomeError(null)
    if (!nextOutcome) return
    try {
      await onSelectOutcome(nextOutcome)
    } catch (requestError) {
      setOutcomeError(requestError instanceof Error
        ? requestError.message
        : 'The selected FMCS Foundations Outcome could not be prepared.')
    }
  }

  const goals = (response?.goals ?? []).filter((goal) => goal.outcome === outcome)
  const visualOutcomes = outcomes.filter((candidate) =>
    candidate === outcome || (response?.goals ?? []).some((goal) => goal.outcome === candidate && goal.progressId),
  )

  return (
    <div className="ipp-module-document-body ipp-fmcs-document">
      {loading && !response ? (
        <div className="ipp-module-loading"><RefreshCw className="spin" size={18} />Loading FMCS Foundations goals…</div>
      ) : error ? (
        <div className="error-banner"><CircleAlert size={18} />{error}</div>
      ) : response ? (
        <>
          <div className="ipp-mathematics-toolbar ipp-no-print">
            <div className="ipp-fmcs-filters">
              <label>
                <span>Outcome</span>
                <select value={outcome} disabled={initializingOutcome} onChange={(event) => void selectOutcome(event.target.value)}>
                  <option value="">Select outcome</option>
                  {outcomes.map((value) => <option value={value} key={value}>{value}</option>)}
                </select>
              </label>
              {initializingOutcome ? <span className="ipp-fmcs-filter-status"><RefreshCw className="spin" size={13} />Preparing goal records…</span> : null}
              {outcomeError ? <span className="ipp-empower-card-error" role="alert">{outcomeError}</span> : null}
            </div>
            <fieldset className="ipp-mathematics-layout-toggle">
              <legend>Visual and document layout</legend>
              <Button variant={layout === 'single' ? 'primary' : 'secondary'} size="small" aria-pressed={layout === 'single'} type="button"  onClick={() => setLayout('single')}>
                Single Value
              </Button>
              <Button variant={layout === 'multi' ? 'primary' : 'secondary'} size="small" aria-pressed={layout === 'multi'} type="button"  onClick={() => setLayout('multi')}>
                Multi Value
              </Button>
            </fieldset>
          </div>

          <div className="ipp-goal-scroll-area" role="region" aria-label="Foundations goals and plan visual" tabIndex={0}>
          {outcome ? <section className="ipp-mathematics-entry" aria-labelledby="ipp-fmcs-entry-title">
            <header>
              <div>
                <span>Record progress</span>
                <h4 id="ipp-fmcs-entry-title">{outcome}</h4>
              </div>
              <strong>{goals.length} tasks</strong>
            </header>
            <div className="ipp-mathematics-entry-list">
              {goals.map((goal) => (
                <FmcsGoalEntry
                  key={goal.goalId}
                  goal={goal}
                  levels={response.levels}
                  saving={savingGoalId === goal.goalId}
                  disabled={savingGoalId !== null && savingGoalId !== goal.goalId}
                  onSave={onSave}
                />
              ))}
            </div>
          </section> : (
            <div className="ipp-fmcs-select-prompt">Select an Outcome to add any missing Student - IPP Level records and record progress.</div>
          )}

          <section className="ipp-mathematics-preview" aria-labelledby="ipp-fmcs-preview-title">
            <header>
              <div>
                <span>Plan visual</span>
                <h4 id="ipp-fmcs-preview-title">FMCS Foundations</h4>
              </div>
              <strong>{layout === 'single' ? 'Current achievement and date' : 'Initial and current achievement'}</strong>
            </header>
            <div className="ipp-mathematics-rating-key">
              {response.levels.map((level) => (
                <span key={level.id} style={{ backgroundColor: level.fillHex, color: level.fontHex }}>{level.name}</span>
              ))}
            </div>
            <div className="ipp-fmcs-outcomes">
              {visualOutcomes.map((visualOutcome) => (
                <section className="ipp-fmcs-outcome" key={visualOutcome}>
                  <h5>{visualOutcome}</h5>
                  <div className="ipp-mathematics-card-grid">
                    {response.goals.filter((goal) => goal.outcome === visualOutcome).map((goal) => (
                      <FmcsPreviewCard key={goal.goalId} goal={goal} layout={layout} />
                    ))}
                  </div>
                </section>
              ))}
            </div>
          </section>
          </div>
        </>
      ) : null}
    </div>
  )
}

function FmcsGoalEntry({ goal, levels, saving, disabled, onSave }: {
  goal: StudentPlanFmcsGoal
  levels: StudentPlanFmcsLevelOption[]
  saving: boolean
  disabled: boolean
  onSave: (goal: StudentPlanFmcsGoal, command: StudentPlanFmcsProgressCommand) => Promise<void>
}) {
  const [levelId, setLevelId] = useState(goal.currentLevelId ?? '')
  const [dateAchieved, setDateAchieved] = useState(toPlanDateInput(goal.currentDate))
  const [entryError, setEntryError] = useState<string | null>(null)

  useEffect(() => {
    setLevelId(goal.currentLevelId ?? '')
    setDateAchieved(toPlanDateInput(goal.currentDate))
    setEntryError(null)
  }, [goal.currentDate, goal.currentLevelId, goal.eTag])

  const save = async () => {
    if (!levelId || !dateAchieved) {
      setEntryError('Select a rating and Date Achieved.')
      return
    }
    setEntryError(null)
    try {
      await onSave(goal, { levelId, dateAchieved })
    } catch (requestError) {
      setEntryError(requestError instanceof Error ? requestError.message : 'This FMCS Foundations goal could not be saved.')
    }
  }

  return (
    <article className="ipp-mathematics-entry-row">
      <div>
        <strong>{goal.name}</strong>
        <span>{goal.description || goal.columnTitle}</span>
      </div>
      <EmpowerLevelValue
        label="Current"
        level={goal.currentLevelName}
        date={goal.currentDate}
        fill={goal.currentLevelFillHex}
        font={goal.currentLevelFontHex}
      />
      <label>
        <span>Level Achieved</span>
        <select value={levelId} disabled={saving || disabled} onChange={(event) => setLevelId(event.target.value)}>
          <option value="">Select goal level</option>
          {levels.map((level) => <option value={level.id} key={level.id}>{level.name}</option>)}
        </select>
      </label>
      <label>
        <span>Date Achieved</span>
        <input type="date" value={dateAchieved} disabled={saving || disabled} onChange={(event) => setDateAchieved(event.target.value)} />
      </label>
      <Button variant="primary" size="small"
        type="button"

        disabled={saving || disabled || !levelId || !dateAchieved}
        onClick={() => void save()}
      >
        {saving ? <RefreshCw className="spin" size={16} /> : <Save size={16} />}
        {saving ? 'Saving…' : goal.currentLevelId ? 'Save' : 'Add'}
      </Button>
      {entryError ? <span className="ipp-empower-card-error" role="alert">{entryError}</span> : null}
    </article>
  )
}

function FmcsPreviewCard({ goal, layout }: {
  goal: StudentPlanFmcsGoal
  layout: 'single' | 'multi'
}) {
  return (
    <article className="ipp-mathematics-preview-card">
      <span>{goal.columnTitle}</span>
      <strong>{goal.name}</strong>
      {layout === 'single' ? (
        <EmpowerLevelValue
          label="Current"
          level={goal.currentLevelName}
          date={goal.currentDate}
          fill={goal.currentLevelFillHex}
          font={goal.currentLevelFontHex}
        />
      ) : (
        <div className="ipp-empower-progress">
          <EmpowerLevelValue
            label="Initial"
            level={goal.initialLevelName}
            date={goal.initialDate}
            fill={goal.initialLevelFillHex}
            font={goal.initialLevelFontHex}
          />
          <span className="ipp-empower-progress-arrow" aria-hidden="true">→</span>
          <EmpowerLevelValue
            label="Current"
            level={goal.currentLevelName}
            date={goal.currentDate}
            fill={goal.currentLevelFillHex}
            font={goal.currentLevelFontHex}
          />
        </div>
      )}
    </article>
  )
}

function compareProgressionGrades(left: string, right: string) {
  const order = (value: string) => {
    if (/kindergarten/i.test(value)) return 0
    const match = value.match(/\d+/)
    return match ? Number(match[0]) : Number.MAX_SAFE_INTEGER
  }
  return order(left) - order(right) || left.localeCompare(right)
}

function WordStudyDialog({
  record,
  options,
  optionsLoading,
  optionsError,
  onRetryOptions,
  onClose,
  onSave,
  onDelete,
}: {
  record: StudentPlanWordStudyRecord | null
  options: StudentPlanWordStudyOptionsResponse | null
  optionsLoading: boolean
  optionsError: string | null
  onRetryOptions: () => void
  onClose: () => void
  onSave: (command: StudentPlanWordStudyCommand, record: StudentPlanWordStudyRecord | null) => Promise<void>
  onDelete: (record: StudentPlanWordStudyRecord) => Promise<void>
}) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const [termStartDate, setTermStartDate] = useState(toPlanDateInput(record?.termStartDate))
  const [startingLevelId, setStartingLevelId] = useState(record?.startingLevelId ?? '')
  const [termEndDate, setTermEndDate] = useState(toPlanDateInput(record?.termEndDate))
  const [finishingLevelId, setFinishingLevelId] = useState(record?.finishingLevelId ?? '')
  const [saving, setSaving] = useState(false)
  const [deleting, setDeleting] = useState(false)
  const [dialogError, setDialogError] = useState<string | null>(null)

  useEffect(() => {
    const dialog = dialogRef.current
    if (dialog && !dialog.open) dialog.showModal()
  }, [])

  const close = () => {
    if (saving || deleting) return
    dialogRef.current?.close()
    onClose()
  }

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setDialogError(null)
    if (!termStartDate) {
      setDialogError('Enter a Term Starting Date.')
      return
    }
    if (!options?.stages.some((stage) => stage.id === startingLevelId)) {
      setDialogError('Select a valid WTW Starting Level.')
      return
    }
    if (Boolean(termEndDate) !== Boolean(finishingLevelId)) {
      setDialogError('Enter both the Term Ending Date and WTW Ending Level, or leave both blank.')
      return
    }
    if (termEndDate && termEndDate < termStartDate) {
      setDialogError('Term Ending Date cannot be before Term Starting Date.')
      return
    }
    if (finishingLevelId && !options.stages.some((stage) => stage.id === finishingLevelId)) {
      setDialogError('Select a valid WTW Ending Level.')
      return
    }

    try {
      setSaving(true)
      await onSave({
        termStartDate,
        startingLevelId,
        termEndDate: termEndDate || null,
        finishingLevelId: finishingLevelId || null,
      }, record)
      dialogRef.current?.close()
      onClose()
    } catch (requestError) {
      setDialogError(requestError instanceof Error
        ? requestError.message
        : 'The Word Study record could not be saved.')
    } finally {
      setSaving(false)
    }
  }

  const remove = async () => {
    if (!record || !window.confirm('Delete the Word Study record starting ' + formatPlanDate(record.termStartDate) + '?')) return
    setDialogError(null)
    try {
      setDeleting(true)
      await onDelete(record)
      dialogRef.current?.close()
      onClose()
    } catch (requestError) {
      setDialogError(requestError instanceof Error
        ? requestError.message
        : 'The Word Study record could not be deleted.')
    } finally {
      setDeleting(false)
    }
  }

  const stageOption = (stage: StudentPlanWordStudyStageOption) => (
    <option value={stage.id} key={stage.id}>{stage.display}</option>
  )

  return (
    <dialog
      ref={dialogRef}
      className="ipp-attendance-dialog ipp-intervention-dialog ipp-word-study-dialog"
      aria-labelledby="ipp-word-study-dialog-title"
      onCancel={(event) => { event.preventDefault(); close() }}
    >
      <form method="dialog" onSubmit={(event) => void submit(event)}>
        <header>
          <div>
            <span>Word Study</span>
            <h2 id="ipp-word-study-dialog-title">{record ? 'Update Word Study record' : 'Add Word Study record'}</h2>
          </div>
          <Button variant="ghost" size="small" className="ipp-button-on-dark" type="button" aria-label="Close Word Study form" onClick={close} disabled={saving || deleting}>
            <X size={16} />
          </Button>
        </header>
        <div className="ipp-attendance-dialog-body ipp-intervention-dialog-body">
          <p>Record the student’s Words Their Way stage at the beginning and, when available, the end of the term.</p>
          {optionsLoading && !options ? (
            <div className="ipp-module-loading"><RefreshCw className="spin" size={18} />Loading Words Their Way stages…</div>
          ) : optionsError && !options ? (
            <div className="error-banner" role="alert">
              <CircleAlert size={18} />
              <span>{optionsError}</span>
              <Button variant="secondary" size="small" type="button"  onClick={onRetryOptions}>Try again</Button>
            </div>
          ) : null}
          {dialogError ? <div className="error-banner" role="alert"><CircleAlert size={18} />{dialogError}</div> : null}
          {options ? (
            <div className="ipp-intervention-fields ipp-word-study-fields">
              <label>
                <span>Term starting date</span>
                <input type="date" value={termStartDate} required onChange={(event) => setTermStartDate(event.target.value)} />
              </label>
              <label>
                <span>Starting stage and skill</span>
                <select value={startingLevelId} required onChange={(event) => setStartingLevelId(event.target.value)}>
                  <option value="">Select starting stage and skill</option>
                  {options.stages.map(stageOption)}
                </select>
              </label>
              <label>
                <span>Term ending date</span>
                <input type="date" min={termStartDate || undefined} value={termEndDate} onChange={(event) => setTermEndDate(event.target.value)} />
                <small>Optional until the term is complete.</small>
              </label>
              <label>
                <span>Finishing stage and skill</span>
                <select value={finishingLevelId} onChange={(event) => setFinishingLevelId(event.target.value)}>
                  <option value="">Select finishing stage and skill</option>
                  {options.stages.map(stageOption)}
                </select>
                <small>Required when a term ending date is entered.</small>
              </label>
            </div>
          ) : null}
        </div>
        <footer>
          {record ? (
            <Button variant="danger-soft" size="small" type="button"  onClick={() => void remove()} disabled={saving || deleting}>
              {deleting ? <RefreshCw className="spin" size={16} /> : <Trash2 size={16} />}
              {deleting ? 'Deleting…' : 'Delete'}
            </Button>
          ) : null}
          <span className="ipp-dialog-footer-spacer" />
          <Button variant="secondary" size="small" type="button"  onClick={close} disabled={saving || deleting}>Cancel</Button>
          <Button variant="primary" size="small" type="submit"  disabled={saving || deleting || !options}>
            {saving ? <RefreshCw className="spin" size={16} /> : <Save size={16} />}
            {saving ? 'Saving…' : record ? 'Save record' : 'Add record'}
          </Button>
        </footer>
      </form>
    </dialog>
  )
}

function WritingSnapshotSample({ snapshot, contentUrl }: {
  snapshot: StudentPlanWritingSnapshotRecord
  contentUrl: (snapshotId: string, kind: 'file' | 'image') => string
}) {
  return <>
    {snapshot.hasWritingSampleImage ? <figure className="ipp-writing-snapshot-image"><img src={contentUrl(snapshot.id, 'image')} alt={`Writing sample added ${formatPlanDate(snapshot.commentDate)}`} loading="lazy" /><figcaption>Writing sample image</figcaption></figure> : null}
    {snapshot.hasWritingSampleFile ? <a className="ipp-writing-snapshot-file ipp-no-print" href={contentUrl(snapshot.id, 'file')}><FileText size={19} aria-hidden="true" /><span><strong>{snapshot.writingSampleFileName || 'Writing sample file'}</strong><small>Download attached writing sample</small></span><Download size={16} aria-hidden="true" /></a> : null}
  </>
}

function WritingSnapshotDocument({ response, loading, error, onEdit, contentUrl }: {
  response: StudentPlanWritingSnapshotsResponse | null
  loading: boolean
  error: string | null
  onEdit: (snapshot: StudentPlanWritingSnapshotRecord) => void
  contentUrl: (snapshotId: string, kind: 'file' | 'image') => string
}) {
  const snapshots = response?.snapshots ?? []
  const [viewing, setViewing] = useState<StudentPlanWritingSnapshotRecord | null>(null)
  const viewTrigger = useRef<HTMLButtonElement | null>(null)
  function closeView() { setViewing(null); requestAnimationFrame(() => viewTrigger.current?.focus({ preventScroll: true })) }
  useEffect(() => { setViewing(null) }, [response?.planId])

  return <div className="ipp-module-document-body ipp-writing-snapshot-document" aria-busy={loading}>
    {loading && !response ? <div className="ipp-module-loading"><RefreshCw className="spin" size={18} />Loading writing snapshots…</div>
      : error ? <div className="error-banner" role="alert"><CircleAlert size={18} />{error}</div>
      : !snapshots.length ? <div className="ipp-intervention-empty">No writing snapshots have been recorded.</div>
      : <>
        <p className="ipp-writing-snapshot-summary">{snapshots.length} {snapshots.length === 1 ? 'snapshot' : 'snapshots'}</p>
        <div className="ipp-module-scroll-area ipp-writing-snapshot-scroll">
          <div className="ipp-writing-snapshot-list">{snapshots.map((snapshot, index) => <article className="ipp-writing-snapshot-card" key={snapshot.id}>
            <header><h4>Writing snapshot {index + 1}</h4><span>{formatPlanDate(snapshot.commentDate)}</span></header>
            <div className="ipp-writing-snapshot-content">
              <span className={`ipp-writing-snapshot-export ${snapshot.includeInExport ? 'included' : ''}`}><Printer size={14} aria-hidden="true" />{snapshot.includeInExport ? 'Included in export' : 'Not included in export'}</span>
              <section><h6>Evidence of development</h6><p className="ipp-writing-snapshot-description">{plainTextFromHtml(snapshot.description) || 'No evidence of development recorded.'}</p></section>
              <WritingSnapshotSample snapshot={snapshot} contentUrl={contentUrl} />
            </div>
            <footer><div><span>Added by <strong>{snapshot.addedBy || '—'}</strong></span><span>Created {formatPlanDate(snapshot.createdOn)}</span></div><div className="ipp-writing-snapshot-actions">
              <Button variant="secondary" size="small" type="button" icon={<Eye size={16} />} onClick={event => { viewTrigger.current = event.currentTarget; setViewing(snapshot) }}>View</Button>
              <Button variant="secondary" size="small" type="button" icon={<PencilLine size={16} />} onClick={() => onEdit(snapshot)}>Edit</Button>
            </div></footer>
          </article>)}</div>
        </div>
      </>}
    {viewing ? <WritingSnapshotViewDialog snapshot={viewing} contentUrl={contentUrl} onClose={closeView} /> : null}
  </div>
}

function WritingSnapshotViewDialog({ snapshot, contentUrl, onClose }: {
  snapshot: StudentPlanWritingSnapshotRecord
  contentUrl: (snapshotId: string, kind: 'file' | 'image') => string
  onClose: () => void
}) {
  const dialog = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  useEffect(() => { dialog.current?.showModal() }, [])
  return <dialog ref={dialog} className="ipp-attendance-dialog ipp-writing-snapshot-dialog ipp-writing-snapshot-view" aria-labelledby={titleId} onCancel={event => { event.preventDefault(); onClose() }}>
    <header><div><span>Writing Snapshot</span><h2 id={titleId}>View writing snapshot</h2></div><Button variant="ghost" size="small" type="button" className="ipp-button-on-dark" aria-label="Close writing snapshot view" onClick={onClose}><X size={16} /></Button></header>
    <div className="ipp-attendance-dialog-body ipp-writing-snapshot-view-body">
      <dl><div><dt>Evidence date</dt><dd>{formatPlanDate(snapshot.commentDate)}</dd></div><div><dt>Include in export</dt><dd>{snapshot.includeInExport ? 'Yes' : 'No'}</dd></div></dl>
      <section><h3>Evidence of development</h3><p>{plainTextFromHtml(snapshot.description) || 'No evidence of development recorded.'}</p></section>
      <WritingSnapshotSample snapshot={snapshot} contentUrl={contentUrl} />
      <p className="ipp-writing-snapshot-view-meta">Added by {snapshot.addedBy || '—'} · Created {formatPlanDate(snapshot.createdOn)}</p>
    </div>
    <footer><Button variant="secondary" size="small" type="button" onClick={onClose}>Close</Button></footer>
  </dialog>
}

function WritingSnapshotDialog({ snapshot, onClose, onSave, onDelete }: {
  snapshot: StudentPlanWritingSnapshotRecord | null
  onClose: () => void
  onSave: (
    command: StudentPlanWritingSnapshotCommand,
    snapshot: StudentPlanWritingSnapshotRecord | null,
  ) => Promise<void>
  onDelete: (snapshot: StudentPlanWritingSnapshotRecord) => Promise<void>
}) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const fileInputRef = useRef<HTMLInputElement>(null)
  const imageInputRef = useRef<HTMLInputElement>(null)
  const [commentDate, setCommentDate] = useState(
    toPlanDateInput(snapshot?.commentDate) || new Date().toISOString().slice(0, 10),
  )
  const [evidenceOfDevelopment, setEvidenceOfDevelopment] = useState(snapshot?.description ?? '')
  const [includeInExport, setIncludeInExport] = useState(snapshot?.includeInExport ?? true)
  const [writingSampleFile, setWritingSampleFile] = useState<File | null>(null)
  const [writingSampleImage, setWritingSampleImage] = useState<File | null>(null)
  const [saving, setSaving] = useState(false)
  const [deleting, setDeleting] = useState(false)
  const [dialogError, setDialogError] = useState<string | null>(null)

  useEffect(() => {
    const dialog = dialogRef.current
    if (dialog && !dialog.open) dialog.showModal()
  }, [])

  const close = () => {
    if (saving || deleting) return
    dialogRef.current?.close()
    onClose()
  }

  const chooseFile = (file: File | null) => {
    setWritingSampleFile(file)
    if (file) {
      setWritingSampleImage(null)
      if (imageInputRef.current) imageInputRef.current.value = ''
    }
  }

  const chooseImage = (file: File | null) => {
    setWritingSampleImage(file)
    if (file) {
      setWritingSampleFile(null)
      if (fileInputRef.current) fileInputRef.current.value = ''
    }
  }

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setDialogError(null)
    if (!commentDate) {
      setDialogError('Enter a Date of Comment.')
      return
    }
    if (!plainTextFromHtml(evidenceOfDevelopment)) {
      setDialogError('Enter Evidence of Development.')
      return
    }
    if (writingSampleFile && writingSampleFile.size > 20 * 1024 * 1024) {
      setDialogError('Writing Sample File must be 20 MB or smaller.')
      return
    }
    if (writingSampleImage && writingSampleImage.size > 8 * 1024 * 1024) {
      setDialogError('Writing Sample Image must be 8 MB or smaller.')
      return
    }
    if (writingSampleImage && !writingSampleImage.type.startsWith('image/')) {
      setDialogError('Writing Sample Image must use an image file format.')
      return
    }

    try {
      setSaving(true)
      await onSave({
        commentDate,
        evidenceOfDevelopment,
        includeInExport,
        writingSampleFile,
        writingSampleImage,
      }, snapshot)
      dialogRef.current?.close()
      onClose()
    } catch (requestError) {
      setDialogError(requestError instanceof Error
        ? requestError.message
        : 'The Writing Snapshot could not be saved.')
    } finally {
      setSaving(false)
    }
  }

  const remove = async () => {
    if (!snapshot || !window.confirm('Delete the Writing Snapshot from ' + formatPlanDate(snapshot.commentDate) + '?')) return
    setDialogError(null)
    try {
      setDeleting(true)
      await onDelete(snapshot)
      dialogRef.current?.close()
      onClose()
    } catch (requestError) {
      setDialogError(requestError instanceof Error
        ? requestError.message
        : 'The Writing Snapshot could not be deleted.')
    } finally {
      setDeleting(false)
    }
  }

  return (
    <dialog
      ref={dialogRef}
      className="ipp-attendance-dialog ipp-intervention-dialog ipp-writing-snapshot-dialog"
      aria-labelledby="ipp-writing-snapshot-dialog-title"
      onCancel={(event) => { event.preventDefault(); close() }}
    >
      <form method="dialog" onSubmit={(event) => void submit(event)}>
        <header>
          <div>
            <span>Writing Snapshot</span>
            <h2 id="ipp-writing-snapshot-dialog-title">{snapshot ? 'Update writing snapshot' : 'Add writing snapshot'}</h2>
          </div>
          <Button variant="ghost" size="small" className="ipp-button-on-dark" type="button" aria-label="Close Writing Snapshot form" onClick={close} disabled={saving || deleting}>
            <X size={16} />
          </Button>
        </header>
        <div className="ipp-attendance-dialog-body ipp-intervention-dialog-body">
          <p>Capture evidence of the student’s writing development and optionally attach the writing sample.</p>
          {dialogError ? <div className="error-banner" role="alert"><CircleAlert size={18} />{dialogError}</div> : null}
          <div className="ipp-intervention-fields ipp-writing-snapshot-fields">
            <label>
              <span>Evidence date</span>
              <input type="date" value={commentDate} required onChange={(event) => setCommentDate(event.target.value)} />
            </label>
            <label className="ipp-writing-snapshot-export-field">
              <span>Include in export</span>
              <span className="ipp-writing-snapshot-checkbox">
                <input type="checkbox" checked={includeInExport} onChange={(event) => setIncludeInExport(event.target.checked)} />
                Include this snapshot in the export
              </span>
            </label>
            <label className="full-width">
              <span>Evidence of development</span>
              <textarea value={evidenceOfDevelopment} required onChange={(event) => setEvidenceOfDevelopment(event.target.value)} />
            </label>
            <div className="full-width ipp-writing-snapshot-writing-support"><WritingReview prompt={buildWritingSnapshotPrompt(plainTextFromHtml(evidenceOfDevelopment))} disabled={saving || deleting} canReview={Boolean(plainTextFromHtml(evidenceOfDevelopment))} label="Writing snapshot writing support" description="Improve your evidence-of-development comment while keeping your observations and meaning. The writing sample is not sent to Copilot." saveInstruction="Review the suggestion and paste your chosen wording into Evidence of development, then save the snapshot." /></div>
            <label className="ipp-writing-snapshot-upload">
              <span><Paperclip size={14} /> Writing sample file</span>
              <input
                ref={fileInputRef}
                type="file"
                accept=".pdf,.doc,.docx,application/pdf,application/msword,application/vnd.openxmlformats-officedocument.wordprocessingml.document"
                onChange={(event) => chooseFile(event.target.files?.[0] ?? null)}
              />
              <small>PDF or Word, up to 20 MB.{snapshot?.hasWritingSampleFile ? ` Current: ${snapshot.writingSampleFileName || 'attached file'}.` : ''}</small>
            </label>
            <label className="ipp-writing-snapshot-upload">
              <span><ImageIcon size={14} /> Writing sample image</span>
              <input
                ref={imageInputRef}
                type="file"
                accept="image/*"
                onChange={(event) => chooseImage(event.target.files?.[0] ?? null)}
              />
              <small>Image, up to 8 MB.{snapshot?.hasWritingSampleImage ? ' A writing sample image is currently attached.' : ''}</small>
            </label>
            <small className="full-width">Word documents cannot be displayed within the plan. Attach them separately when exporting.</small>
          </div>
          {(writingSampleFile || writingSampleImage) && snapshot && (snapshot.hasWritingSampleFile || snapshot.hasWritingSampleImage) ? (
            <div className="ipp-writing-snapshot-replace-notice">
              <CircleAlert size={15} /> The selected upload will replace the existing writing sample attachment.
            </div>
          ) : null}
        </div>
        <footer>
          {snapshot ? (
            <Button variant="danger-soft" size="small" type="button"  onClick={() => void remove()} disabled={saving || deleting}>
              {deleting ? <RefreshCw className="spin" size={16} /> : <Trash2 size={16} />}
              {deleting ? 'Deleting…' : 'Delete'}
            </Button>
          ) : null}
          <span className="ipp-dialog-footer-spacer" />
          <Button variant="secondary" size="small" type="button"  onClick={close} disabled={saving || deleting}>Cancel</Button>
          <Button variant="primary" size="small" type="submit"  disabled={saving || deleting}>
            {saving ? <RefreshCw className="spin" size={16} /> : <Save size={16} />}
            {saving ? 'Saving…' : snapshot ? 'Save snapshot' : 'Add snapshot'}
          </Button>
        </footer>
      </form>
    </dialog>
  )
}

function TeacherCommentsDocument({ response, loading, error, sections, onEdit }: {
  response: StudentPlanTeacherCommentsResponse | null
  loading: boolean
  error: string | null
  sections: StudentPlanModule[]
  onEdit: (comment: StudentPlanTeacherCommentRecord) => void
}) {
  const [expanded, setExpanded] = useState<Set<string>>(() => new Set())
  const detailId = useId()
  useEffect(() => { setExpanded(new Set()) }, [response?.planId])
  const comments = response?.comments ?? []
  const sectionOrder = new Map(sections.map((section, index) => [section.id, index]))
  const groupedMap = comments.reduce((groups, comment) => {
    const key = comment.sectionId ?? 'general'
    const group = groups.get(key) ?? []
    group.push(comment)
    groups.set(key, group)
    return groups
  }, new Map<string, StudentPlanTeacherCommentRecord[]>())
  const grouped = Array.from(groupedMap.entries())
    .sort(([left], [right]) => (sectionOrder.get(left) ?? 9999) - (sectionOrder.get(right) ?? 9999))

  return (
    <div className="ipp-module-document-body ipp-teacher-comments-document">
      {loading && !response ? (
        <div className="ipp-module-loading"><RefreshCw className="spin" size={18} />Loading teacher comments…</div>
      ) : error ? (
        <div className="error-banner" role="alert"><CircleAlert size={18} />{error}</div>
      ) : comments.length === 0 ? (
        <div className="ipp-intervention-empty">No teacher comments or next steps have been recorded.</div>
      ) : (
        <>
          <p className="ipp-teacher-comment-summary">{comments.length} {comments.length === 1 ? 'comment' : 'comments'} · {grouped.length} {grouped.length === 1 ? 'section' : 'sections'}</p>
          <div className="ipp-module-scroll-area ipp-teacher-comment-scroll">
          <div className="ipp-teacher-comment-groups">
          {grouped.map(([sectionId, sectionComments]) => (
            <section className="ipp-teacher-comment-group" key={sectionId}>
              <header className="ipp-teacher-comment-group-header"><h4>{sectionComments[0]?.sectionName || sections.find((section) => section.id === sectionId)?.name || 'Plan section'}</h4><span>{sectionComments.length} {sectionComments.length === 1 ? 'comment' : 'comments'}</span></header>
              <div className="ipp-teacher-comment-list">
                {sectionComments.map((comment, index) => (
                  <article className={`ipp-teacher-comment-card${expanded.has(comment.id) ? ' details-open' : ''}`} key={comment.id}>
                    <header className="ipp-teacher-comment-card-header"><h5>Comment {index + 1}</h5><span>{formatPlanDate(comment.commentDate)}</span></header>
                    <div className="ipp-teacher-comment-content" id={`${detailId}-${comment.id}`}>
                      <span className={`ipp-teacher-comment-export ${comment.includeInExport ? 'included' : ''}`}><Printer size={14} aria-hidden="true" />{comment.includeInExport ? 'Included in export' : 'Not included in export'}</span>
                      <section><h6>Comments and next steps</h6><p>{plainTextFromHtml(comment.commentsAndNextSteps) || 'No comments recorded.'}</p></section>
                      {plainTextFromHtml(comment.additionalObservations) ? <section className="ipp-teacher-comment-observations"><h6>Additional observations</h6><p>{plainTextFromHtml(comment.additionalObservations)}</p></section> : null}
                    </div>
                    <footer>
                      <span>Added by <strong>{comment.addedBy || '—'}</strong></span>
                      <div className="ipp-teacher-comment-actions">
                        <Button variant="secondary" size="small" type="button" icon={<Eye size={16} />} aria-expanded={expanded.has(comment.id)} aria-controls={`${detailId}-${comment.id}`} onClick={() => setExpanded(current => { const next = new Set(current); if (next.has(comment.id)) next.delete(comment.id); else next.add(comment.id); return next })}>{expanded.has(comment.id) ? 'Hide details' : 'View details'}</Button>
                        <Button variant="secondary" size="small" type="button" icon={<PencilLine size={16} />} onClick={() => onEdit(comment)}>Edit</Button>
                      </div>
                    </footer>
                  </article>
                ))}
              </div>
            </section>
          ))}
          </div>
          </div>
        </>
      )}
    </div>
  )
}

function TeacherCommentDialog({ comment, sections, onClose, onSave, onDelete }: {
  comment: StudentPlanTeacherCommentRecord | null
  sections: StudentPlanModule[]
  onClose: () => void
  onSave: (command: StudentPlanTeacherCommentCommand, comment: StudentPlanTeacherCommentRecord | null) => Promise<void>
  onDelete: (comment: StudentPlanTeacherCommentRecord) => Promise<void>
}) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const [sectionId, setSectionId] = useState(comment?.sectionId ?? '')
  const [commentDate, setCommentDate] = useState(
    toPlanDateInput(comment?.commentDate) || new Date().toISOString().slice(0, 10),
  )
  const [commentsAndNextSteps, setCommentsAndNextSteps] = useState(comment?.commentsAndNextSteps ?? '')
  const [additionalObservations, setAdditionalObservations] = useState(comment?.additionalObservations ?? '')
  const [includeInExport, setIncludeInExport] = useState(comment?.includeInExport ?? true)
  const [saving, setSaving] = useState(false)
  const [deleting, setDeleting] = useState(false)
  const [dialogError, setDialogError] = useState<string | null>(null)

  useEffect(() => {
    const dialog = dialogRef.current
    if (dialog && !dialog.open) dialog.showModal()
  }, [])

  const close = () => {
    if (saving || deleting) return
    dialogRef.current?.close()
    onClose()
  }

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setDialogError(null)
    if (sectionId && !sections.some((section) => section.id === sectionId)) {
      setDialogError('Select an available plan Section.')
      return
    }
    if (!commentDate) {
      setDialogError('Enter a Date of Comment.')
      return
    }
    if (!plainTextFromHtml(commentsAndNextSteps)) {
      setDialogError('Enter Comments and Next Steps.')
      return
    }
    try {
      setSaving(true)
      await onSave({
        sectionId: sectionId || null,
        commentDate,
        commentsAndNextSteps,
        additionalObservations: additionalObservations.trim() || null,
        includeInExport,
      }, comment)
      dialogRef.current?.close()
      onClose()
    } catch (requestError) {
      setDialogError(requestError instanceof Error ? requestError.message : 'The Teacher Comment could not be saved.')
    } finally {
      setSaving(false)
    }
  }

  const remove = async () => {
    if (!comment || !window.confirm('Delete this Teacher Comment and Next Steps record?')) return
    setDialogError(null)
    try {
      setDeleting(true)
      await onDelete(comment)
      dialogRef.current?.close()
      onClose()
    } catch (requestError) {
      setDialogError(requestError instanceof Error ? requestError.message : 'The Teacher Comment could not be deleted.')
    } finally {
      setDeleting(false)
    }
  }

  return (
    <dialog ref={dialogRef} className="ipp-attendance-dialog ipp-intervention-dialog ipp-teacher-comment-dialog" aria-labelledby="ipp-teacher-comment-dialog-title" onCancel={(event) => { event.preventDefault(); close() }}>
      <form method="dialog" onSubmit={(event) => void submit(event)}>
        <header>
          <div>
            <span>Teacher Comment and Next Steps</span>
            <h2 id="ipp-teacher-comment-dialog-title">{comment ? 'Update comment' : 'Add comment'}</h2>
          </div>
          <Button variant="ghost" size="small" className="ipp-button-on-dark" type="button" aria-label="Close Teacher Comment form" onClick={close} disabled={saving || deleting}><X size={16} /></Button>
        </header>
        <div className="ipp-attendance-dialog-body ipp-intervention-dialog-body">
          <p>Record comments and next steps against one of the modules selected for this annual plan.</p>
          {dialogError ? <div className="error-banner" role="alert"><CircleAlert size={18} />{dialogError}</div> : null}
          <div className="ipp-intervention-fields ipp-teacher-comment-fields">
            <label>
              <span>Section</span>
              <select value={sectionId} onChange={(event) => setSectionId(event.target.value)}>
                <option value="">General Comments (no section)</option>
                {sections.map((section) => <option value={section.id} key={section.id}>{section.name}</option>)}
              </select>
            </label>
            <label>
              <span>Date of comment</span>
              <input type="date" value={commentDate} required onChange={(event) => setCommentDate(event.target.value)} />
            </label>
            <label className="full-width">
              <span>Comments and next steps</span>
              <textarea value={commentsAndNextSteps} required onChange={(event) => setCommentsAndNextSteps(event.target.value)} />
            </label>
            <label className="full-width">
              <span>Additional observations</span>
              <textarea value={additionalObservations} onChange={(event) => setAdditionalObservations(event.target.value)} />
            </label>
            <label className="full-width ipp-writing-snapshot-export-field">
              <span>Include in export</span>
              <span className="ipp-writing-snapshot-checkbox">
                <input type="checkbox" checked={includeInExport} onChange={(event) => setIncludeInExport(event.target.checked)} />
                Include this comment in the export
              </span>
            </label>
          </div>
        </div>
        <footer>
          {comment ? <Button variant="danger-soft" size="small" type="button"  onClick={() => void remove()} disabled={saving || deleting}>{deleting ? <RefreshCw className="spin" size={16} /> : <Trash2 size={16} />}{deleting ? 'Deleting…' : 'Delete'}</Button> : null}
          <span className="ipp-dialog-footer-spacer" />
          <Button variant="secondary" size="small" type="button"  onClick={close} disabled={saving || deleting}>Cancel</Button>
          <Button variant="primary" size="small" type="submit"  disabled={saving || deleting}>{saving ? <RefreshCw className="spin" size={16} /> : <Save size={16} />}{saving ? 'Saving…' : comment ? 'Save comment' : 'Add comment'}</Button>
        </footer>
      </form>
    </dialog>
  )
}

function SignaturesDocument({ response, loading, error, onAdd, onEdit, onReorder, managerOpen, onManagerOpenChange, onCheckStatus }: {
  response: StudentPlanSignaturesResponse | null
  loading: boolean
  error: string | null
  onAdd: () => void
  onEdit: (signature: StudentPlanSignatureRecord) => void
  onReorder: (ordered: StudentPlanSignatureRecord[]) => Promise<StudentPlanSignaturesResponse>
  managerOpen: boolean
  onManagerOpenChange: (open: boolean) => void
  onCheckStatus: (signal: AbortSignal) => Promise<StudentPlanEnvelopeStatusResponse>
}) {
  const managerId = useId()
  const managerCloseRef = useRef<HTMLButtonElement>(null)
  const statusController = useRef<AbortController | null>(null)
  const [envelopeStatus, setEnvelopeStatus] = useState<StudentPlanEnvelopeStatusResponse | null>(null)
  const [checkingStatus, setCheckingStatus] = useState(false)
  const [statusError, setStatusError] = useState<string | null>(null)
  const [draftSignatures, setDraftSignatures] = useState<StudentPlanSignatureRecord[]>([])
  const [draggedSignatureId, setDraggedSignatureId] = useState<string | null>(null)
  const [reordering, setReordering] = useState(false)
  const [reorderError, setReorderError] = useState<string | null>(null)

  useEffect(() => {
    if (managerOpen) managerCloseRef.current?.focus()
  }, [managerOpen])

  useEffect(() => {
    statusController.current?.abort()
    setEnvelopeStatus(current => current?.runVersion === response?.envelope?.runVersion ? current : null)
    setStatusError(null)
    setCheckingStatus(false)
    return () => statusController.current?.abort()
  }, [response?.envelope?.runVersion])

  const checkStatus = async () => {
    if (!response?.envelope?.canCheckStatus || checkingStatus) return
    const controller = new AbortController()
    statusController.current = controller
    setCheckingStatus(true)
    setStatusError(null)
    try {
      const next = await onCheckStatus(controller.signal)
      if (!controller.signal.aborted && (next.runVersion === response.envelope.runVersion
        || next.runVersion === next.signatures?.envelope?.runVersion)) setEnvelopeStatus(next)
    } catch (requestError) {
      if (!controller.signal.aborted) setStatusError(requestError instanceof Error ? requestError.message : 'Envelope status could not be checked.')
    } finally {
      if (!controller.signal.aborted) setCheckingStatus(false)
    }
  }

  useEffect(() => {
    if (!reordering) setDraftSignatures(response?.signatures ?? [])
  }, [reordering, response])

  const allAssigned = draftSignatures.every((signature) => signature.stateCode === 0 && signature.statusCode === 1)
  const canReorder = draftSignatures.length > 1 && allAssigned && !reordering
  const rendererSignatures = draftSignatures.filter(
    (signature) => signature.statusLabel.toLocaleLowerCase() !== 'cancelled',
  )
  const designationIssues = response?.signatureReadinessIssues ?? []
  const needsDesignation = (signer: StudentPlanSignatureRecord) =>
    signer.recipientType === 2 && signer.stateCode === 0 && designationIssues.length > 0

  const applyOrder = async (ordered: StudentPlanSignatureRecord[]) => {
    if (!canReorder) return
    const optimistic = ordered.map((signature, index) => ({ ...signature, signatoryOrder: index + 1 }))
    setDraftSignatures(optimistic)
    setReorderError(null)
    setReordering(true)
    try {
      const next = await onReorder(ordered)
      setDraftSignatures(next.signatures)
    } catch (requestError) {
      setDraftSignatures(response?.signatures ?? [])
      setReorderError(requestError instanceof Error ? requestError.message : 'The signature order could not be saved.')
    } finally {
      setReordering(false)
      setDraggedSignatureId(null)
    }
  }

  const moveSignature = (id: string, offset: number) => {
    const currentIndex = draftSignatures.findIndex((signature) => signature.id === id)
    const nextIndex = currentIndex + offset
    if (!canReorder || currentIndex < 0 || nextIndex < 0 || nextIndex >= draftSignatures.length) return
    const ordered = [...draftSignatures]
    const [moved] = ordered.splice(currentIndex, 1)
    ordered.splice(nextIndex, 0, moved)
    void applyOrder(ordered)
  }

  const dropSignature = (event: DragEvent<HTMLElement>, targetId: string) => {
    event.preventDefault()
    const sourceId = draggedSignatureId || event.dataTransfer.getData('text/plain')
    const sourceIndex = draftSignatures.findIndex((signature) => signature.id === sourceId)
    const targetIndex = draftSignatures.findIndex((signature) => signature.id === targetId)
    if (!canReorder || sourceIndex < 0 || targetIndex < 0 || sourceIndex === targetIndex) {
      setDraggedSignatureId(null)
      return
    }
    const ordered = [...draftSignatures]
    const [moved] = ordered.splice(sourceIndex, 1)
    ordered.splice(targetIndex, 0, moved)
    void applyOrder(ordered)
  }

  return (
    <div className={`ipp-signature-module-layout${managerOpen ? ' manager-open' : ''}`}>
      <div className="ipp-module-document-body ipp-signature-document">
        {designationIssues.length > 0 ? (
          <div className="ipp-signature-designation-warning ipp-no-print" role="alert">
            <CircleAlert size={18} aria-hidden="true" />
            <div><strong>In-person signing needs attention</strong>{designationIssues.map((issue) => <p key={issue}>{issue}</p>)}</div>
          </div>
        ) : null}
        {loading && !response ? (
          <div className="ipp-module-loading"><RefreshCw className="spin" size={18} />Loading signatures…</div>
        ) : error ? (
          <div className="error-banner"><CircleAlert size={18} />{error}</div>
        ) : rendererSignatures.length === 0 ? (
          <div className="ipp-intervention-empty ipp-no-print">No signatures have been assigned to this annual plan.</div>
        ) : (
          <div className="ipp-signer-rows">
            {rendererSignatures.map((signer) => (
              <section className={`ipp-signer-row${needsDesignation(signer) ? ' ipp-signer-needs-designation' : ''}`} key={signer.id}>
                <div className="ipp-signer-renderer-heading">
                  <p>
                    <span>{signer.signatoryRoleLabel}: </span>
                    <span className="ipp-signer-name" title={`DocuSign email: ${signer.signatoryEmail}`}>
                      {signer.signatoryName}
                    </span>
                    {signer.designatedInPersonAccount ? <span className="ipp-designated-account-badge ipp-no-print"><UserRound size={14} aria-hidden="true" />Designated in-person account</span> : null}
                    {needsDesignation(signer) ? <span className="ipp-inperson-missing-badge ipp-no-print"><CircleAlert size={14} aria-hidden="true" />Designated account required</span> : null}
                  </p>
                </div>
                {signer.allowComments ? (
                  <section className="ipp-parent-comment" aria-label={`${signer.signatoryRoleLabel} comments`}>
                    <div className="ipp-parent-comment-heading"><h4>{signer.signatoryRoleLabel} Comments</h4></div>
                    <div className="ipp-parent-comment-body" />
                  </section>
                ) : null}
                <div className="ipp-signature-lines">
                  <div><span>{signer.signatoryRoleLabel} Signature</span></div>
                  <div>
                    {signer.dateSigned ? <strong>{formatPlanDate(signer.dateSigned)}</strong> : null}
                    <span>Date Signed</span>
                  </div>
                </div>
              </section>
            ))}
          </div>
        )}
      </div>

      {managerOpen ? (
        <aside id={managerId} className="ipp-signature-manager ipp-no-print" aria-label="Manage signatures">
          <header>
            <div>
              <span>DocuSign routing</span>
              <h4>Manage signatures</h4>
            </div>
            <Button ref={managerCloseRef} variant="ghost" size="small" className="ipp-button-on-dark" type="button" aria-label="Close signature manager" icon={<X size={16} aria-hidden="true" />} onClick={() => {
              onManagerOpenChange(false)
            }} />
          </header>
          <div className="ipp-signature-manager-scroll">
          <div className="ipp-signature-manager-toolbar">
            <div>
              <strong>{draftSignatures.length} {draftSignatures.length === 1 ? 'signatory' : 'signatories'}</strong>
              <span>Drag cards to set the routing order.</span>
              <section className="ipp-signature-run" aria-label="Current signature run">
                <h5>Current signature run</h5>
                <p>{response?.envelope?.hasActiveEnvelope && response.envelope.signatureCompletedDate ? 'Signature request completed'
                  : response?.envelope?.hasIncompleteEnvelope ? 'Signature request in progress. Contact a System Admin if the saved envelope is incorrect.'
                    : 'No active signature request'}</p>
                <dl>
                  <div><dt>Signature request date</dt><dd>{formatPlanDate(response?.envelope?.signatureRequestDate)}</dd></div>
                  <div><dt>Signature completed date</dt><dd>{formatPlanDate(response?.envelope?.signatureCompletedDate)}</dd></div>
                  <div><dt>Envelope status</dt><dd role="status">{envelopeStatus?.status ? envelopeStatus.status.charAt(0).toUpperCase() + envelopeStatus.status.slice(1) : response?.envelope?.canCheckStatus ? 'Not checked' : '—'}</dd>
                    {envelopeStatus ? <small>Checked {new Intl.DateTimeFormat('en-CA', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'America/Edmonton' }).format(new Date(envelopeStatus.checkedAt))} MT</small> : null}
                  </div>
                </dl>
                {response?.envelope?.canCheckStatus ? <Button variant="secondary" size="small" icon={<RefreshCw size={16} className={checkingStatus ? 'spin' : undefined} aria-hidden="true" />} disabled={checkingStatus} onClick={() => void checkStatus()}>{checkingStatus ? 'Checking…' : 'Check status'}</Button> : null}
              </section>
            </div>
            <Button variant="primary" size="small" type="button" icon={<Plus size={16} aria-hidden="true" />} onClick={onAdd}>
              Add signature
            </Button>
          </div>
          {statusError ? <div className="error-banner" role="alert"><CircleAlert size={17} aria-hidden="true" />{statusError}</div> : null}
          {designationIssues.length > 0 ? <div className="ipp-signature-designation-warning" role="alert"><CircleAlert size={18} aria-hidden="true" /><div>{designationIssues.map(issue => <p key={issue}>{issue}</p>)}</div></div> : null}
          {reorderError ? <div className="error-banner"><CircleAlert size={17} />{reorderError}</div> : null}
          {!allAssigned && draftSignatures.length > 1 ? (
            <div className="ipp-signature-order-notice"><LockKeyhole size={14} />Routing order is locked after signature requests begin.</div>
          ) : null}
          {draftSignatures.length === 0 ? (
            <div className="ipp-signature-manager-empty">No signatures have been assigned.</div>
          ) : (
            <div className={`ipp-signature-card-grid${reordering ? ' saving' : ''}`} aria-busy={reordering}>
              {draftSignatures.map((signer, index) => {
                const canEdit = signer.stateCode === 0 && signer.statusCode === 1
                return (
                  <article
                    className={`ipp-signature-card${draggedSignatureId === signer.id ? ' dragging' : ''}${needsDesignation(signer) ? ' ipp-signature-card-needs-designation' : ''}`}
                    draggable={canReorder}
                    onDragStart={(event) => {
                      setDraggedSignatureId(signer.id)
                      event.dataTransfer.effectAllowed = 'move'
                      event.dataTransfer.setData('text/plain', signer.id)
                    }}
                    onDragOver={(event) => {
                      if (canReorder) {
                        event.preventDefault()
                        event.dataTransfer.dropEffect = 'move'
                      }
                    }}
                    onDrop={(event) => dropSignature(event, signer.id)}
                    onDragEnd={() => setDraggedSignatureId(null)}
                    key={signer.id}
                  >
                    <div className="ipp-signature-card-order">
                      <GripVertical size={17} aria-hidden="true" />
                      <span>{index + 1}</span>
                    </div>
                    <div className="ipp-signature-card-copy">
                      <strong>{signer.signatoryName}</strong>
                      {signer.designatedInPersonAccount ? <span className="ipp-designated-account-badge"><UserRound size={14} aria-hidden="true" />Designated in-person account</span> : null}
                      {needsDesignation(signer) ? <span className="ipp-inperson-missing-badge"><CircleAlert size={14} aria-hidden="true" />Designated account required</span> : null}
                      <span>{signer.signatoryRoleLabel} · {signer.recipientTypeLabel}</span>
                      <small>{signer.statusLabel}{signer.allowComments ? ' · Comments allowed' : ''}</small>
                    </div>
                    <dl className="ipp-signature-card-dates">
                      <div>
                        <dt>Date requested</dt>
                        <dd>{signer.dateRequested ? formatPlanDate(signer.dateRequested) : 'Not requested'}</dd>
                      </div>
                      <div>
                        <dt>Date signed</dt>
                        <dd>{signer.dateSigned ? formatPlanDate(signer.dateSigned) : 'Not signed'}</dd>
                      </div>
                    </dl>
                    <div className="ipp-signature-card-actions">
                      <Button variant="secondary" size="small" type="button" aria-label={`Move ${signer.signatoryName} earlier`} icon={<ChevronUp size={16} aria-hidden="true" />} disabled={!canReorder || index === 0} onClick={() => moveSignature(signer.id, -1)} />
                      <Button variant="secondary" size="small" type="button" aria-label={`Move ${signer.signatoryName} later`} icon={<ChevronDown size={16} aria-hidden="true" />} disabled={!canReorder || index === draftSignatures.length - 1} onClick={() => moveSignature(signer.id, 1)} />
                      {canEdit ? (
                        <Button variant="secondary" size="small" type="button" aria-label={`Edit ${signer.signatoryName}`} icon={<PencilLine size={16} aria-hidden="true" />} onClick={() => onEdit(signer)}>
                          Edit
                        </Button>
                      ) : null}
                    </div>
                  </article>
                )
              })}
              {reordering ? <div className="ipp-signature-order-saving"><RefreshCw className="spin" size={16} />Saving order…</div> : null}
            </div>
          )}
          </div>
        </aside>
      ) : null}
    </div>
  )
}

function InterventionFocusDocument({ response, loading, error, onEdit }: {
  response: StudentPlanInterventionsResponse | null
  loading: boolean
  error: string | null
  onEdit: (intervention: StudentPlanIntervention) => void
}) {
  const interventions = response?.interventions ?? []
  return (
    <div className="ipp-module-document-body ipp-intervention-document" aria-busy={loading}>
      {loading && !response ? (
        <div className="ipp-module-loading"><RefreshCw className="spin" size={18} />Loading interventions…</div>
      ) : error ? (
        <div className="error-banner" role="alert"><CircleAlert size={18} />{error}</div>
      ) : !interventions.length ? (
        <div className="ipp-intervention-empty">No interventions have been recorded for this school year.</div>
      ) : (
        <>
          <p className="ipp-intervention-summary">{interventions.length} {interventions.length === 1 ? 'intervention' : 'interventions'}</p>
          <div className="ipp-module-scroll-area ipp-intervention-scroll">
            <div className="ipp-intervention-grid">
              {interventions.map((intervention) => (
                <InterventionCard intervention={intervention} onEdit={onEdit} key={`${response?.planId}:${intervention.id}`} />
              ))}
            </div>
          </div>
        </>
      )}
    </div>
  )
}

function InterventionCard({ intervention, onEdit }: {
  intervention: StudentPlanIntervention
  onEdit: (intervention: StudentPlanIntervention) => void
}) {
  const [expanded, setExpanded] = useState(false)
  const detailsId = useId()
  const interventionist = intervention.interventionist?.trim() || intervention.teacher?.trim() || 'Not recorded'
  const teacher = intervention.teacher?.trim()
  const metadata = [
    ['School', intervention.school],
    ['Grade', intervention.grade],
    ['Curriculum', intervention.curriculum],
    ['Course', intervention.courseName],
    ['Teacher', teacher && teacher.toLocaleLowerCase() !== interventionist.toLocaleLowerCase() ? teacher : null],
  ].filter((entry): entry is [string, string] => Boolean(entry[1]?.trim()))
  const reason = intervention.withdrawnReason?.trim()
  const reasonClass = reason?.toLocaleLowerCase() === 'complete' || reason?.toLocaleLowerCase() === 'completed'
    ? ' completed'
    : reason?.toLocaleLowerCase() === 'incomplete' ? ' incomplete' : ''
  const hasDetails = metadata.length > 0 || Boolean(intervention.additionalInformation?.trim())

  return (
    <article className={`ipp-intervention-card${expanded ? ' expanded' : ''}`}>
      <header><h4>{intervention.interventionType}</h4></header>
      <div className="ipp-intervention-card-body">
        <dl className="ipp-intervention-facts">
          <div className="ipp-intervention-person"><dt>Interventionist</dt><dd>{interventionist}</dd></div>
          <div><dt>Date started</dt><dd>{formatPlanDate(intervention.dateStarted)}</dd></div>
          <div><dt>Date withdrawn</dt><dd>{formatPlanDate(intervention.dateWithdrawn)}</dd></div>
          <div className="ipp-intervention-person"><dt>Withdrawal reason</dt><dd>{reason ? <span className={`ipp-withdrawal-reason${reasonClass}`}>{reason}</span> : '—'}</dd></div>
        </dl>
        {hasDetails ? (
          <div id={detailsId} className="ipp-intervention-card-details">
            {intervention.additionalInformation?.trim() ? (
              <section><h5>Additional information</h5><p className="ipp-intervention-card-notes">{intervention.additionalInformation}</p></section>
            ) : null}
            {metadata.length ? (
              <dl className="ipp-intervention-context" hidden={!expanded}>
                {metadata.map(([label, value]) => <div key={label}><dt>{label}</dt><dd>{value}</dd></div>)}
              </dl>
            ) : null}
          </div>
        ) : null}
      </div>
      <footer className="ipp-no-print">
        {hasDetails ? <Button variant="secondary" size="small" type="button" icon={<Eye size={16} />} aria-expanded={expanded} aria-controls={detailsId} onClick={() => setExpanded(!expanded)}>{expanded ? 'Hide details' : 'View details'}</Button> : null}
        <Button variant="secondary" size="small" type="button" icon={<PencilLine size={16} />} aria-label={`Edit ${intervention.interventionType}`} onClick={() => onEdit(intervention)}>Edit</Button>
      </footer>
    </article>
  )
}
