import { chromium } from 'playwright'
import assert from 'node:assert/strict'
import { mkdir, writeFile } from 'node:fs/promises'
import { dirname, join, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'
import { workspaceReviewViewports } from '../../src/FVSDNexus.Web/src/design-system/deviceSupport.ts'
import { fixture, fixtureSource, schoolId } from './fixtures.mjs'

const root = resolve(dirname(fileURLToPath(import.meta.url)), '../..')
const base = new URL(process.env.NEXUS_VISUAL_URL ?? 'http://127.0.0.1:5173/')
assert.ok(['http:', 'https:'].includes(base.protocol) && ['localhost', '127.0.0.1', '[::1]'].includes(base.hostname), 'Visual review only targets the local development server.')
assert.ok(!base.username && !base.password && base.pathname === '/' && !base.search && !base.hash, 'Use a bare local development URL.')
const chromebook = workspaceReviewViewports.find(item => item.id === 'chromebook')
const profiles = [
  { ...chromebook, folder: 'Chromebook', touch: false },
  { ...chromebook, id: 'chromebook-short', height: 640, folder: 'Chromebook', touch: false },
  ...['tablet-0', 'tablet-2'].map(id => ({ ...workspaceReviewViewports.find(item => item.id === id), folder: 'Tablet', touch: true })),
]
const channel = process.env.NEXUS_VISUAL_BROWSER ?? 'msedge'
// Chromium's default headless flag hides scrollbars. Keep them visible so the
// captures can be used to review the app's real overflow affordances.
const browser = await chromium.launch({ channel, headless: true, ignoreDefaultArgs: ['--hide-scrollbars'] })
const browserVersion = browser.version()
const records = []
const failures = []
try {
  for (const profile of profiles) {
    const directory = join(root, profile.folder)
    await mkdir(directory, { recursive: true })
    const context = await browser.newContext({ viewport: { width: profile.width, height: profile.height },
      screen: { width: profile.width, height: profile.height }, deviceScaleFactor: 1, hasTouch: profile.touch,
      isMobile: false, locale: 'en-CA', timezoneId: 'America/Edmonton', reducedMotion: 'reduce', serviceWorkers: 'block' })
    const unexpectedRequests = []
    const pageErrors = []
    // Intercept before navigation. Unknown APIs and external origins fail closed.
    await context.route('**/*', async route => {
      const request = route.request()
      const url = new URL(request.url())
      if (url.origin !== base.origin) { unexpectedRequests.push(url.origin); return route.abort() }
      if (!url.pathname.startsWith('/api/')) return route.continue()
      const data = request.method() === 'GET' ? fixture(url.pathname, url.search) : undefined
      if (data === undefined) {
        unexpectedRequests.push(`${request.method()} ${url.pathname}`)
        return route.fulfill({ status: 501, json: { title: 'No synthetic visual-review fixture for this request.' } })
      }
      return route.fulfill({ json: data })
    })
    const page = await context.newPage()
    page.on('pageerror', error => pageErrors.push(error.message))
    page.setDefaultTimeout(15000)
    const rail = page.locator('#class-assignment-filter-rail')
    const panel = page.locator('.hd-class-sections')
    async function capture(state, description) {
      await page.evaluate(() => document.fonts.ready)
      // Let layout and any frame-scheduled updates settle, without changing CSS.
      await page.evaluate(() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done))))
      const layout = await page.evaluate(() => {
        const rect = selector => {
          const element = document.querySelector(selector)
          if (!element || !element.getClientRects().length || getComputedStyle(element).visibility === 'hidden') return null
          const { x, y, width, height, right, bottom } = element.getBoundingClientRect()
          return { x, y, width, height, right, bottom }
        }
        const scrollArea = selector => {
          const element = document.querySelector(selector)
          if (!element || getComputedStyle(element).visibility === 'hidden') return null
          const style = getComputedStyle(element)
          return { clientHeight: element.clientHeight, scrollHeight: element.scrollHeight, scrollTop: element.scrollTop,
            scrollbarWidth: element.offsetWidth - element.clientWidth - parseFloat(style.borderLeftWidth) - parseFloat(style.borderRightWidth),
            paddingBottom: parseFloat(style.paddingBottom) }
        }
        return { viewport: { width: innerWidth, height: innerHeight }, rootWidth: document.documentElement.scrollWidth,
          rootHeight: document.documentElement.scrollHeight, header: rect('.hd-workspace__header'),
          actions: rect('.hd-workspace__header-actions'), heading: rect('.hd-workspace__heading'), rail: rect('#class-assignment-filter-rail'),
          filterLabel: rect('#class-assignment-filter-rail .hd-filter-rail__header span'),
          panelLabel: rect('.hd-class-sections__heading > div > span'),
          filterTitle: rect('#class-assignment-filter-rail .hd-filter-rail__header h2'),
          panelTitle: rect('.hd-class-sections__heading h1'), workspace: rect('.hd-class-assignment'),
          panel: rect('.hd-class-sections'), body: rect('.hd-class-sections__body'),
          lastStudent: rect('.hd-student-card:last-child'), bodyScroll: scrollArea('.hd-class-sections__body'),
          filterScroll: scrollArea('#class-assignment-filter-rail .hd-filter-rail__body') }
      })
      const checks = []
      if (layout.rootWidth > profile.width + 1 || layout.rootHeight > profile.height + 1) checks.push('Root document overflows the viewport')
      if (layout.actions && (layout.actions.right > profile.width + 1 || layout.actions.x < 0)) checks.push('Header actions exceed the viewport')
      if (layout.heading && layout.actions && layout.heading.right > layout.actions.x) checks.push('Header breadcrumb overlaps the action area')
      if (layout.filterLabel && Math.abs(layout.filterLabel.y - layout.panelLabel.y) > 1) checks.push('Filter and sections labels are misaligned')
      if (layout.filterTitle && Math.abs(layout.filterTitle.y - layout.panelTitle.y) > 1) checks.push('Filter and sections titles are misaligned')
      if (layout.panel && layout.workspace && layout.workspace.bottom - layout.panel.bottom < 15) checks.push('Panel needs a 16px bottom inset from the shell')
      for (const area of [layout.bodyScroll, layout.filterScroll])
        if (area && area.scrollHeight > area.clientHeight + 1 && area.scrollbarWidth < 8) checks.push('Scrollable body needs a visible scrollbar gutter')
      if (state.includes('scrolled-to-end') && layout.lastStudent && layout.body.bottom - layout.lastStudent.bottom < 15) checks.push('Final roster card needs bottom breathing room')
      assert.equal(layout.viewport.width, profile.width)
      assert.equal(layout.viewport.height, profile.height)
      assert.deepEqual(unexpectedRequests, [], 'No unknown API or external network requests are allowed')
      assert.deepEqual(pageErrors, [], 'No application errors are allowed')
      const filename = `class-assignments__executive__${state}__${profile.width}x${profile.height}.png`
      await page.screenshot({ path: join(directory, filename), fullPage: false, animations: 'disabled' })
      records.push({ filename, folder: profile.folder, screen: 'Class Assignments', role: 'Executive (synthetic fixture)', state,
        description, viewport: layout.viewport, deviceScaleFactor: 1, touchEnabled: profile.touch, browser: `Chromium (${channel}) ${browserVersion}`,
        fixtureSource, capturedAtUtc: new Date().toISOString(), layout, checks, visualReview: 'Pending human or agent image inspection' })
      if (checks.length) failures.push({ filename, checks })
      console.log(`${profile.folder}/${filename}${checks.length ? ' [layout warnings]' : ''}`)
    }
    try {
      await page.goto(base.href)
      await panel.getByText('Select a School', { exact: true }).waitFor()
      assert.equal(await rail.getByRole('button', { name: 'Reset filters' }).count(), 0)
      assert.equal(await rail.getByLabel(/^Section Group/).isDisabled(), true)
      await capture('school-not-selected__filters-open', 'Initial landing state: school required, dependent dropdowns disabled, reset hidden.')
      await rail.getByLabel(/^School/).selectOption(schoolId)
      await panel.getByText('Select a Section Group', { exact: true }).waitFor()
      await rail.getByLabel(/^Section Group/).waitFor({ state: 'visible' })
      assert.equal(await rail.getByLabel(/^Section Group/).isEnabled(), true)
      assert.equal(await rail.getByRole('button', { name: 'Reset filters' }).isVisible(), true)
      await capture('school-selected__filters-open', 'School chosen: section group enabled, course and teacher disabled, reset available.')
      await rail.getByLabel(/^Section Group/).selectOption('Literacy')
      await panel.getByRole('button', { name: /Example Teacher One/ }).waitFor()
      await capture('teacher-sections__filters-open', 'Literacy course and teacher cards with filters visible.')
      await rail.getByRole('button', { name: 'Close filters', exact: true }).click()
      await capture('teacher-sections__filters-closed', 'Literacy course and teacher cards with filters collapsed.')
      await panel.getByRole('button', { name: /Example Teacher One/ }).click()
      await panel.getByRole('button', { name: /Example Student 01/ }).waitFor()
      await capture('student-roster__filters-closed', 'Selected teacher section: synthetic student cards and roster scrolling.')
      await page.locator('.hd-workspace__filter-trigger').click()
      await rail.getByLabel(/^Student/).waitFor({ state: 'visible' })
      await capture('student-roster__filters-open', 'Student roster with five filters visible; reduced-height filter body can scroll.')
      await rail.getByRole('button', { name: 'Close filters', exact: true }).click()
      await panel.locator('.hd-class-sections__body').evaluate(element => { element.scrollTop = element.scrollHeight })
      await capture('student-roster__scrolled-to-end', 'Roster scrolled to the final student: visible scrollbar, bottom padding and shell inset.')
    } catch (error) {
      await page.screenshot({ path: join(root, '.azure', `visual-review-failure-${profile.id}.png`), fullPage: false })
      console.error(JSON.stringify({ profile: profile.id, pageErrors, unexpectedRequests, visibleText: (await page.locator('body').innerText()).slice(0, 2000) }))
      throw error
    } finally { await context.close() }
  }
} finally {
  await browser.close()
  for (const folder of ['Tablet', 'Chromebook']) {
    const rows = records.filter(record => record.folder === folder)
    await writeFile(join(root, folder, 'captures.json'), JSON.stringify({ schemaVersion: 1, fixtureSource, captures: rows }, null, 2) + '\n')
    await writeFile(join(root, folder, 'index.md'), `# ${folder} screenshot index\n\nSynthetic layout fixtures; Chromium viewport simulation, not a physical device test.\n\n| Screen and state | Viewport | Capture |\n|---|---|---|\n${rows.map(row => `| ${row.description} | ${row.viewport.width} × ${row.viewport.height} | [PNG](${row.filename}) |`).join('\n')}\n`)
  }
}
assert.deepEqual(failures, [], 'Resolve the recorded layout warnings before accepting these captures')
console.log(`Captured ${records.length} screenshots. Visual inspection is still required.`)
