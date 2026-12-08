import { readFile } from 'node:fs/promises'
import assert from 'node:assert/strict'
import test from 'node:test'
import ts from 'typescript'

const source = await readFile(new URL('../src/goalCopilotPrompt.ts', import.meta.url), 'utf8')
const compiled = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2023, module: ts.ModuleKind.ESNext } }).outputText
const { buildGoalWritingPrompt, copyAndOpenGoalReview, schoolCopilotUrl } = await import(`data:text/javascript;base64,${Buffer.from(compiled).toString('base64')}`)

test('the prompt uses current draft context and curriculum grades, without app record metadata', () => {
  const draft = { description: '  Improve reading.  ', responsibilities: 'Read together.', section: 'Empower Reading', studentGrade: 'Grade 5', goalDate: '2027-06-04', outcomes: ['Kindergarten: Children explore messages.', 'Grade 1: Students develop fluency.'], studentId: 'private-student-id', planName: 'private-plan-name' }
  const prompt = buildGoalWritingPrompt(draft)
  const context = JSON.parse(prompt.split('SOURCE MATERIAL\n')[1])
  assert.deepEqual(context, { longTermGoal: 'Improve reading.', parentOrGuardianResponsibilities: 'Read together.', section: 'Empower Reading', goalDate: '2027-06-04', selectedLearningOutcomes: draft.outcomes })
  assert.ok(!prompt.includes(draft.studentId) && !prompt.includes(draft.planName))
  assert.ok(!prompt.includes(draft.studentGrade))
  assert.match(prompt, /Working across curriculum grade levels is an expected part/)
  assert.match(prompt, /Do not require all of those details in the long-term statement/)
  assert.match(prompt, /do not insert bracketed placeholders/)
  assert.match(prompt, /Do not invent assessment evidence/)
})

test('missing context stays missing and quotes or line breaks in drafts remain data', () => {
  const description = 'Use "words"\nnot guesses.'
  const context = JSON.parse(buildGoalWritingPrompt({ description, responsibilities: '', outcomes: [] }).split('SOURCE MATERIAL\n')[1])
  assert.equal(context.longTermGoal, description)
  assert.equal(context.goalDate, null)
  assert.equal(context.section, null)
  assert.deepEqual(context.selectedLearningOutcomes, [])
})

test('copying starts and the tab is reserved before the asynchronous clipboard permission resolves', async () => {
  const events = []
  let finishCopy
  const opened = { opener: 'original-window', location: { replace(url) { events.push(['navigate', url]) } }, close() { events.push('close') } }
  const pending = copyAndOpenGoalReview('draft only for clipboard', {
    clipboard: { writeText(text) { events.push(['copy', text]); return new Promise(resolve => { finishCopy = resolve }) } },
    openTab() { events.push('open'); return opened },
  })
  assert.deepEqual(events, [['copy', 'draft only for clipboard'], 'open'])
  assert.equal(opened.opener, null)
  finishCopy()
  assert.equal(await pending, 'opened')
  assert.deepEqual(events.at(-1), ['navigate', schoolCopilotUrl])
  assert.equal(new URL(events.at(-1)[1]).search, '')
})

test('a blocked popup keeps the copied prompt available for the manual Copilot link', async () => {
  let copied
  assert.equal(await copyAndOpenGoalReview('prompt', { clipboard: { async writeText(text) { copied = text } }, openTab: () => null }), 'copied')
  assert.equal(copied, 'prompt')
})

test('a denied clipboard closes the reserved blank tab and offers manual copying', async () => {
  let closed = false
  const opened = { opener: null, location: { replace() { assert.fail('Do not navigate after copy failed') } }, close() { closed = true } }
  const result = await copyAndOpenGoalReview('prompt', { clipboard: { async writeText() { throw new Error('Permission denied') } }, openTab: () => opened })
  assert.equal(result, 'manual')
  assert.equal(closed, true)
})

test('an unavailable clipboard does not open a blank tab', async () => {
  assert.equal(await copyAndOpenGoalReview('prompt', { openTab() { assert.fail('No automatic tab without a clipboard') } }), 'manual')
})

test('browser opening or navigation errors retain a successful copy for manual opening', async () => {
  const clipboard = { async writeText() {} }
  assert.equal(await copyAndOpenGoalReview('prompt', { clipboard, openTab() { throw new Error('Blocked') } }), 'copied')
  assert.equal(await copyAndOpenGoalReview('prompt', { clipboard, openTab: () => ({ opener: null, location: { replace() { throw new Error('Tab closed') } }, close() {} }) }), 'copied')
})
