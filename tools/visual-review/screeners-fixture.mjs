// Landing-page layout data only; no real students, schools or service calls.
import { schoolId, sectionId } from './fixtures.mjs'
export function screenersFixture(url, role = 'Executive') {
  if (url.pathname !== '/api/assessments/dashboard') return undefined
  const selectedPeriod = Number(url.searchParams.get('period') || 1)
  const group = url.searchParams.get('sectionGroup') || ''
  const allTypes = ['TOSREC', 'TOSWRF', 'TOWRE', 'CTOPP', 'LeNS', 'WRAT-5', 'PNSA']
  const types = group === 'Numeracy' ? ['WRAT-5', 'PNSA'] : group === 'Literacy' ? allTypes.slice(0, 5)
    : allTypes
  const requested = url.searchParams.get('assessmentType')
  const assessmentType = types.includes(requested) ? requested : types[0]
  const missing = Array.from({ length: 8 }, (_, index) => ({ id: `example-student-${index + 1}`,
    name: `Example Student ${String(index + 1).padStart(2, '0')}`, asn: `00000000${index + 1}`, grade: 'Grade 5',
    teacherSection: { id: sectionId, schoolId: url.searchParams.get('schoolId') || schoolId, schoolName: 'Example Community School',
      sectionGroup: group || 'Literacy', sectionGroupOrder: 1, courseNumber: group === 'Numeracy' ? 'MAT5' : 'ELA5', courseName: group === 'Numeracy' ? 'Mathematics 5' : 'English Language Arts and Literature 5',
      teacherId: 'teacher-01', teacherName: 'Example Teacher One', sectionNumber: '01', sortOrder: 1, studentCount: 18 } }))
  return {
    assessmentType, schoolYear: '2026 / 2027', role, scopeLabel: 'School view', assessmentFocus: ['WRAT-5', 'PNSA'].includes(assessmentType) ? 'Numeracy' : 'Literacy',
    assessmentTypes: types.map(value => ({ value, label: value, curriculum: ['WRAT-5', 'PNSA'].includes(value) ? 'Mathematics' : 'Literacy' })),
    testingRequirementsConfigured: true, requirementMessage: null, unmappedGradeStudents: 0,
    refreshedAt: '2026-12-15T17:00:00Z', selectedPeriod,
    schools: [], sectionGroups: ['Literacy', 'Numeracy', 'Foundations'].map(value => ({ value, label: value })),
    courses: group === 'Numeracy' ? [{ value: 'MAT5', label: 'Mathematics 5' }] : [{ value: 'ELA5', label: 'English Language Arts and Literature 5' }],
    teachers: [{ value: 'teacher-01', label: 'Example Teacher One' }],
    periods: [
      { period: 1, label: 'Fall', expected: 40, completed: 32, missing },
      { period: 2, label: 'Winter', expected: 40, completed: 34, missing: missing.slice(0, 6) },
      { period: 3, label: 'Spring', expected: 40, completed: 40, missing: [] },
    ],
    accountability: Array.from({ length: 10 }, (_, index) => ({ id: `teacher-${index}`, label: `Example Teacher ${index + 1}`,
      expected: 4, completed: index < 2 ? 2 : 4, missing: index < 2 ? 2 : 0, completionRate: index < 2 ? 50 : 100 })),
    recommendedActions: [
      { kind: 'missing', title: 'Outstanding TOSREC results require follow-up',
        detail: 'Review attendance, exemptions and outstanding assessment entry with the responsible teacher before the assessment window closes.', priority: 'High Priority' },
      { kind: 'accountability', title: 'Review groups below the completion target',
        detail: 'Follow up with the responsible school or teacher teams.', priority: 'Review' },
      { kind: 'readiness', title: 'Prepare for the next assessment period',
        detail: 'Check eligible students and assigned groups before the next assessment window opens.', priority: 'Upcoming' },
    ], rosterCount: 40,
  }
}
