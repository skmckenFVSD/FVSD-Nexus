import { connectivityHistorySurveys } from './connectivity-history-fixture.mjs'
// Synthetic layout fixtures only. No production IDs, names or saved sessions.
export const schoolId = '11111111-1111-4111-8111-111111111111'
export const sectionId = '22222222-2222-4222-8222-222222222222'
export const fixtureSource = 'tools/visual-review/fixtures.mjs (synthetic; no live API access)'
const schools = [{ id: schoolId, name: 'Example Community School' }, { id: '33333333-3333-4333-8333-333333333333', name: 'Sample Learning Academy' }]
const baseSection = { schoolId, schoolName: schools[0].name, sectionGroup: 'Literacy', sectionGroupOrder: 1, courseNumber: 'ELA5', courseName: 'English Language Arts and Literature 5', sortOrder: 1, studentCount: 18 }
const sections = [
  { ...baseSection, id: sectionId, sectionNumber: '01', teacherId: 'teacher-01', teacherName: 'Example Teacher One' },
  { ...baseSection, id: 'section-02', sectionNumber: '02', teacherId: 'teacher-02', teacherName: 'Example Teacher Two', studentCount: 22 },
  { ...baseSection, id: 'section-03', sectionNumber: '03', teacherId: 'teacher-03', teacherName: 'Example Teacher Three', courseNumber: 'ELA6', courseName: 'English Language Arts and Literature 6', sortOrder: 2, studentCount: 16 },
]
export function fixture(pathname, search = '') {
  if (/^\/api\/connectivity\/teacher-sections\/[^/]+\/students\/[^/]+\/(history|surveys)$/.test(pathname)) {
    const surveys = connectivityHistorySurveys()
    return pathname.endsWith('/surveys') ? surveys : surveys.map(({ answers, schoolAtSurvey, teacherAtSurvey, ...record }) => record)
  }
  const parameters = new URLSearchParams(search)
  switch (pathname) {
    case '/api/me': return {
      name: 'Layout Review User', email: 'layout-review@example.invalid', isDeveloper: true,
      activeDevelopmentRole: 'Executive', activeDevelopmentUserEmail: null,
      availableDevelopmentRoles: ['Executive', 'Data Analyst', 'School Administrator', 'Teacher'],
      rlsIdentity: 'layout-review@example.invalid', rlsEvaluation: 'Synthetic screenshot fixture', currentSchoolYear: '2026 / 2027',
    }
    case '/api/dataverse/access-context': return {
      roleRecordFound: true, email: 'layout-review@example.invalid', storedRole: 'Executive', effectiveRole: 'Executive',
      pocEnabled: true, continuumAdministrator: false, primarySchool: null, alternativeSchool: null,
    }
    case '/api/copilot/access': return {
      experience: 'CopilotChat', hasMicrosoft365Copilot: false, workIqAvailable: false, workIqStatus: 'NotConfigured',
      workBasedBillingPolicyStatus: 'NotEvaluated', workBasedBillingStatus: 'NotEvaluated', licenseCheckStatus: 'Synthetic',
      source: 'Layout fixture', message: 'Synthetic layout review', checkedAtUtc: '2026-12-15T17:00:00Z',
    }
    case '/api/semantic-model/status': return { status: 'connected', workspace: 'Example Analytics Workspace', semanticModel: 'Example Model', checkedAtUtc: '2026-12-15T17:00:00Z' }
    case '/api/assessments/context': return { role: 'Executive', schools, defaultSchoolId: null, schoolSelectionEnabled: true, teacherLockedToSignedInUser: false }
    case '/api/class-assignments/report-options': return { schoolYears: ['2026 / 2027', '2025 / 2026'], assessmentTypes: [
      ['TOSREC', 'TOSREC'], ['TOSWRF', 'TOSWRF'], ['TOWRE', 'TOWRE'], ['TOWRE', 'TOWRE RW'], ['TOWRE', 'TOWRE NW'],
      ['WRAT-5', 'WRAT-5'], ['CTOPP', 'CTOPP'], ['CTOPP', 'Phonological Awareness (PA)'], ['CTOPP', 'Phonological Memory (PM)'],
    ].map(([group, name], index) => ({ id: `report-type-${index + 1}`, group, name, reportTitle: `Report title ${name}`,
      curriculum: group === 'WRAT-5' ? 'Mathematics' : 'English Language Arts and Literature', sortOrder: index + 1 })) }
    case '/api/assessments/section-groups': return ['Literacy', 'Numeracy', 'Foundations', 'Homeroom'].map((value, index) => ({ value, label: value, sortOrder: index + 1 }))
    case '/api/assessments/teacher-sections': return sections.map(section => ({ ...section,
      sectionGroup: parameters.get('sectionGroup') === 'Numeracy' ? 'Mathematics' : parameters.get('sectionGroup') || section.sectionGroup }))
    case `/api/class-assignments/teacher-sections/${sectionId}/students/example-student-1/plans`: return []
    case `/api/assessments/teacher-sections/${sectionId}/students/example-student-1/history`: return historyFixture(parameters.get('focusArea') || 'Literacy')
    case `/api/assessments/teacher-sections/${sectionId}/students/example-student-1/history/tosrec`: return [
      { id: 'example-tosrec-current', assessmentType: 'TOSREC', recordName: 'Synthetic current assessment', schoolYear: '2026 / 2027',
        period: 'Fall', periodSortOrder: 1, assessmentDate: '2026-10-15', gradeAtAssessment: 'Grade 5', totalCorrect: 23, totalError: 3,
        rawScore: 20, standardScore: 95, percentileRank: '37', descriptiveTerm: 'Average', descriptiveTermFill: '#92d050', descriptiveTermFont: '#000000', exempt: false },
      { id: 'example-tosrec-exempt', assessmentType: 'TOSREC', recordName: 'Synthetic exempt assessment', schoolYear: '2026 / 2027',
        period: 'Winter', periodSortOrder: 2, assessmentDate: '2027-01-15', descriptiveTerm: 'Exempt', descriptiveTermFill: '#eef2f5',
        descriptiveTermFont: '#29465d', exempt: true, exemptReason: 'Synthetic review exemption' },
      { id: 'example-tosrec-previous', assessmentType: 'TOSREC', recordName: 'Synthetic historical assessment', schoolYear: '2025 / 2026',
        period: 'Fall', periodSortOrder: 1, assessmentDate: '2025-10-15', gradeAtAssessment: 'Grade 4', totalCorrect: 23, totalError: 3,
        rawScore: 20, standardScore: 91, percentileRank: '27', descriptiveTerm: 'Average', descriptiveTermFill: '#92d050', descriptiveTermFont: '#000000', exempt: false },
    ]
    case `/api/assessments/teacher-sections/${sectionId}/students/example-student-1/entry/tosrec/references`: return Array.from({ length: 31 }, (_, rawScore) => (
      { rawScore, standardScore: 75 + rawScore, percentileRank: '37', descriptiveTermId: 'example-average', descriptiveTerm: 'Average', descriptiveTermFill: '#92d050', descriptiveTermFont: '#000000' }
    ))
    case `/api/assessments/teacher-sections/${sectionId}/students`: return Array.from({ length: 18 }, (_, index) => ({
      studentSectionId: `example-roster-${index + 1}`, id: `example-student-${index + 1}`,
      name: `Example Student ${String(index + 1).padStart(2, '0')}`, asn: `000000${String(index + 1).padStart(3, '0')}`,
      grade: 'Grade 5', dateOfBirth: '2016-01-15', gender: index % 2 ? 'Female' : 'Male', spedCategory: null,
    }))
    default: return undefined
  }
}

function historyFixture(focus) {
  const common = { schoolYear: '2026 / 2027', period: 'Fall', periodSortOrder: 1, assessmentDate: '2026-10-15T00:00:00Z',
    rawScore: 12, standardScore: 95, descriptiveTerm: 'Average', descriptiveTermFill: '#92d050', descriptiveTermFont: '#000000', exempt: false }
  const types = [
    ['TOSREC', 'Period', 'Standard score', ['Literacy', 'Foundations']],
    ['TOSWRF', 'Period', 'Standard score', ['Literacy', 'Foundations']],
    ['TOWRE', 'Period', 'Standard score', ['Literacy', 'Foundations']],
    ['CTOPP', 'Period', 'Composite score', ['Literacy']],
    ['LeNS', 'Period', 'Total performance', ['Literacy', 'Foundations']],
    ['ADLOF', 'Month', 'Raw score', ['Literacy']], ['NLM', 'Form', 'Standard score', ['Literacy']],
    ['CELF-P', 'Period', 'Standard score', ['Literacy']],
    ['WRAT-5', 'Period', 'Standard score', ['Numeracy', 'Foundations']], ['PNSA', 'Period', 'Weighted score', ['Numeracy', 'Foundations']],
  ]
  return { groups: types.filter(([, , , areas]) => areas.includes(focus)).map(([assessmentType, contextLabel, scoreLabel]) => ({
    assessmentType, contextLabel, scoreLabel, scoreField: 'standardScore', records: assessmentType === 'TOSREC'
      ? fixture(`/api/assessments/teacher-sections/${sectionId}/students/example-student-1/history/tosrec`)
      : [{ ...common, id: `example-${assessmentType}`, recordName: `Synthetic ${assessmentType}`, assessmentType, form: 'A' }],
  })) }
}
