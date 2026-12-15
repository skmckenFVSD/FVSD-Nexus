import { chromium } from 'playwright'
import assert from 'node:assert/strict'
import { fileURLToPath } from 'node:url'
import { fixture, schoolId } from './fixtures.mjs'
import { screenersFixture } from './screeners-fixture.mjs'

const origin = 'http://127.0.0.1:5173'
const schoolB = '33333333-3333-4333-8333-333333333333'
const browser = await chromium.launch({ channel: 'msedge', headless: true, ignoreDefaultArgs: ['--hide-scrollbars'] })
try {
  for (const profile of [{ name: 'desktop', width: 1600, height: 1000, touch: false },
    { name: 'chromebook', width: 1024, height: 640, touch: false }, { name: 'tablet', width: 1024, height: 768, touch: true }]) {
    const context = await browser.newContext({ viewport: { width: profile.width, height: profile.height }, hasTouch: profile.touch,
      timezoneId: 'America/Edmonton', serviceWorkers: 'block' })
    const unexpected = [], errors = [], reads = []
    let mode = 'success', hold = false, release
    try {
      await context.route('**/*', async route => {
        const request = route.request(), url = new URL(request.url())
        if (url.origin !== origin) { unexpected.push(url.origin); return route.abort() }
        if (!url.pathname.startsWith('/api/')) return route.continue()
        if (request.method() !== 'GET') { unexpected.push(request.method()); return route.fulfill({ status: 501, json: {} }) }
        if (url.pathname.startsWith('/api/assessments/testing-matrix/')) {
          reads.push(url.pathname + url.search)
          if (hold) { hold = false; await new Promise(resolve => { release = resolve }) }
          if (mode === 'denied') return route.fulfill({ status: 403, contentType: 'application/problem+json', json: { title: 'The selected school is outside your assessment scope.' } })
          if (mode === 'conflict') return route.fulfill({ status: 409, contentType: 'application/problem+json', json: { title: 'Multiple testing matrix rows apply to TOSREC.' } })
          const selectedSchool = url.pathname.split('/').at(-1)
          return route.fulfill({ json: { schoolId: selectedSchool, schoolYear: '2026 / 2027', rules: mode === 'empty' ? [] :
            ['TOSREC', 'TOWRE', 'CTOPP', 'LeNS', 'ADLOF', 'NLM', 'CELF-P', 'TOSWRF', 'WRAT-5', 'PNSA'].map((assessmentType, index) => ({
              id: `rule-${index}`, assessmentType, curriculum: index >= 8 ? 'Mathematics' : 'Literacy',
              schoolSpecificId: index === 0 ? selectedSchool : null,
              periods: [1, 2, 3].map(period => ({ period, label: ['', 'Fall', 'Winter', 'Spring'][period],
                required: index !== 0 || period !== 2, grades: index === 8 ? [0, 1, 2, 3, 4, 5, 6, 13, 14] : [1, 2, 3],
                completeByDate: index === 9 ? null : period === 1 ? '2026-12-18' : period === 2 ? '2027-03-31' : '2027-06-11' }))
            })) } })
        }
        const data = screenersFixture(url) ?? fixture(url.pathname, url.search)
        if (data === undefined) { unexpected.push(url.pathname); return route.fulfill({ status: 501, json: {} }) }
        return route.fulfill({ json: data })
      })
      const page = await context.newPage()
      page.setDefaultTimeout(12000)
      page.on('pageerror', error => errors.push(error.message))
      await page.goto(origin)
      await page.getByRole('button', { name: 'Student Screeners', exact: true }).click()
      const landing = page.locator('.screeners-landing'), rail = landing.locator('#student-screeners-filter-rail')
      const info = landing.getByRole('button', { name: 'Testing schedule', exact: true })
      const modal = page.getByRole('dialog', { name: 'Testing schedule', exact: true })
      const close = () => modal.getByRole('button', { name: 'Close testing schedule', exact: true }).click()
      await landing.locator('.hd-screeners-dashboard').getByText('Select a permitted school', { exact: true }).waitFor()
      await info.click()
      await modal.getByText('Select a school in Filters to view its testing schedule.', { exact: true }).waitFor()
      assert.equal(reads.length, 0)
      await page.keyboard.press('Escape')
      await modal.waitFor({ state: 'detached' })
      assert.equal(await info.evaluate(element => element === document.activeElement), true)
      await page.getByRole('switch', { name: 'Show contextual help', exact: true }).click()
      assert.equal(await landing.locator('[data-context-help]').count(), 0)
      assert.equal(await info.isVisible(), true, 'Information is independent of the contextual-help switch')
      const style = await info.evaluate(element => ({ color: getComputedStyle(element).color,
        shadow: getComputedStyle(element).boxShadow, glass: getComputedStyle(element, '::before').backgroundImage,
        height: element.getBoundingClientRect().height }))
      assert.equal(style.color, 'rgb(255, 255, 255)'); assert.equal(style.shadow, 'none'); assert.match(style.glass, /gradient/)
      assert.ok(style.height >= (profile.touch ? 44 : 32))
      await rail.getByLabel('School', { exact: true }).selectOption(schoolId)
      await landing.getByRole('heading', { name: 'Completion by Period', exact: true }).waitFor()
      await rail.getByLabel('Section Group', { exact: true }).selectOption('Literacy')
      await rail.getByLabel('Assessment Period', { exact: true }).selectOption('2')
      hold = true
      await info.click()
      await modal.getByText('Loading testing schedule…', { exact: true }).waitFor()
      release()
      const literacy = modal.getByRole('region', { name: 'Literacy testing schedule', exact: true })
      const math = modal.getByRole('region', { name: 'Mathematics testing schedule', exact: true })
      await math.waitFor()
      await modal.getByText('Example Community School · 2026 / 2027', { exact: true }).waitFor()
      const tosrec = literacy.getByRole('row').filter({ has: page.getByText('TOSREC', { exact: true }) })
      await tosrec.getByText('School schedule', { exact: true }).waitFor()
      await tosrec.getByText('Complete by December 18, 2026', { exact: true }).waitFor()
      await tosrec.getByText('Not required', { exact: true }).waitFor()
      assert.deepEqual(await tosrec.locator('th').evaluate(element => ({ font: parseFloat(getComputedStyle(element).fontSize), transform: getComputedStyle(element).textTransform })), { font: 13, transform: 'none' })
      const wrat = math.getByRole('row').filter({ has: page.getByText('WRAT-5', { exact: true }) })
      assert.equal(await wrat.getByText('Kindergarten, Grades 1–6, Collegiate, Graduated', { exact: true }).count(), 3)
      assert.equal(await math.getByText('Deadline not set', { exact: true }).count(), 3)
      assert.equal(reads.at(-1), `/api/assessments/testing-matrix/${schoolId}`, 'Schedule uses school scope across all dashboard groups/periods')
      const geometry = await modal.evaluate(element => ({ right: element.getBoundingClientRect().right,
        bottom: element.getBoundingClientRect().bottom, width: element.clientWidth, content: element.scrollWidth }))
      assert.ok(geometry.right <= profile.width && geometry.bottom <= profile.height && geometry.content <= geometry.width + 1)
      const body = modal.locator('.ui-dialog__body')
      await body.evaluate(element => { element.scrollTop = element.scrollHeight })
      assert.ok(await body.evaluate(element => element.scrollTop > 0), 'Schedule body scrolls for long matrices')
      await modal.getByRole('button', { name: 'Close', exact: true }).waitFor()
      if (process.env.NEXUS_SCHEDULE_STYLE_PROOF === '1') {
        await body.evaluate(element => { element.scrollTop = 0 })
        await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/testing-schedule-${profile.name}.png`, import.meta.url)) })
      }
      await close()
      mode = 'empty'; await info.click()
      await modal.getByText('No testing schedule has been published for this school and school year.', { exact: true }).waitFor()
      await close()
      mode = 'denied'; await info.click()
      await modal.getByText('The selected school is outside your assessment scope.', { exact: true }).waitFor()
      assert.equal(await modal.locator('table').count(), 0)
      mode = 'success'; await modal.getByRole('button', { name: 'Try again', exact: true }).click()
      await modal.getByRole('region', { name: 'Mathematics testing schedule', exact: true }).waitFor()
      await close()
      mode = 'conflict'; await info.click()
      await modal.getByText('Multiple testing matrix rows apply to TOSREC.', { exact: true }).waitFor()
      assert.equal(await modal.locator('table').count(), 0)
      await close()
      mode = 'success'
      await rail.getByLabel('School', { exact: true }).selectOption(schoolB)
      await info.click()
      await modal.getByText('Sample Learning Academy · 2026 / 2027', { exact: true }).waitFor()
      assert.equal(reads.at(-1), `/api/assessments/testing-matrix/${schoolB}`)
      await close()
      assert.deepEqual(errors, []); assert.deepEqual(unexpected, [])
      console.log(`PASS ${profile.name}: glass Info, hidden-help independence, no-school/loading/success/empty/denied/conflict/retry states, school scope, curricula, grade ranges, calendar deadlines, modal fit/scroll/focus; no writes.`)
    } finally { await context.close() }
  }
} finally { await browser.close() }
