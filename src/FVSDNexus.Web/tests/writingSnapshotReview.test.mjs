import { readFile } from 'node:fs/promises'
import assert from 'node:assert/strict'
import test from 'node:test'
import ts from 'typescript'

const source = await readFile(new URL('../src/writingSnapshotCopilotPrompt.ts', import.meta.url), 'utf8')
const compiled = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2023, module: ts.ModuleKind.ESNext } }).outputText
const { buildWritingSnapshotPrompt } = await import(`data:text/javascript;base64,${Buffer.from(compiled).toString('base64')}`)

test('writing review improves the teacher comment without claiming to assess or rewrite the sample', () => {
  const draft = '  Used "sound" prompts\nto write a caption.  '
  const prompt = buildWritingSnapshotPrompt(draft)
  assert.deepEqual(JSON.parse(prompt.split('SOURCE MATERIAL\n')[1]), { evidenceOfDevelopment: draft.trim() })
  assert.match(prompt, /Do not rewrite or correct the student's own writing/)
  assert.match(prompt, /No writing sample, image or attachment is provided/)
  assert.match(prompt, /Keep uncertainty and the level of support accurate/)
  assert.match(prompt, /Use Canadian English/)
  assert.match(prompt, /below 4,000 characters/)
})

test('empty evidence stays empty and cannot become invented observations', () => {
  const prompt = buildWritingSnapshotPrompt('  ')
  assert.deepEqual(JSON.parse(prompt.split('SOURCE MATERIAL\n')[1]), { evidenceOfDevelopment: '' })
  assert.match(prompt, /rather than inventing evidence/)
})
