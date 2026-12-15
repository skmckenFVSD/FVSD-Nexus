import { readFile } from 'node:fs/promises'
import assert from 'node:assert/strict'
import test from 'node:test'
import ts from 'typescript'
const source = await readFile(new URL('../src/assessmentHistory.ts', import.meta.url), 'utf8')
const compiled = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2023, module: ts.ModuleKind.ESNext } }).outputText
const { visibleAssessmentGroups, assessmentContextValue, assessmentHistoryFocus } = await import(`data:text/javascript;base64,${Buffer.from(compiled).toString('base64')}`)

test('Numeracy routing accepts Mathematics curriculum terminology without changing saved record values', () => {
  assert.equal(assessmentHistoryFocus('Numeracy'), 'Numeracy')
  assert.equal(assessmentHistoryFocus(' mathematics '), 'Numeracy')
  assert.equal(assessmentHistoryFocus('LITERACY'), 'Literacy')
  assert.equal(assessmentHistoryFocus('Foundations'), 'Foundations')
  assert.equal(assessmentHistoryFocus('Homeroom'), null)
  const record = { schoolYear: '2026 / 2027', curriculum: 'Mathematics' }
  const groups = [{ assessmentType: 'WRAT-5', records: [record] }]
  assert.equal(visibleAssessmentGroups(groups, '2026 / 2027', 'current')[0].records[0].curriculum, 'Mathematics')
})

test('year selection hides empty groups and preserves source group order without modifying loaded records', () => {
  const groups = [ { assessmentType: 'TOSREC', records: [{ schoolYear: '2026/2027' }, { schoolYear: '2025 / 2026' }] },
    { assessmentType: 'CTOPP', records: [{ schoolYear: '2025 / 2026' }] }, { assessmentType: 'NLM', records: [] } ]
  const before = JSON.stringify(groups)
  assert.deepEqual(visibleAssessmentGroups(groups, '2026 / 2027', 'current').map(group => group.assessmentType), ['TOSREC'])
  assert.deepEqual(visibleAssessmentGroups(groups, '2026 / 2027', 'previous').map(group => group.assessmentType), ['TOSREC', 'CTOPP'])
  assert.equal(JSON.stringify(groups), before)
})

test('month and form context replace the period while dates retain the stored calendar month', () => {
  assert.equal(assessmentContextValue({ contextLabel: 'Month' }, { assessmentDate: '2026-10-01T00:00:00Z' }), 'Oct')
  assert.equal(assessmentContextValue({ contextLabel: 'Form' }, { period: 'Fall', form: 'B' }), 'B')
  assert.equal(assessmentContextValue({ contextLabel: 'Period' }, { period: 'Winter' }), 'Winter')
  assert.equal(assessmentContextValue({ contextLabel: 'Month' }, { assessmentDate: 'invalid' }), 'Not recorded')
  assert.equal(assessmentContextValue({ contextLabel: 'Form' }, {}), 'Not recorded')
})
