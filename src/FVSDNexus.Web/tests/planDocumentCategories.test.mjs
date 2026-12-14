import { readFile } from 'node:fs/promises'
import assert from 'node:assert/strict'
import test from 'node:test'
import ts from 'typescript'
const source = await readFile(new URL('../src/planDocumentCategories.ts', import.meta.url), 'utf8')
const compiled = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2023, module: ts.ModuleKind.ESNext } }).outputText
const { filterPlanDocuments, planDocumentKind, planDocumentCategories } = await import(`data:text/javascript;base64,${Buffer.from(compiled).toString('base64')}`)

test('unmarked and legacy documents default to composed, including old signed file names', () => {
  for (const document of [{}, { documentKind: null }, { documentKind: 'future' }, { fileName: 'Signed IEP.pdf' }])
    assert.equal(planDocumentKind(document), 'composed')
})

test('filters use the server classification and preserve every attachment exactly once in All', () => {
  const documents = [{ id: 1 }, { id: 2, documentKind: 'uploaded' }, { id: 3, documentKind: 'signed' }, { id: 4, documentKind: 'composed' }]
  assert.equal(filterPlanDocuments(documents, 'all'), documents)
  assert.deepEqual(filterPlanDocuments(documents, 'composed').map(document => document.id), [1, 4])
  assert.deepEqual(filterPlanDocuments(documents, 'uploaded').map(document => document.id), [2])
  assert.deepEqual(filterPlanDocuments(documents, 'signed').map(document => document.id), [3])
  assert.deepEqual(planDocumentCategories.map(category => category.value), ['all', 'composed', 'uploaded', 'signed'])
})
