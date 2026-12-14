import { readFile } from 'node:fs/promises'
import assert from 'node:assert/strict'
import test from 'node:test'
import ts from 'typescript'
const source = await readFile(new URL('../src/planCompositionOptions.ts', import.meta.url), 'utf8')
const compiled = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2023, module: ts.ModuleKind.ESNext } }).outputText
const { pageBreakControl, commentsInlineControl, detailsControl, goalSupplementControl, selectedComposerModules, writingSnapshotPlacementControl, writingSnapshotWordPlacementControl } = await import(`data:text/javascript;base64,${Buffer.from(compiled).toString('base64')}`)
const module = { id: 'strengths', name: 'Strengths', compiledPageBreak: true }

test('Behaviour Plan has Print and Details only, with a mandatory page start in both layouts', () => {
  const behaviour = { id: 'behaviour', name: 'Behaviour Plan', compiledPageBreak: false }
  for (const compressed of [false, true]) {
    const pageBreak = pageBreakControl(behaviour, true, compressed, { behaviour: false })
    assert.equal(pageBreak.visible, false)
    assert.equal(pageBreak.disabled, true)
    assert.equal(pageBreak.selected, true)
    assert.equal(detailsControl(behaviour, true, {}).visible, true)
    assert.equal(detailsControl(behaviour, true, {}).selected, true)
    assert.equal(detailsControl(behaviour, true, { behaviour: false }).selected, false)
    assert.match(detailsControl(behaviour, true, {}).tooltip, /Hide blank Behaviour Plan fields/)
    assert.match(detailsControl(behaviour, true, { behaviour: false }).tooltip, /placeholders/)
    assert.equal(goalSupplementControl(behaviour, true, 'objective', true).visible, false)
    assert.equal(goalSupplementControl(behaviour, true, 'curriculum', true).visible, false)
    assert.equal(commentsInlineControl(behaviour, true, true).visible, false)
    assert.equal(writingSnapshotPlacementControl(behaviour, true, true).visible, false)
  }
  assert.equal(detailsControl(behaviour, false, {}).visible, false)
})

test('Strengths Details defaults on and controls Areas for Improvement only', () => {
  assert.equal(detailsControl(module, true, {}).visible, true)
  assert.equal(detailsControl(module, true, {}).selected, true)
  assert.equal(detailsControl(module, true, { strengths: false }).selected, false)
  assert.equal(detailsControl(module, false, {}).visible, false)
  assert.match(detailsControl(module, true, {}).accessibleLabel, /Areas for Improvement/)
  assert.match(detailsControl(module, true, {}).tooltip, /Identified Strengths, author and Evidence Date stay visible/)
})

test('Goals has independent Goal, Objective and Curriculum details controls with readable tooltips', () => {
  const goals = { id: 'goals', name: 'Goals and Objectives' }
  assert.equal(detailsControl(goals, true, {}).selected, true)
  assert.equal(detailsControl(goals, true, { goals: false }).selected, false)
  assert.match(detailsControl(goals, true, {}).tooltip, /Parent or Guardian responsibilities and Learning Outcomes/)
  assert.equal(detailsControl(goals, false, {}).visible, false)
  for (const kind of ['objective', 'curriculum']) {
    const control = goalSupplementControl(goals, true, kind, false)
    assert.equal(control.visible, true)
    assert.equal(control.selected, false)
    assert.equal(goalSupplementControl(goals, true, kind, true).selected, true)
    assert.equal(goalSupplementControl(goals, false, kind, true).visible, false)
    assert.equal(goalSupplementControl(module, true, kind, true).visible, false)
  }
  assert.match(goalSupplementControl(goals, true, 'objective', false).tooltip, /Learning Strategies and Assessment Procedures/)
  assert.match(goalSupplementControl(goals, true, 'curriculum', false).tooltip, /Knowledge, Understanding and Skills/)
  assert.equal(goalSupplementControl(goals, true, 'curriculum', false).selected, false)
  assert.equal(detailsControl(goals, true, { goals: false }).selected, false)
})

test('Word-only placement has an independent accessible control on included Writing Snapshot only', () => {
  const snapshot = { id: 'writing', name: 'Writing Snapshot' }
  assert.equal(writingSnapshotWordPlacementControl(snapshot, true, false).visible, true)
  assert.equal(writingSnapshotWordPlacementControl(snapshot, true, false).selected, false)
  assert.match(writingSnapshotWordPlacementControl(snapshot, true, false).tooltip, /Keep other snapshots/)
  assert.match(writingSnapshotWordPlacementControl(snapshot, true, true).accessibleLabel, /only Word/)
  assert.equal(writingSnapshotWordPlacementControl(snapshot, true, true).selected, true)
  assert.equal(writingSnapshotWordPlacementControl(snapshot, false, true).visible, false)
  assert.equal(writingSnapshotWordPlacementControl(module, true, true).visible, false)
})

test('Writing Snapshot placement is temporary, visible only when included, and independent of Details', () => {
  const snapshot = { id: 'writing', name: 'Writing Snapshot' }
  assert.equal(writingSnapshotPlacementControl(snapshot, true, false).visible, true)
  assert.equal(writingSnapshotPlacementControl(snapshot, true, false).selected, false)
  assert.match(writingSnapshotPlacementControl(snapshot, true, false).tooltip, /automatically/)
  assert.equal(writingSnapshotPlacementControl(snapshot, true, true).selected, true)
  assert.match(writingSnapshotPlacementControl(snapshot, true, true).tooltip, /Return renderable/)
  assert.equal(writingSnapshotPlacementControl(snapshot, false, true).visible, false)
  assert.equal(writingSnapshotPlacementControl(module, true, false).visible, false)
  assert.equal(detailsControl(snapshot, true, {}).visible, false)
})

test('composer contains only modules selected in the current IPP, regardless of availability or print defaults', () => {
  const modules = [
    { id: 'details', name: 'Student Details', selected: true, available: true },
    { id: 'empower', name: 'Empower Reading', selected: false, available: true, compiledPageBreak: true },
    { id: 'fmcs', name: 'FMCS Foundations', selected: true, available: false },
    { id: 'signatures', name: 'Signatures', selected: false, available: true },
  ]
  assert.deepEqual(selectedComposerModules(modules).map(module => module.id), ['details', 'fmcs'])
  assert.deepEqual(selectedComposerModules(modules.map(module => module.id === 'fmcs' ? { ...module, selected: false } : module)).map(module => module.id), ['details'])
  assert.equal(modules[1].selected, false)
})

test('landscape modules require a locked-on page break in both layouts regardless of defaults or overrides', () => {
  for (const name of ['Empower Reading', 'SHES Foundations', 'FMCS Foundations', 'RLNS Foundations', 'Mathematics']) {
    const module = { id: name, name, compiledPageBreak: false }
    for (const compressed of [false, true]) {
      const control = pageBreakControl(module, true, compressed, { [name]: false })
      assert.equal(control.visible, true)
      assert.equal(control.selected, true)
      assert.equal(control.disabled, true)
      assert.match(control.tooltip, /landscape page/)
      assert.match(control.tooltip, /Full and Compressed/)
      assert.equal(pageBreakControl(module, false, compressed, {}).visible, false)
    }
  }
})

test('progression modules default to dual values and switch to Current only independently', () => {
  for (const name of ['Empower Reading', 'SHES Foundations', 'FMCS Foundations', 'RLNS Foundations', 'Mathematics']) {
    const module = { id: name, name }
    assert.equal(detailsControl(module, true, {}).visible, true)
    assert.equal(detailsControl(module, true, {}).selected, true)
    assert.match(detailsControl(module, true, {}).tooltip, /Current only/)
    assert.equal(detailsControl(module, true, { [name]: false }).selected, false)
    assert.match(detailsControl(module, true, { [name]: false }).tooltip, /Initial and Current/)
    assert.equal(detailsControl(module, false, {}).visible, false)
  }
})

test('Intervention Details controls Additional Information and retains an independent Coding choice', () => {
  const intervention = { id: 'interventions', name: 'Intervention Focus' }
  const coding = { id: 'coding', name: 'Student Conditions and Coding' }
  assert.equal(detailsControl(intervention, true, {}).visible, true)
  assert.equal(detailsControl(intervention, true, {}).selected, true)
  assert.equal(detailsControl(intervention, false, {}).visible, false)
  assert.equal(detailsControl(intervention, true, { interventions: false }).selected, false)
  assert.equal(detailsControl(coding, true, { interventions: false }).selected, true)
  assert.match(detailsControl(intervention, true, {}).accessibleLabel, /Additional Information/)
  assert.match(detailsControl(coding, true, {}).accessibleLabel, /Goals/)
})

test('Coding Details defaults on and temporary choices remain available in both layouts', () => {
  const coding = { id: 'coding', name: 'Student Conditions and Coding' }
  assert.equal(detailsControl(coding, true, {}).selected, true)
  assert.equal(detailsControl(coding, true, {}).visible, true)
  assert.equal(detailsControl(coding, true, { coding: false }).selected, false)
  assert.equal(detailsControl(coding, false, {}).visible, false)
  assert.equal(detailsControl({ ...coding, name: 'Student Details' }, true, {}).visible, false)
  assert.equal(detailsControl({ ...coding, name: 'Signatures' }, true, {}).visible, false)
})

test('page break follows the default, with temporary overrides in both directions', () => {
  assert.equal(pageBreakControl(module, true, false, {}).selected, true)
  assert.equal(pageBreakControl(module, true, false, { strengths: false }).selected, false)
  assert.equal(pageBreakControl({ ...module, compiledPageBreak: false }, true, false, { strengths: true }).selected, true)
  assert.equal(pageBreakControl(module, true, false, {}).disabled, false)
  assert.equal(pageBreakControl(module, true, false, {}).visible, true)
})

test('turning print off hides the control; compressed disables it and retains Full choices', () => {
  assert.equal(pageBreakControl(module, false, false, {}).visible, false)
  const overrides = { strengths: false }
  assert.equal(pageBreakControl(module, true, true, overrides).disabled, true)
  assert.equal(pageBreakControl(module, true, true, overrides).selected, false)
  assert.equal(pageBreakControl(module, true, false, overrides).disabled, false)
  assert.equal(pageBreakControl(module, true, false, overrides).selected, false)
})

test('Student Details has no control and Signatures remains locked off when included', () => {
  assert.equal(pageBreakControl({ ...module, name: 'Student Details' }, true, false, {}).visible, false)
  const signatures = pageBreakControl({ ...module, name: 'Signatures' }, true, false, { strengths: true })
  assert.equal(signatures.visible, true)
  assert.equal(signatures.selected, false)
  assert.equal(signatures.disabled, true)
  assert.match(signatures.tooltip, /locked off/)
  assert.equal(pageBreakControl({ ...module, name: 'Signatures' }, false, false, {}).visible, false)
})

test('Comments inline placement suppresses its page split and keeps Details independent', () => {
  const comments = { id: 'comments', name: 'Teacher Comment and Next Steps', compiledPageBreak: true }
  assert.equal(commentsInlineControl(comments, true, false).selected, false)
  assert.equal(commentsInlineControl(comments, true, true).visible, true)
  assert.equal(commentsInlineControl(comments, false, true).visible, false)
  assert.equal(commentsInlineControl(module, true, true).visible, false)
  for (const compressed of [false, true]) {
    const split = pageBreakControl(comments, true, compressed, { comments: true }, true)
    assert.equal(split.visible, false)
    assert.equal(split.selected, false)
    assert.equal(split.disabled, true)
    assert.match(split.tooltip, /suppressed/)
    const collected = pageBreakControl(comments, true, compressed, { comments: false }, false)
    assert.equal(collected.visible, false)
    assert.equal(collected.selected, true)
    assert.equal(collected.disabled, true)
    assert.match(collected.tooltip, /always starts on a new page/)
  }
  assert.equal(pageBreakControl(comments, true, false, { comments: true }, false).selected, true)
  assert.equal(detailsControl(comments, true, {}).selected, true)
  assert.equal(detailsControl(comments, true, { comments: false }).selected, false)
  assert.match(detailsControl(comments, true, {}).tooltip, /inline and collected comments/)
  assert.equal(detailsControl(comments, false, {}).visible, false)
  assert.equal(pageBreakControl(module, true, false, {}, true).selected, true)
})


test('Reflection details follow Behaviour placeholders without Crisis controls', () => {
  const reflection = { id: 'reflection', name: 'Reflection and Transition' }
  assert.equal(detailsControl(reflection, true, {}).visible, true)
  assert.equal(detailsControl(reflection, true, {}).selected, true)
  assert.match(detailsControl(reflection, true, {}).tooltip, /Hide blank Reflection/)
  assert.equal(detailsControl(reflection, true, { reflection: false }).selected, false)
  assert.match(detailsControl(reflection, true, { reflection: false }).tooltip, /placeholders for blank fields/)
  assert.equal(detailsControl(reflection, false, {}).visible, false)
  assert.equal(goalSupplementControl(reflection, true, 'curriculum', true).visible, false)
})

test('Reflection page split becomes mandatory when Behaviour is absent or excluded and returns to its optional choice', () => {
  const reflection = { id: 'reflection', name: 'Reflection and Transition', compiledPageBreak: false }
  for (const compressed of [false, true]) {
    for (const override of [false, true]) {
      const locked = pageBreakControl(reflection, true, compressed, { reflection: override }, false, false)
      assert.equal(locked.visible, true)
      assert.equal(locked.disabled, true)
      assert.equal(locked.selected, true)
      assert.match(locked.tooltip, /Behaviour Plan is not included/)
      const optional = pageBreakControl(reflection, true, compressed, { reflection: override }, false, true)
      assert.equal(optional.visible, true)
      assert.equal(optional.disabled, compressed)
      assert.equal(optional.selected, override)
      assert.equal(pageBreakControl(reflection, false, compressed, {}, false, false).visible, false)
    }
  }
  assert.equal(pageBreakControl(reflection, true, false, {}, false, true).selected, false)
  assert.equal(pageBreakControl({ ...reflection, compiledPageBreak: true }, true, false, {}, false, true).selected, true)
  assert.equal(pageBreakControl(reflection, true, false, { reflection: false }, false, false).selected, true)
  assert.equal(pageBreakControl(reflection, true, false, { reflection: false }, false, true).selected, false)
})
