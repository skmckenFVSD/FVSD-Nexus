import { chromium } from 'playwright'
import assert from 'node:assert/strict'
import { fileURLToPath } from 'node:url'
import { fixture, schoolId, sectionId } from './fixtures.mjs'
import { screenersFixture } from './screeners-fixture.mjs'

const origin = 'http://127.0.0.1:5173'
const browser = await chromium.launch({ channel: 'msedge', headless: true, ignoreDefaultArgs: ['--hide-scrollbars'] })
try {
  for (const [role, touch] of [['Executive', false], ['Teacher', true]]) {
    const context = await browser.newContext({ viewport: { width: 1024, height: 768 }, hasTouch: touch,
      timezoneId: 'America/Edmonton', serviceWorkers: 'block' })
    const unexpected = [], errors = [], queries = []
    let mode = 'normal'
    try {
      await context.route('**/*', route => {
        const request = route.request(), url = new URL(request.url())
        if (url.origin !== origin) { unexpected.push(url.origin); return route.abort() }
        if (!url.pathname.startsWith('/api/')) return route.continue()
        let data = request.method() === 'GET' ? screenersFixture(url, role) ?? fixture(url.pathname, url.search) : undefined
        if (data === undefined) { unexpected.push(request.method() + url.pathname); return route.fulfill({ status: 501, json: {} }) }
        if (url.pathname === '/api/me') data.activeDevelopmentRole = role
        if (url.pathname === '/api/assessments/context') {
          data.role = role
          if (role === 'Teacher') { data.defaultSchoolId = schoolId; data.schoolSelectionEnabled = false; data.teacherLockedToSignedInUser = true }
        }
        if (url.pathname === '/api/assessments/dashboard') {
          queries.push(url.search)
          // A newly published synthetic ADLOF row exercises its existing period reader.
          if (url.searchParams.get('sectionGroup') !== 'Numeracy') data.assessmentTypes.push({ value: 'ADLOF', label: 'ADLOF', curriculum: 'Literacy' })
          if (url.searchParams.get('assessmentType') === 'ADLOF') { data.assessmentType = 'ADLOF'; data.assessmentFocus = 'Literacy' }
          const expected = data.assessmentType === 'WRAT-5' ? 14 : data.assessmentType === 'PNSA' ? 10 : 40
          data.periods.forEach(period => {
            period.expected = expected; period.completed = expected - 2
            period.missing = period.missing.slice(0, 2)
            if (data.assessmentType === 'CTOPP' && period.period < 3) { period.expected = 0; period.completed = 0; period.missing = []; period.windowStatus = 'not-required' }
          })
          if (mode === 'no-roster' || mode === 'no-required') {
            data.rosterCount = mode === 'no-roster' ? 0 : 18
            data.periods.forEach(period => { period.expected = 0; period.completed = 0; period.missing = [] })
            data.accountability = []; data.recommendedActions = []
          }
          if (mode === 'no-matrix') {
            data.assessmentType = ''; data.assessmentTypes = []; data.testingRequirementsConfigured = false
            data.requirementMessage = 'No active testing requirements are configured for these sections in 2026 / 2027.'
            data.periods.forEach(period => { period.expected = 0; period.completed = 0; period.missing = []; period.windowStatus = 'not-configured' })
            data.accountability = []; data.recommendedActions = []
          }
        }
        return route.fulfill({ json: data })
      })
      const page = await context.newPage()
      page.setDefaultTimeout(12000)
      page.on('pageerror', error => errors.push(error.message))
      await page.clock.setFixedTime(new Date('2026-12-15T10:00:00-07:00'))
      await page.goto(origin)
      await page.getByRole('button', { name: 'Student Screeners', exact: true }).click()
      const landing = page.locator('.screeners-landing'), rail = landing.locator('#student-screeners-filter-rail')
      const type = rail.getByLabel('Assessment Type', { exact: true }), group = rail.getByLabel('Section Group', { exact: true })
      if (role === 'Executive') await rail.getByLabel('School', { exact: true }).selectOption(schoolId)
      await type.waitFor()
      const ready = async () => { await page.waitForFunction(() => { const field = document.querySelector('#student-screeners-filter-rail select[id$="-type"]'); return field && !field.disabled }) }
      await ready()
      assert.equal(await type.isEnabled(), true)
      assert.equal(await type.locator('option[value="NLM"]').count(), 0)
      await group.selectOption('Literacy'); await ready()
      await type.selectOption('ADLOF'); await ready()
      assert.equal(await type.inputValue(), 'ADLOF')
      await landing.locator('.hd-screeners-summary .is-complete').getByText('Fall · ADLOF', { exact: true }).waitFor()
      await group.selectOption('Numeracy'); await ready()
      assert.deepEqual(await type.locator('option').allTextContents(), ['WRAT-5', 'PNSA'])
      assert.equal(await type.inputValue(), 'WRAT-5')
      await landing.locator('.hd-screeners-summary .is-complete').getByText('12', { exact: true }).waitFor()
      await type.selectOption('PNSA'); await ready()
      await landing.locator('.hd-screeners-summary .is-complete').getByText('8', { exact: true }).waitFor()
      assert.equal(await group.locator('option[value="Literacy"]').count(), 1, 'Other section groups remain available')
      await group.selectOption('Foundations'); await ready()
      assert.ok((await type.locator('option').allTextContents()).includes('CTOPP'))
      assert.ok((await type.locator('option').allTextContents()).includes('WRAT-5'))
      await type.selectOption('CTOPP'); await ready()
      await landing.getByRole('heading', { name: 'Fall · No assessments required', exact: true }).waitFor()
      await group.selectOption('Numeracy'); await ready()
      const accountability = landing.locator('.hd-screeners-accountability')
      if (role === 'Executive') await rail.getByLabel('Teacher', { exact: true }).selectOption('teacher-01')
      else assert.equal(await rail.getByLabel('Teacher', { exact: true }).isDisabled(), true)
      await accountability.getByRole('heading', { name: role === 'Teacher' ? 'Your completion' : 'Teacher completion', exact: true }).waitFor()
      await accountability.getByText('12 of 14 WRAT-5 assessments complete', { exact: true }).waitFor()
      const review = page.getByRole('dialog', { name: 'Student review', exact: true })
      await landing.locator('.hd-screeners-missing').getByRole('button', { name: 'Review', exact: true }).first().click()
      const history = review.getByRole('region', { name: 'Student Numeracy Assessment History', exact: true })
      await history.getByRole('button', { name: 'View WRAT-5 Fall assessment', exact: true }).waitFor()
      assert.equal(await history.getByRole('region', { name: 'TOSREC', exact: true }).count(), 0)
      await review.getByRole('button', { name: 'Close review', exact: true }).click()
      if (process.env.NEXUS_MATRIX_DASHBOARD_PROOF === '1') {
        await accountability.scrollIntoViewIfNeeded()
        await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/matrix-dashboard-${role.toLowerCase()}.png`, import.meta.url)) })
      }
      mode = 'no-roster'
      await landing.getByRole('button', { name: 'Refresh', exact: true }).click()
      await accountability.getByText('No assigned students match these filters.', { exact: true }).waitFor()
      assert.doesNotMatch(await accountability.innerText(), /all schools|meet.*target/i)
      mode = 'no-required'
      await landing.getByRole('button', { name: 'Refresh', exact: true }).click()
      await accountability.getByText(role === 'Teacher' ? 'Your students do not require WRAT-5 assessments in Fall.' : "This teacher's students do not require WRAT-5 assessments in Fall.", { exact: true }).waitFor()
      mode = 'no-matrix'
      await landing.getByRole('button', { name: 'Refresh', exact: true }).click()
      await accountability.getByText('No active testing requirements are configured for these sections in 2026 / 2027.', { exact: true }).waitFor()
      assert.equal(await type.isDisabled(), true)
      assert.equal(await landing.locator('.hd-screeners-summary article > strong').first().innerText(), '—')
      mode = 'normal'
      await landing.getByRole('button', { name: 'Refresh', exact: true }).click(); await ready()
      await group.selectOption('Literacy'); await ready()
      assert.equal(await type.inputValue(), 'TOSREC')
      assert.ok(queries.some(query => query.includes('assessmentType=ADLOF')))
      assert.ok(queries.some(query => query.includes('assessmentType=PNSA')))
      assert.deepEqual(errors, []); assert.deepEqual(unexpected, [])
      console.log(`PASS ${role}: live selector contract, Literacy/Numeracy/Foundations switching, all Foundations types, ADLOF period selection, NLM excluded, changing counts, scoped review, individual/no-roster/no-requirement/unconfigured language; no writes.`)
    } finally { await context.close() }
  }
} finally { await browser.close() }
