import { readFile } from 'node:fs/promises'
import assert from 'node:assert/strict'
import test from 'node:test'
import ts from 'typescript'

const compile = text => ts.transpileModule(text, { compilerOptions: { target: ts.ScriptTarget.ES2023, module: ts.ModuleKind.ESNext } }).outputText
const url = text => `data:text/javascript;base64,${Buffer.from(text).toString('base64')}`
const options = url(compile(await readFile(new URL('../src/planCompositionOptions.ts', import.meta.url), 'utf8')))
const source = compile(await readFile(new URL('../src/planComposerPreferences.ts', import.meta.url), 'utf8')).replace("'./planCompositionOptions'", `'${options}'`)
const { captureComposerPreferences, readComposerPreferences, recallComposerPreferences } = await import(url(source))
const ids = Array.from({ length: 9 }, (_, index) => `10000000-0000-0000-0000-${String(index + 1).padStart(12, '0')}`)
const modules = ['Student Details', 'Signatures', 'Goals and Objectives', 'Writing Snapshot', 'Teacher Comment and Next Steps', 'Empower Reading', 'Strengths'].map((name, i) => ({ id: ids[i], name, compiledPageBreak: true }))
const defaults = () => ({ excludedIds: new Set(), pageBreakOverrides: {}, detailsOverrides: {}, writingSnapshotsAtEnd: false, writingWordSnapshotsAtEnd: false, goalObjectiveDetails: false, goalCurriculumDetails: false, commentsInline: false })

test('all module-card choices roundtrip, including hidden choices on excluded modules', () => {
  const state = { ...defaults(), excludedIds: new Set([ids[2]]), pageBreakOverrides: { [ids[6]]: false }, detailsOverrides: { [ids[2]]: false }, goalObjectiveDetails: true, goalCurriculumDetails: true, commentsInline: true, writingWordSnapshotsAtEnd: true }
  const saved = readComposerPreferences(JSON.parse(JSON.stringify(captureComposerPreferences(modules, state))))
  const restored = recallComposerPreferences(modules, saved)
  assert.deepEqual([...restored.excludedIds], [ids[2]])
  assert.equal(restored.detailsOverrides[ids[2]], false)
  assert.equal(restored.goalObjectiveDetails, true)
  assert.equal(restored.goalCurriculumDetails, true)
  assert.equal(restored.commentsInline, true)
  assert.equal(restored.writingSnapshotsAtEnd, false)
  assert.equal(restored.writingWordSnapshotsAtEnd, true)
  assert.equal(restored.pageBreakOverrides[ids[6]], false)
  assert.equal(restored.pageBreakOverrides[ids[4]], true) // Inline suppresses, but retains Full choice.
  assert.equal('compressed' in saved, false)
  assert.equal('monthRange' in saved, false)
  assert.equal('studentName' in saved, false)
})

test('recall matches GUIDs across students and never adds modules or transfers by display name', () => {
  const saved = captureComposerPreferences(modules, { ...defaults(), excludedIds: new Set([ids[6]]), goalCurriculumDetails: true })
  const next = [{ ...modules[6], id: ids[6].toUpperCase() }, { ...modules[2], id: ids[8] }]
  const restored = recallComposerPreferences(next, saved)
  assert.deepEqual([...restored.excludedIds], [ids[6].toUpperCase()])
  assert.equal(restored.goalCurriculumDetails, false)
  assert.equal(Object.keys(restored.detailsOverrides).length, 1)
  assert.equal(next.length, 2)
  assert.equal(saved.modules[ids[2]].curriculumDetails, true)
})

test('Student Details and mandatory page rules stay protected regardless of saved values', () => {
  const saved = captureComposerPreferences(modules, defaults())
  const fabricated = { print: false, pageBreak: false, details: false, objectiveDetails: false, curriculumDetails: false, inline: false, snapshotsAtEnd: false, wordSnapshotsAtEnd: false }
  saved.modules[ids[0]] = fabricated
  saved.modules[ids[1]].pageBreak = true
  saved.modules[ids[5]].pageBreak = false
  const restored = recallComposerPreferences(modules, readComposerPreferences(saved))
  assert.equal(restored.excludedIds.has(ids[0]), false)
  assert.equal(restored.pageBreakOverrides[ids[0]], undefined)
  assert.equal(restored.pageBreakOverrides[ids[1]], false)
  assert.equal(restored.pageBreakOverrides[ids[5]], true)
})

test('new sessions use defaults, and absent module flags do not leak from another student', () => {
  const saved = captureComposerPreferences(modules, { ...defaults(), writingSnapshotsAtEnd: true, goalObjectiveDetails: true, commentsInline: true })
  const restored = recallComposerPreferences([modules[6]], saved)
  assert.equal(restored.writingSnapshotsAtEnd, false)
  assert.equal(restored.goalObjectiveDetails, false)
  assert.equal(restored.commentsInline, false)
  assert.deepEqual(recallComposerPreferences([], saved), defaults())
})

test('corrupt, ambiguous and unsupported saved data fails without partial application', () => {
  for (const value of [null, [], {}, { version: 2, modules: {} }, { version: 1, modules: [] }, { version: 1, modules: { broken: {} } }])
    assert.throws(() => readComposerPreferences(value), /could not be read/)
  const saved = captureComposerPreferences(modules, defaults())
  saved.modules[ids[3]].snapshotsAtEnd = true
  saved.modules[ids[3]].wordSnapshotsAtEnd = true
  assert.throws(() => readComposerPreferences(saved), /could not be read/)
})


test('Reflection preferences retain the discretionary break for the next plan while current print context can force it', () => {
  const reflection = { id: ids[7], name: 'Reflection and Transition', compiledPageBreak: true }
  const state = { ...defaults(), pageBreakOverrides: { [ids[7]]: false }, detailsOverrides: { [ids[7]]: false } }
  const saved = captureComposerPreferences([reflection], state)
  assert.equal(saved.modules[ids[7]].pageBreak, false)
  const recalled = recallComposerPreferences([reflection], readComposerPreferences(saved))
  assert.equal(recalled.pageBreakOverrides[ids[7]], false)
  assert.equal(recalled.detailsOverrides[ids[7]], false)
})
