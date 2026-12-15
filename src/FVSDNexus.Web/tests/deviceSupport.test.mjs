import { readFile } from 'node:fs/promises'
import assert from 'node:assert/strict'
import test from 'node:test'
import ts from 'typescript'
const source = await readFile(new URL('../src/design-system/deviceSupport.ts', import.meta.url), 'utf8')
const compiled = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2023, module: ts.ModuleKind.ESNext } }).outputText
const { workspaceDeviceIssue, requestLandscapeLock, tabletReviewViewports, workspaceReviewViewports } = await import(`data:text/javascript;base64,${Buffer.from(compiled).toString('base64')}`)

test('supported tablet review sizes are landscape and exclude phone layouts', () => {
  assert.equal(tabletReviewViewports.length, 5)
  for (const viewport of tabletReviewViewports) {
    assert.ok(viewport.width >= 1024 && viewport.width > viewport.height)
    assert.equal(workspaceDeviceIssue({ coarsePointer: true, screenWidth: viewport.width, screenHeight: viewport.height, orientationType: 'landscape-primary' }), null)
  }
})

test('Chromebook baseline is 1024 by 768 with mouse and keyboard review distinct from tablet review', () => {
  const baseline = workspaceReviewViewports.find(viewport => viewport.id === 'chromebook')
  assert.deepEqual(baseline, { id: 'chromebook', name: 'Chromebook baseline', width: 1024, height: 768, input: 'Mouse and keyboard' })
  assert.equal(new Set(workspaceReviewViewports.map(viewport => viewport.id)).size, workspaceReviewViewports.length)
  assert.equal(workspaceReviewViewports.filter(viewport => viewport.id.startsWith('tablet-')).length, tabletReviewViewports.length)
  assert.equal(workspaceDeviceIssue({ coarsePointer: false, screenWidth: 1024, screenHeight: 768 }), null)
})

test('tablet portrait requires rotation in both primary and secondary orientations', () => {
  for (const orientationType of ['portrait-primary', 'portrait-secondary', undefined])
    assert.equal(workspaceDeviceIssue({ coarsePointer: true, screenWidth: 768, screenHeight: 1024, orientationType }), 'portrait')
  assert.equal(workspaceDeviceIssue({ coarsePointer: true, screenWidth: 744, screenHeight: 1133 }), 'portrait')
  assert.equal(workspaceDeviceIssue({ coarsePointer: true, screenWidth: 1024, screenHeight: 768, orientationType: 'portrait-primary' }), 'portrait')
})

test('phones are unsupported in either orientation including large phone screens', () => {
  for (const [width, height] of [[390, 844], [844, 390], [440, 956], [956, 440]])
    assert.equal(workspaceDeviceIssue({ coarsePointer: true, screenWidth: width, screenHeight: height }), 'phone')
})

test('narrow desktop windows and unknown screen geometry are not misclassified as phones', () => {
  assert.equal(workspaceDeviceIssue({ coarsePointer: false, screenWidth: 600, screenHeight: 900, orientationType: 'portrait-primary' }), null)
  assert.equal(workspaceDeviceIssue({ coarsePointer: true, screenWidth: 0, screenHeight: 0 }), null)
})

test('keyboard and zoom viewport changes do not change the device orientation decision', () => {
  const device = { coarsePointer: true, screenWidth: 768, screenHeight: 1024, orientationType: 'portrait-primary' }
  assert.equal(workspaceDeviceIssue({ ...device, viewportHeight: 300 }), 'portrait')
  assert.equal(workspaceDeviceIssue({ ...device, orientationType: 'landscape-primary', viewportWidth: 512 }), null)
})

test('native orientation locking requires fullscreen and a supported method', async () => {
  let calls = 0
  const orientation = { async lock(value) { calls++; assert.equal(value, 'landscape'); assert.equal(this, orientation) } }
  assert.equal(await requestLandscapeLock(orientation, false), false)
  assert.equal(calls, 0)
  assert.equal(await requestLandscapeLock(undefined, true), false)
  assert.equal(await requestLandscapeLock({}, true), false)
  assert.equal(await requestLandscapeLock(orientation, true), true)
  assert.equal(calls, 1)
})

test('a browser rejecting orientation lock is handled without breaking the app', async () => {
  assert.equal(await requestLandscapeLock({ async lock() { throw new Error('Not supported') } }, true), false)
})
