import { schoolId, sectionId } from './fixtures.mjs'

// Synthetic wellness fixtures. Never read a live survey or student identity.
export function connectivityFixture(url, role = 'Executive') {
  if (url.pathname === '/api/connectivity/dashboard') {
    const period = Number(url.searchParams.get('period') || 1)
    const teacher = url.searchParams.get('teacherId')
    const own = role === 'Teacher'
    const students = Array.from({ length: 30 }, (_, index) => ({ student: {
      id: `connectivity-student-${index + 1}`, name: `Connectivity Student ${String(index + 1).padStart(2, '0')}`,
      obfuscatedName: `Survey learner ${index + 1}`, asn: `000000${String(index + 1).padStart(3, '0')}`, obfuscatedAsn: '•••••••••', grade: 'Grade 5',
      teacherSection: { id: sectionId, teacherName: index < 15 ? 'Homeroom Teacher One' : 'Homeroom Teacher Two' },
    }, surveys: period === 1 && index > 0 && index <= 25 ? [{ id: `connectivity-survey-${index + 1}`, schoolYear: '2026 / 2027', period: 1, surveyDate: '2026-10-15T06:00:00Z', gradeAtSurvey: 'Grade 5' }] : [] }))
      .filter((_, index) => own || teacher === 'homeroom-01' ? index < 15 : teacher === 'homeroom-02' ? index >= 15 : true)
    const count = students.length
    const completed = period === 1 ? students.filter(row => row.surveys.length).length : own || teacher === 'homeroom-01' ? 14 : teacher === 'homeroom-02' ? 11 : 25
    const accountability = (own || teacher ? [teacher || 'homeroom-01'] : ['homeroom-01', 'homeroom-02']).map(id => ({
      id, label: id === 'homeroom-01' ? 'Homeroom Teacher One' : 'Homeroom Teacher Two', expected: 15,
      completed: period === 3 ? 0 : id === 'homeroom-01' ? 14 : 11,
      completionRate: period === 3 ? 0 : id === 'homeroom-01' ? 93 : 73,
    }))
    return { schoolYear: '2026 / 2027', role, refreshedAt: '2026-12-16T17:00:00Z', selectedPeriod: period,
      teachers: (own ? ['homeroom-01'] : ['homeroom-01', 'homeroom-02']).map(value => ({ value, label: value === 'homeroom-01' ? 'Homeroom Teacher One' : 'Homeroom Teacher Two' })),
      periods: [{ period: 1, label: 'Fall', expected: count, completed, missing: [], windowStatus: 'current' },
        { period: 3, label: 'Spring', expected: count, completed: 0, missing: [], windowStatus: 'upcoming' }],
      accountability, students, rosterCount: count + 2, eligibleCount: count, unmappedGradeStudents: 0 }
  }
  if (/\/api\/connectivity\/teacher-sections\/[^/]+\/students\/[^/]+\/surveys$/.test(url.pathname)) {
    const number = url.pathname.match(/connectivity-student-(\d+)/)?.[1] || '1'
    return [{ id: `connectivity-survey-${number}`, schoolYear: '2025 / 2026', period: 1, surveyDate: '2025-10-15T06:00:00Z', gradeAtSurvey: 'Grade 4',
      schoolAtSurvey: 'Example Community School', teacherAtSurvey: 'Homeroom Teacher One',
      bes: { value: 0, maximum: 10, risk: 'High Concern', questionBank: 'Grade 4 to 12' },
      answers: Array.from({ length: 12 }, (_, index) => ({ number: index + 1, question: `Synthetic secondary question ${index + 1}`, answer: index === 1 ? null : index === 0 ? 'A saved answer\n<script>display as text</script>' : 'Synthetic answer' })) },
      { id: 'previous-survey', schoolYear: '2024 / 2025', period: 3, surveyDate: '2025-05-15T06:00:00Z', gradeAtSurvey: 'Grade 3',
        bes: { value: 0, maximum: 5, risk: 'High Concern', questionBank: 'Grade 1 to 3' },
        answers: Array.from({ length: 5 }, (_, index) => ({ number: index + 1, question: `Synthetic primary question ${index + 1}`, answer: 'Historical answer' })) }]
  }
}
