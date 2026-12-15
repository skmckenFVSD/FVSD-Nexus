import { readFile } from 'node:fs/promises'
import assert from 'node:assert/strict'
import test from 'node:test'
import ts from 'typescript'
const source = await readFile(new URL('../src/assessmentGovernance.ts', import.meta.url), 'utf8')
const compiled = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2023, module: ts.ModuleKind.ESNext } }).outputText
const { assessmentPermissions, assessmentPeriodForDate, currentAssessmentPeriod, assessmentDateInSchoolYear, assessmentWindowStatus } = await import(`data:text/javascript;base64,${Buffer.from(compiled).toString('base64')}`)

test('assessment action matrix restricts roles, operational school year and current period', () => {
  for (const [role, samePeriod, otherPeriod, deletion] of [
    ['Data Administrator', true, true, true], ['Data Analyst (Administrator)', true, true, true],
    ['School Administrator', true, false, true], ['School Administration', true, false, true],
    ['Teacher', true, false, false], ['Executive', false, false, false], ['Student Support', false, false, false],
    ['Specialist Support', false, false, false], ['', false, false, false],
  ]) {
    assert.deepEqual(assessmentPermissions(role, '2026/2027', '2026 / 2027', 1, 1), { canEdit: samePeriod, canDelete: deletion }, role)
    assert.equal(assessmentPermissions(role, '2026 / 2027', '2026 / 2027', 1, 2).canEdit, otherPeriod, role)
    for (const year of ['2025 / 2026', '2027 / 2028', '', undefined]) {
      assert.deepEqual(assessmentPermissions(role, year, '2026 / 2027', 1, 1), { canEdit: false, canDelete: false }, role)
    }
  }
  assert.equal(assessmentPermissions('Teacher', '2026 / 2027', '2026 / 2027', 1, null).canEdit, false)
  assert.equal(assessmentPermissions('Data Administrator', '2026 / 2027', '2026 / 2027', 1, null).canEdit, true)
})

test('periods include all of March, calendar boundaries and Edmonton current date', () => {
  for (const [date, period] of [['2026-09-01', 1], ['2026-12-31', 1], ['2027-01-01', 2], ['2027-03-31', 2],
    ['2027-04-01', 3], ['2027-06-30', 3], ['2027-07-01', null], ['2027-08-31', null], ['2027-02-30', null], ['', null]]) {
    assert.equal(assessmentPeriodForDate(date), period, date)
  }
  assert.equal(currentAssessmentPeriod(new Date('2027-04-01T05:59:00Z')), 2)
  assert.equal(currentAssessmentPeriod(new Date('2027-04-01T06:00:00Z')), 3)
})

test('a date cannot move an assessment to another year or outside the assessment calendar', () => {
  for (const [date, allowed] of [['2026-09-01', true], ['2027-03-31', true], ['2027-06-30', true], ['2026-03-31', false],
    ['2027-09-01', false], ['2027-07-01', false]]) assert.equal(assessmentDateInSchoolYear(date, '2026 / 2027'), allowed, date)
})

test('testing windows use their own school year and Edmonton boundaries, including the summer gap', () => {
  const states = date => [1, 2, 3].map(period => assessmentWindowStatus('2026 / 2027', period, new Date(date)))
  assert.deepEqual(states('2026-08-15T18:00:00Z'), ['upcoming', 'upcoming', 'upcoming'])
  assert.deepEqual(states('2026-12-15T18:00:00Z'), ['current', 'upcoming', 'upcoming'])
  assert.deepEqual(states('2027-01-01T06:59:59Z'), ['current', 'upcoming', 'upcoming'])
  assert.deepEqual(states('2027-01-01T07:00:00Z'), ['closed', 'current', 'upcoming'])
  assert.deepEqual(states('2027-04-01T05:59:59Z'), ['closed', 'current', 'upcoming'])
  assert.deepEqual(states('2027-04-01T06:00:00Z'), ['closed', 'closed', 'current'])
  assert.deepEqual(states('2027-06-30T18:00:00Z'), ['closed', 'closed', 'current'])
  assert.deepEqual(states('2027-07-01T06:00:00Z'), ['closed', 'closed', 'closed'])
  assert.deepEqual(states('2027-12-15T18:00:00Z'), ['closed', 'closed', 'closed'])
  assert.equal(assessmentWindowStatus('2026 / 2028', 1), null)
  assert.equal(assessmentWindowStatus('2026 / 2027', 4), null)
})
