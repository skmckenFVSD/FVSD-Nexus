import { chromium } from 'playwright'
import assert from 'node:assert/strict'
import { fileURLToPath } from 'node:url'
import { fixture, schoolId, sectionId } from './fixtures.mjs'
import { screenersFixture } from './screeners-fixture.mjs'

const origin = 'http://127.0.0.1:5173'
const browser = await chromium.launch({ channel: 'msedge', headless: true, ignoreDefaultArgs: ['--hide-scrollbars'] })
try {
  for (const profile of [{ name: 'desktop', width: 1600, height: 1000, touch: false },
    { name: 'chromebook', width: 1024, height: 640, touch: false }, { name: 'tablet', width: 1024, height: 768, touch: true }]) {
    const context = await browser.newContext({ viewport: { width: profile.width, height: profile.height }, hasTouch: profile.touch,
      timezoneId: 'America/Edmonton', serviceWorkers: 'block' })
    const unexpected = [], errors = [], simulatedWrites = []
    let saved = false, rejectSave = true, rosterMode = 'allowed', dashboardReads = 0, historyReads = 0
    try {
      await context.route('**/*', route => {
        const request = route.request(), url = new URL(request.url())
        if (url.origin !== origin) { unexpected.push(url.origin); return route.abort() }
        if (!url.pathname.startsWith('/api/')) return route.continue()
        const base = `/api/assessments/teacher-sections/${sectionId}/students`
        if (request.method() === 'POST' && url.pathname === `${base}/example-student-1/entry/tosrec`) {
          simulatedWrites.push(request.postDataJSON())
          if (rejectSave) return route.fulfill({ status: 409, contentType: 'application/problem+json', json: { title: 'Synthetic save conflict. Please try again.' } })
          saved = true
          return route.fulfill({ status: 201, json: {} })
        }
        if (request.method() !== 'GET') { unexpected.push(request.method() + url.pathname); return route.abort() }
        if (url.pathname === base && rosterMode === 'denied') return route.fulfill({ status: 403, contentType: 'application/problem+json', json: { title: 'The selected class is outside your assessment scope.' } })
        if (url.pathname === base && rosterMode === 'removed') return route.fulfill({ json: [] })
        let data
        if (url.pathname.startsWith(base + '/') && url.pathname.endsWith('/history')) {
          historyReads++
          data = fixture(`${base}/example-student-1/history`, url.search)
          const tosrec = data.groups.find(group => group.assessmentType === 'TOSREC')
          if (!saved) tosrec.records = tosrec.records.filter(record => !(record.schoolYear === '2026 / 2027' && record.period === 'Fall'))
        } else data = screenersFixture(url) ?? fixture(url.pathname, url.search)
        if (data === undefined) { unexpected.push(url.pathname); return route.fulfill({ status: 501, json: {} }) }
        if (url.pathname === '/api/me') data.activeDevelopmentRole = 'Data Administrator'
        if (url.pathname === '/api/assessments/context') data.role = 'Data Administrator'
        if (url.pathname === '/api/assessments/dashboard') {
          dashboardReads++
          if (saved) { const fall = data.periods[0]; fall.completed++; fall.missing = fall.missing.filter(student => student.id !== 'example-student-1') }
        }
        return route.fulfill({ json: data })
      })
      const page = await context.newPage()
      page.setDefaultTimeout(12000)
      page.on('pageerror', error => errors.push(error.message))
      await page.clock.setFixedTime(new Date('2026-12-15T10:00:00-07:00'))
      await page.goto(origin)
      const classRail = page.locator('#class-assignment-filter-rail')
      await classRail.getByLabel(/^School/).selectOption(schoolId)
      await classRail.getByLabel(/^Section Group/).selectOption('Literacy')
      await page.getByRole('button', { name: /Example Teacher One/ }).click()
      await page.getByRole('button', { name: /Example Student 01/ }).click()
      await page.getByRole('button', { name: 'Student Screeners', exact: true }).click()
      const landing = page.locator('.screeners-landing'), rail = landing.locator('#student-screeners-filter-rail')
      const followUp = landing.locator('.hd-screeners-missing')
      await followUp.getByRole('button', { name: 'Review', exact: true }).first().click()
      const review = page.getByRole('dialog', { name: 'Student review', exact: true })
      const history = review.getByRole('region', { name: 'Student Literacy Assessment History', exact: true })
      await history.getByRole('button', { name: 'View TOSREC Winter assessment', exact: true }).waitFor()
      const headingIds = await page.locator('.assessment-history-panel').evaluateAll(elements => elements.map(element => element.getAttribute('aria-labelledby')))
      assert.equal(new Set(headingIds).size, headingIds.length, 'Retained Class Assignments and modal histories have independent heading IDs')
      await review.getByRole('button', { name: 'Help with student review', exact: true }).click()
      const help = page.getByRole('region', { name: 'Context help', exact: true })
      await help.frameLocator('iframe').getByRole('heading', { name: "Read a student's assessment history", exact: true }).waitFor()
      await help.getByRole('button', { name: 'Close help', exact: true }).click()
      const geometry = await review.evaluate(element => { const rect = element.getBoundingClientRect(); return { right: rect.right, bottom: rect.bottom, width: element.clientWidth, content: element.scrollWidth } })
      assert.ok(geometry.right <= profile.width && geometry.bottom <= profile.height && geometry.content <= geometry.width + 1)
      if (process.env.NEXUS_STUDENT_REVIEW_PROOF === '1') await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/student-screener-review-${profile.name}.png`, import.meta.url)) })
      await history.getByRole('button', { name: 'View TOSREC Winter assessment', exact: true }).click()
      const view = page.getByRole('dialog', { name: 'View Student Assessment', exact: true })
      await view.waitFor()
      assert.equal(await page.locator('dialog:modal').count(), 2)
      await page.keyboard.press('Escape')
      await view.waitFor({ state: 'detached' })
      assert.equal(await review.isVisible(), true, 'Closing a child assessment leaves student review open')
      await history.getByRole('button', { name: 'Add Assessment', exact: true }).click()
      const add = page.getByRole('dialog', { name: 'Add Student Assessment', exact: true })
      await add.getByLabel('Assessment Type', { exact: true }).selectOption('TOSREC')
      await add.getByLabel(/^Assessment Date/).fill('2026-12-15')
      await add.getByRole('combobox', { name: 'Period', exact: true }).selectOption('1')
      await add.getByRole('combobox', { name: 'Exempt', exact: true }).selectOption('no')
      await add.getByRole('combobox', { name: 'Total Correct', exact: true }).selectOption('23')
      await add.getByRole('combobox', { name: 'Total Error', exact: true }).selectOption('3')
      await add.getByRole('button', { name: 'Save Assessment', exact: true }).click()
      await add.getByText('Synthetic save conflict. Please try again.', { exact: true }).waitFor()
      assert.equal(await review.isVisible(), true)
      const beforeSave = dashboardReads
      rejectSave = false
      await add.getByRole('button', { name: 'Save Assessment', exact: true }).click()
      await add.waitFor({ state: 'detached' })
      await history.getByText('TOSREC assessment added.', { exact: true }).waitFor()
      await history.getByRole('button', { name: 'View TOSREC Fall assessment', exact: true }).waitFor()
      assert.ok(dashboardReads > beforeSave, 'A saved assessment refreshes the underlying Screeners counts')
      await review.getByRole('button', { name: 'Close review', exact: true }).click()
      await review.waitFor({ state: 'detached' })
      assert.equal(await rail.getByLabel('School', { exact: true }).inputValue(), schoolId)
      assert.equal(await rail.getByLabel('Section Group', { exact: true }).inputValue(), 'Literacy')
      assert.equal(await rail.getByLabel('Course Name', { exact: true }).inputValue(), 'ELA5')
      assert.equal(await rail.getByLabel('Teacher', { exact: true }).inputValue(), 'teacher-01')
      assert.equal(await rail.getByLabel('Assessment Period', { exact: true }).inputValue(), '1')
      assert.equal(await followUp.getByText('Example Student 01', { exact: true }).count(), 0)
      const beforeDenied = historyReads
      rosterMode = 'denied'
      await followUp.getByRole('button', { name: 'Review', exact: true }).first().click()
      await review.getByText('The selected class is outside your assessment scope.', { exact: true }).waitFor()
      assert.equal(historyReads, beforeDenied, 'Denied membership never opens assessment history')
      rosterMode = 'removed'
      await review.getByRole('button', { name: 'Try again', exact: true }).click()
      await review.getByText('This student is no longer assigned to this class. Refresh Student Screeners and try again.', { exact: true }).waitFor()
      assert.equal(historyReads, beforeDenied)
      await review.getByRole('button', { name: 'Close student review', exact: true }).click()
      await page.getByRole('button', { name: 'Class Assignments', exact: true }).click()
      assert.equal(await classRail.getByLabel(/^Student/).inputValue(), 'example-student-1', 'The original Class Assignments student remains selected')
      assert.deepEqual(errors, []); assert.deepEqual(unexpected, []); assert.equal(simulatedWrites.length, 2)
      console.log(`PASS ${profile.name}: in-place review, authorized roster check, nested forms/help/Escape, simulated save/retry and dashboard refresh, filters and Class Assignments retained, access/removal errors; no service writes.`)
    } finally { await context.close() }
  }
} finally { await browser.close() }
