import { readFile } from 'node:fs/promises'
import assert from 'node:assert/strict'
import test from 'node:test'
import ts from 'typescript'
const source = await readFile(new URL('../src/studentConnectivity.ts', import.meta.url), 'utf8')
const compiled = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2023, module: ts.ModuleKind.ESNext } }).outputText
const { connectivityHistoryVisible, visibleConnectivityHistory } = await import(`data:text/javascript;base64,${Buffer.from(compiled).toString('base64')}`)

test('Connectivity history appears only in Homeroom and Foundations', () => {
  for (const value of ['Homeroom', 'Foundations', ' foundations ']) assert.equal(connectivityHistoryVisible(value), true)
  for (const value of ['Literacy', 'Numeracy', 'Mathematics', 'Other', '']) assert.equal(connectivityHistoryVisible(value), false)
})
test('history years are normalized and Spring precedes Fall without mixing historical records', () => {
  const rows = [{ id: 'fall', schoolYear: '2026 / 2027', period: 1 }, { id: 'old', schoolYear: '2025 / 2026', period: 3 }, { id: 'spring', schoolYear: '2026/2027', period: 3 }]
  assert.deepEqual(visibleConnectivityHistory(rows, '2026 / 2027', 'current').map(row => row.id), ['spring', 'fall'])
  assert.deepEqual(visibleConnectivityHistory(rows, '2026/2027', 'previous').map(row => row.id), ['old'])
  assert.equal(rows[0].id, 'fall')
})
