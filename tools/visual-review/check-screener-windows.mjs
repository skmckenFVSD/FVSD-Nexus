import { chromium } from 'playwright'
import assert from 'node:assert/strict'
import { fixture, schoolId } from './fixtures.mjs'
import { screenersFixture } from './screeners-fixture.mjs'

const origin = 'http://127.0.0.1:5173'
const browser = await chromium.launch({ channel: 'msedge', headless: true })
try {
  for (const [date, upcoming, closed] of [
    ['2026-12-15T18:00:00Z', ['Winter', 'Spring'], []],
    ['2027-02-15T18:00:00Z', ['Spring'], ['Fall']],
    ['2027-05-15T18:00:00Z', [], ['Fall', 'Winter']],
  ]) {
    const context = await browser.newContext({ viewport: { width: 1024, height: 768 }, timezoneId: 'America/Edmonton', serviceWorkers: 'block' })
    const errors = [], unexpected = []
    try {
      await context.route('**/*', route => {
        const request = route.request(), url = new URL(request.url())
        if (url.origin !== origin) { unexpected.push(url.origin); return route.abort() }
        if (!url.pathname.startsWith('/api/')) return route.continue()
        const data = request.method() === 'GET' ? screenersFixture(url) ?? fixture(url.pathname, url.search) : undefined
        if (data === undefined) { unexpected.push(request.method() + url.pathname); return route.fulfill({ status: 501, json: {} }) }
        if (url.pathname === '/api/assessments/dashboard') data.periods.forEach(period => {
          if (period.period > 1) { period.completed = 0; period.missing = [] }
        })
        return route.fulfill({ json: data })
      })
      const page = await context.newPage()
      page.on('pageerror', error => errors.push(error.message))
      await page.clock.setFixedTime(new Date(date))
      await page.goto(origin)
      await page.getByRole('button', { name: 'Student Screeners', exact: true }).click()
      const landing = page.locator('.screeners-landing')
      await landing.getByLabel('School', { exact: true }).selectOption(schoolId)
      const windows = landing.getByRole('region', { name: 'Completion by Period', exact: true })
      await windows.waitFor()
      for (const period of ['Fall', 'Winter', 'Spring']) {
        const card = windows.getByRole('button', { name: new RegExp(`^${period}`) })
        if (upcoming.includes(period)) {
          await card.getByText('Not started', { exact: true }).waitFor()
          await card.getByText('Upcoming window', { exact: true }).waitFor()
          assert.doesNotMatch(await card.innerText(), /missing/i)
          await card.click()
          await card.getByText('Not started', { exact: true }).waitFor()
          assert.equal(await card.getAttribute('aria-pressed'), 'true', 'Selecting a future period does not open its calendar window')
        } else {
          assert.match(await card.innerText(), /missing/)
          assert.equal(await card.getByText('Not started', { exact: true }).count(), 0)
        }
        if (closed.includes(period)) await card.getByText('Window closed', { exact: true }).waitFor()
      }
      assert.deepEqual(errors, []); assert.deepEqual(unexpected, [])
      console.log(`PASS ${date.slice(0, 10)}: future periods Not started, current/closed periods retain outstanding counts, selection does not change calendar status; synthetic reads only.`)
    } finally { await context.close() }
  }
} finally { await browser.close() }
