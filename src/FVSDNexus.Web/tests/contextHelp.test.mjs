import { readFile, readdir } from 'node:fs/promises'
import { createHash } from 'node:crypto'
import { Script } from 'node:vm'
import assert from 'node:assert/strict'
import test from 'node:test'
import ts from 'typescript'
const source = await readFile(new URL('../src/helpTopics.ts', import.meta.url), 'utf8')
const compiled = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2023, module: ts.ModuleKind.ESNext } }).outputText
const { helpTopics, assessmentHelpTopic, guideTopicUrl, matchingGuideTopics } = await import(`data:text/javascript;base64,${Buffer.from(compiled).toString('base64')}`)
const web = new URL('../public/help/', import.meta.url)
const published = new URL('../../../publish/user-guide/', import.meta.url)
const guideSources = new URL('../../../docs/user-guide/', import.meta.url)
const catalog = JSON.parse(await readFile(new URL('topics.json', web), 'utf8'))
const html = await readFile(new URL('index.html', web), 'utf8')
const normalise = value => value.replace(/\r\n/g, '\n')

test('each screen and control help binding points to a unique existing guide destination', () => {
  assert.equal(catalog.version, 1)
  const ids = catalog.topics.map(topic => topic.id)
  assert.equal(new Set(ids).size, ids.length)
  for (const topic of Object.values(helpTopics)) assert.ok(ids.includes(topic), `Missing help destination: ${topic}`)
  for (const topic of catalog.topics) assert.ok(html.includes(`id="${topic.id}"`), `Missing HTML topic: ${topic.id}`)
})

test('each assessment has a specific topic, including intentionally unfinished guidance', () => {
  const types = ['TOSREC', 'TOSWRF', 'TOWRE', 'CTOPP', 'LeNS', 'ADLOF', 'NLM', 'CELF-P', 'WRAT-5', 'PNSA']
  const destinations = types.map(assessmentHelpTopic)
  assert.equal(new Set(destinations).size, types.length)
  for (const destination of destinations) {
    assert.ok(catalog.topics.some(topic => topic.id === destination), destination)
    assert.notEqual(destination, helpTopics.screeners)
  }
  assert.equal(assessmentHelpTopic(' towre rw '), helpTopics.towre)
  assert.equal(assessmentHelpTopic('TOWRE NW'), helpTopics.towre)
  assert.equal(assessmentHelpTopic(''), helpTopics.screeners)
})

test('in-app content and assets are identical to the full guide output', async () => {
  assert.equal(normalise(html), normalise(await readFile(new URL('index.html', published), 'utf8')))
  assert.deepEqual(catalog, JSON.parse(await readFile(new URL('topics.json', published), 'utf8')))
  for (const filename of await readdir(new URL('assets/', published))) {
    assert.deepEqual(await readFile(new URL(`assets/${filename}`, web)), await readFile(new URL(`assets/${filename}`, published)))
  }
})

test('guide changes require regenerated help rather than silently shipping stale instructions', async () => {
  for (const chapter of new Set(catalog.topics.map(topic => topic.source))) {
    assert.match(chapter, /^\d{2}-[a-z-]+\.md$/)
    const markdown = normalise(await readFile(new URL(chapter, guideSources), 'utf8'))
    const hash = createHash('sha256').update(markdown).digest('hex')
    assert.ok(catalog.topics.filter(topic => topic.source === chapter).every(topic => topic.sourceHash === hash), `Rebuild guide/help for ${chapter}`)
  }
})

test('guide links keep topic fragments encoded and embedded mode separate from the full guide', () => {
  assert.equal(guideTopicUrl(helpTopics.compose), '/help/index.html#compose-a-plan')
  assert.equal(guideTopicUrl(helpTopics.classes, true), '/help/index.html?embed=1#find-your-class')
  assert.equal(guideTopicUrl(helpTopics.classFilters, true, true), '/help/index.html?embed=1&compact=1#class-assignment-filters')
  assert.equal(guideTopicUrl('https://example.test/?private=value'), '/help/index.html#https%3A%2F%2Fexample.test%2F%3Fprivate%3Dvalue')
})

test('topic search matches words across chapter and title without changing the selected content', () => {
  const original = JSON.stringify(catalog)
  assert.ok(matchingGuideTopics(catalog.topics, ' compose PLAN ').some(topic => topic.id === helpTopics.compose))
  assert.ok(matchingGuideTopics(catalog.topics, 'class filters').some(topic => topic.id === helpTopics.classFilters))
  assert.equal(matchingGuideTopics(catalog.topics, '').length, catalog.topics.length)
  assert.equal(matchingGuideTopics(catalog.topics, 'not-a-real-topic-xyz').length, 0)
  assert.equal(JSON.stringify(catalog), original)
})

test('generated guide scripts remain valid JavaScript with contextual embedding enabled', () => {
  const scripts = [...html.matchAll(/<script>([\s\S]*?)<\/script>/g)]
  assert.ok(scripts.length > 0)
  for (const script of scripts) assert.doesNotThrow(() => new Script(script[1]))
})
