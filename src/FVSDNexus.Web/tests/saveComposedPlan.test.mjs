import { readFile } from 'node:fs/promises'
import assert from 'node:assert/strict'
import test from 'node:test'
import ts from 'typescript'
const source = await readFile(new URL('../src/saveComposedPlan.ts', import.meta.url), 'utf8')
const compiled = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2023, module: ts.ModuleKind.ESNext } }).outputText
const { saveComposedPlan } = await import(`data:text/javascript;base64,${Buffer.from(compiled).toString('base64')}`)
const endpoint = '/api/class-assignments/teacher-sections/a/students/b/plans/c/document-preview'

test('saves the exact reviewed Blob with its protected receipt and plan version without client-supplied note metadata', async () => {
  const pdf = new Blob(['%PDF-exact composed bytes'], { type: 'application/pdf' })
  const controller = new AbortController()
  const document = { id: 'saved-note', fileName: 'Demo - IEP (December 11, 2026).pdf', title: 'Demo' }
  const result = await saveComposedPlan(endpoint, '"v1"', pdf, 'server-receipt', controller.signal, async (url, options) => {
    assert.equal(url, endpoint.replace('/document-preview', '/documents'))
    assert.equal(options.method, 'POST')
    assert.equal(options.credentials, 'include')
    assert.equal(options.redirect, 'manual')
    assert.equal(options.signal, controller.signal)
    assert.deepEqual(options.headers, { 'If-Match': '"v1"' })
    assert.deepEqual([...options.body.keys()], ['composition', 'pdf'])
    assert.equal(options.body.get('composition'), 'server-receipt')
    assert.equal(await options.body.get('pdf').text(), await pdf.text())
    return Response.json(document)
  })
  assert.deepEqual(result, document)
})

test('stale-plan errors remain actionable and login challenges do not navigate the user away', async () => {
  const pdf = new Blob(['%PDF-example'])
  await assert.rejects(saveComposedPlan(endpoint, '"v1"', pdf, 'receipt', new AbortController().signal,
    async () => Response.json({ title: 'The plan changed. Refresh preview.' }, { status: 409 })), /plan changed/)
  for (const status of [401, 302])
    await assert.rejects(saveComposedPlan(endpoint, '"v1"', pdf, 'receipt', new AbortController().signal,
      async () => new Response(null, { status })), /Sign in again/)
})

test('missing receipts and incorrect preview routes cannot upload a file', async () => {
  let calls = 0
  const fetcher = async () => { calls++; return Response.json({}) }
  for (const [url, receipt] of [[endpoint, ''], ['/wrong-endpoint', 'receipt']])
    await assert.rejects(saveComposedPlan(url, '"v1"', new Blob(['%PDF-test']), receipt, new AbortController().signal, fetcher), /Refresh/)
  assert.equal(calls, 0)
})
