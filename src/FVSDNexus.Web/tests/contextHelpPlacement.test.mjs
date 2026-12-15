import { readFile } from 'node:fs/promises'
import assert from 'node:assert/strict'
import test from 'node:test'
import ts from 'typescript'
const source = await readFile(new URL('../src/contextHelpPlacement.ts', import.meta.url), 'utf8')
const compiled = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2023, module: ts.ModuleKind.ESNext } }).outputText
const { contextHelpPlacement } = await import(`data:text/javascript;base64,${Buffer.from(compiled).toString('base64')}`)

test('left and right sources open companion help on the opposite edge at supported sizes', () => {
  for (const [width, height] of [[1024, 640], [1024, 768], [1194, 834], [2240, 1260]]) {
    const viewport = { width, height }
    const filters = contextHelpPlacement(viewport, { left: 220, right: 252, top: 104 }, 336)
    assert.equal(filters.side, 'right')
    assert.equal(filters.width, 336)
    assert.ok(filters.left >= 352)
    const form = contextHelpPlacement(viewport, { left: width - 100, right: width - 68, top: 40 }, 336)
    assert.equal(form.side, 'left')
    assert.equal(form.left, 16)
    assert.ok(form.top + form.height <= height - 16)
  }
})

test('manual side persists after its source disappears and resize keeps help inside the visible area', () => {
  const moved = contextHelpPlacement({ width: 1024, height: 640 }, undefined, 336, 'left')
  assert.equal(moved.side, 'left')
  for (const [width, height] of [[1024, 360], [800, 500], [320, 300]]) {
    const panel = contextHelpPlacement({ width, height }, { left: 900, right: 932, top: 700 }, 336, 'right')
    assert.ok(panel.left >= 16 && panel.top >= 16)
    assert.ok(panel.left + panel.width <= width - 16)
    assert.ok(panel.top + panel.height <= height - 16)
  }
})

test('companion aligns to the workspace body and fills its height without a 640px cap', () => {
  const body = { top: 82, bottom: 1244 }
  const panel = contextHelpPlacement({ width: 2240, height: 1260 }, { left: 200, right: 232, top: 110 }, 352, undefined, body)
  assert.equal(panel.top, body.top)
  assert.equal(panel.height, body.bottom - body.top)
  const resized = contextHelpPlacement({ width: 1024, height: 640 }, undefined, 288, 'left', body)
  assert.equal(resized.top, body.top)
  assert.equal(resized.top + resized.height, 624)
})

test('both sides align to the body content edges and remain clear of an expanded menu', () => {
  const viewport = { width: 1600, height: 1000 }
  const body = { left: 304, right: 1584, top: 82, bottom: 984 }
  const left = contextHelpPlacement(viewport, undefined, 352, 'left', body)
  const right = contextHelpPlacement(viewport, undefined, 352, 'right', body)
  assert.equal(left.left, body.left)
  assert.equal(right.left + right.width, body.right)
  assert.equal(left.width, right.width)
  assert.equal(left.top, right.top)
  assert.equal(left.height, right.height)
})
