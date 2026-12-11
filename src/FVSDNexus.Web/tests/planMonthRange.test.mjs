import { readFile } from 'node:fs/promises'
import assert from 'node:assert/strict'
import test from 'node:test'
import ts from 'typescript'
import { createElement } from 'react'
import { renderToStaticMarkup } from 'react-dom/server'

const source = await readFile(new URL('../src/planMonthRange.ts', import.meta.url), 'utf8')
const compile = text => ts.transpileModule(text, { compilerOptions: { target: ts.ScriptTarget.ES2023, module: ts.ModuleKind.ESNext, jsx: ts.JsxEmit.ReactJSX } }).outputText
const helperUrl = `data:text/javascript;base64,${Buffer.from(compile(source)).toString('base64')}`
const { fullPlanMonthRange, movePlanMonthBoundary, schoolYearMonths } = await import(helperUrl)
const componentSource = await readFile(new URL('../src/StudentPlanMonthRange.tsx', import.meta.url), 'utf8')
const component = compile(componentSource)
  .replace(/(['"])\.\/planMonthRange\1/g, JSON.stringify(helperUrl))
  .replace(/(['"])react\/jsx-runtime\1/g, JSON.stringify(import.meta.resolve('react/jsx-runtime')))
  .replace(/(['"])react\1/g, JSON.stringify(import.meta.resolve('react')))
const { StudentPlanMonthRange } = await import(`data:text/javascript;base64,${Buffer.from(component).toString('base64')}`)

test('the full school year has ten aligned calendar months across December and January', () => {
  assert.deepEqual(fullPlanMonthRange, { startMonth: 0, endMonth: 9 })
  const months = schoolYearMonths('2026 / 2027')
  assert.equal(months.length, 10)
  assert.deepEqual(months[0], { name: 'September', shortName: 'Sep', year: 2026 })
  assert.deepEqual(months[3], { name: 'December', shortName: 'Dec', year: 2026 })
  assert.deepEqual(months[4], { name: 'January', shortName: 'Jan', year: 2027 })
  assert.deepEqual(months[9], { name: 'June', shortName: 'Jun', year: 2027 })
  assert.equal(schoolYearMonths('2023-2024')[5].year, 2024)
})

test('month handles cannot cross or leave September to June, and can select one month', () => {
  const original = { startMonth: 2, endMonth: 7 }
  assert.deepEqual(movePlanMonthBoundary(original, 'start', 9), { startMonth: 7, endMonth: 7 })
  assert.deepEqual(movePlanMonthBoundary(original, 'end', 0), { startMonth: 2, endMonth: 2 })
  assert.deepEqual(movePlanMonthBoundary(original, 'start', -4), { startMonth: 0, endMonth: 7 })
  assert.deepEqual(movePlanMonthBoundary(original, 'end', 99), { startMonth: 2, endMonth: 9 })
  assert.deepEqual(movePlanMonthBoundary(original, 'start', 3.3), { startMonth: 3, endMonth: 7 })
  assert.equal(movePlanMonthBoundary(original, 'start', Number.NaN), original)
  assert.deepEqual(original, { startMonth: 2, endMonth: 7 })
})

test('invalid or missing school years cannot create an unrelated date filter', () => {
  for (const year of ['', '2026', '2026/2028', '0000/0001', '9999/10000', 'current year']) assert.equal(schoolYearMonths(year), null)
})

test('both native handles expose month labels and each tick remains on the fixed school-year scale', () => {
  const html = renderToStaticMarkup(createElement(StudentPlanMonthRange, { schoolYear: '2026 / 2027', value: { startMonth: 3, endMonth: 4 }, onChange() {} }))
  assert.equal((html.match(/type="range"/g) ?? []).length, 2)
  assert.match(html, /aria-label="From month"/)
  assert.match(html, /aria-label="Through month"/)
  assert.match(html, /aria-valuetext="December 2026"/)
  assert.match(html, /aria-valuetext="January 2027"/)
  assert.equal((html.match(/min="0" max="9" step="1"/g) ?? []).length, 2)
  assert.equal((html.match(/<small>/g) ?? []).length, 10)
  assert.match(html, /Dec 2026 – Jan 2027/)
  const unavailable = renderToStaticMarkup(createElement(StudentPlanMonthRange, { schoolYear: '', value: fullPlanMonthRange, onChange() {} }))
  assert.equal((unavailable.match(/disabled=""/g) ?? []).length, 2)
})
