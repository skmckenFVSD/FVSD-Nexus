import { readFile } from 'node:fs/promises'
import assert from 'node:assert/strict'
import test from 'node:test'
import ts from 'typescript'
const source = await readFile(new URL('../src/studentPlanGoalTitles.ts', import.meta.url), 'utf8')
const compiled = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2023, module: ts.ModuleKind.ESNext } }).outputText
const { goalRecordTitle } = await import(`data:text/javascript;base64,${Buffer.from(compiled).toString('base64')}`)

test('goal and objective cards prefer readable titles and preserve older untitled records', () => {
  assert.equal(goalRecordTitle(' Literacy growth ', 'Goal', 2), 'Literacy growth')
  assert.equal(goalRecordTitle('Read familiar words', 'Objective', 3), 'Read familiar words')
  assert.equal(goalRecordTitle(null, 'Goal', 2), 'Goal 3')
  assert.equal(goalRecordTitle(' ', 'Objective', 3), 'Objective 4')
  assert.equal(goalRecordTitle(undefined, 'Goal', 0), 'Goal 1')
})
