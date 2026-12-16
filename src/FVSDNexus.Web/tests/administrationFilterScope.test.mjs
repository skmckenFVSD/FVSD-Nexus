import { readFile } from 'node:fs/promises'
import assert from 'node:assert/strict'
import test from 'node:test'
import ts from 'typescript'
const source = await readFile(new URL('../src/administrationFilterScope.ts', import.meta.url), 'utf8')
const compiled = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2023, module: ts.ModuleKind.ESNext } }).outputText
const { compatibleAdministrationScope, updateAdministrationScope, receivedAdministrationScope } = await import(`data:text/javascript;base64,${Buffer.from(compiled).toString('base64')}`)
const original = { schoolId: 'school-a', sectionGroup: 'Literacy', courseNumber: 'ELA5', teacherId: 'teacher-a' }

test('Connectivity shares School without replacing a destination group, course or teacher', () => {
  const connectivity = { schoolId: 'school-a', sectionGroup: 'Homeroom', courseNumber: 'HR', teacherId: 'homeroom-teacher' }
  assert.deepEqual(receivedAdministrationScope(original, connectivity, true), original)
  assert.deepEqual(receivedAdministrationScope(original, { ...connectivity, schoolId: 'school-b' }, true), { schoolId: 'school-b', sectionGroup: '', courseNumber: '', teacherId: '' })
  assert.deepEqual(receivedAdministrationScope(original, connectivity, false), connectivity)
})

test('changing a parent scope clears descendants and preserves explicit replacement values', () => {
  assert.deepEqual(updateAdministrationScope(original, { schoolId: 'school-b' }), { schoolId: 'school-b', sectionGroup: '', courseNumber: '', teacherId: '' })
  assert.deepEqual(updateAdministrationScope(original, { sectionGroup: 'Foundations' }), { ...original, sectionGroup: 'Foundations', courseNumber: '', teacherId: '' })
  assert.deepEqual(updateAdministrationScope(original, { courseNumber: 'ELA6', teacherId: 'teacher-b' }), { ...original, courseNumber: 'ELA6', teacherId: 'teacher-b' })
  assert.deepEqual(updateAdministrationScope(original, { teacherId: 'teacher-b' }), { ...original, teacherId: 'teacher-b' })
  assert.deepEqual(original, { schoolId: 'school-a', sectionGroup: 'Literacy', courseNumber: 'ELA5', teacherId: 'teacher-a' })
})

test('incoming scopes are restricted to permitted schools and locked school defaults', () => {
  const schools = [{ id: 'school-a' }, { id: 'school-b' }]
  assert.deepEqual(compatibleAdministrationScope(original, schools, null, false), original)
  assert.deepEqual(compatibleAdministrationScope(original, [{ id: 'school-b' }], null, false), { schoolId: '', sectionGroup: '', courseNumber: '', teacherId: '' })
  assert.deepEqual(compatibleAdministrationScope(original, schools, 'school-b', true), { schoolId: 'school-b', sectionGroup: '', courseNumber: '', teacherId: '' })
})

test('section-group incompatibility does not overwrite the shared source and Mathematics matches Numeracy', () => {
  const incoming = { ...original, sectionGroup: 'Mathematics' }
  assert.equal(compatibleAdministrationScope(incoming, [{ id: 'school-a' }], null, false, ['Numeracy']).sectionGroup, 'Numeracy')
  const homeroom = { ...original, sectionGroup: 'Homeroom' }
  assert.deepEqual(compatibleAdministrationScope(homeroom, [{ id: 'school-a' }], null, false, ['Literacy', 'Numeracy', 'Foundations']),
    { ...homeroom, sectionGroup: '', courseNumber: '' })
  assert.equal(homeroom.sectionGroup, 'Homeroom')
})
