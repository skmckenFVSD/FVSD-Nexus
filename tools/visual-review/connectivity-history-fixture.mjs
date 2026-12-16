// Synthetic records for Class Assignments. BES is an API result, not browser scoring.
export function connectivityHistorySurveys() {
  const make = (id, schoolYear, period, grade, value, maximum, risk, date) => ({
    id, schoolYear, period, surveyDate: date, gradeAtSurvey: `Grade ${grade}`, schoolAtSurvey: 'Example Community School', teacherAtSurvey: 'Example Teacher One',
    bes: { value, maximum, risk, questionBank: maximum === 5 ? 'Grade 1 to 3' : 'Grade 4 to 12' },
    answers: Array.from({ length: maximum === 5 ? 5 : 12 }, (_, index) => ({ number: index + 1,
      question: `Synthetic saved question ${index + 1}`, answer: index === 10 ? 'Optional saved response with more detail.' : index < value || index >= 10 ? 'YES' : 'NO' })),
  })
  return [make('connectivity-current', '2026 / 2027', 1, 5, 7, 10, 'Moderate Concern', '2026-10-15T06:00:00Z'),
    make('connectivity-previous', '2025 / 2026', 3, 3, 5, 5, 'Low Concern', '2026-05-15T06:00:00Z'),
    make('connectivity-high', '2024 / 2025', 1, 4, 4, 10, 'High Concern', '2024-10-15T06:00:00Z')]
}
