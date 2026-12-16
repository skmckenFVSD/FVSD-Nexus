import { chromium } from 'playwright'
import assert from 'node:assert/strict'
import { fileURLToPath } from 'node:url'
import { fixture, schoolId, sectionId } from './fixtures.mjs'

const origin = 'http://127.0.0.1:5173'
const browser = await chromium.launch({ channel: 'msedge', headless: true, ignoreDefaultArgs: ['--hide-scrollbars'] })
try {
  for (const profile of [{ name: 'desktop', width: 1600, height: 1000 }, { name: 'chromebook', width: 1024, height: 640 }, { name: 'tablet', width: 1024, height: 768, touch: true }]) {
    const context = await browser.newContext({ viewport: { width: profile.width, height: profile.height }, hasTouch: Boolean(profile.touch), timezoneId: 'America/Edmonton', serviceWorkers: 'block' })
    const errors = [], unexpected = [], reads = []
    let failHistory = false, failSurvey = false
    try {
      await context.route('**/*', route => {
        const request = route.request(), url = new URL(request.url())
        if (url.origin !== origin) { unexpected.push(url.origin); return route.abort() }
        if (!url.pathname.startsWith('/api/')) return route.continue()
        if (request.method() !== 'GET') { unexpected.push(request.method() + url.pathname); return route.fulfill({ status: 501, json: {} }) }
        reads.push(url.pathname)
        if (url.pathname === `/api/class-assignments/teacher-sections/${sectionId}/students/example-student-1/plans/synthetic-plan-current/modules`)
          return route.fulfill({ status: 403, json: { title: 'Synthetic plan preview access check.' } })
        if (url.pathname.startsWith('/api/connectivity/') && ((failHistory && url.pathname.endsWith('/history')) || (failSurvey && url.pathname.endsWith('/surveys'))))
          return route.fulfill({ status: 403, json: { title: 'Synthetic section access denied.' } })
        let data = fixture(url.pathname, url.search)
        if (url.pathname === `/api/class-assignments/teacher-sections/${sectionId}/students/example-student-1/plans`) data = [
          { id: 'synthetic-plan-current', schoolYear: '2026 / 2027', gradeAtPlan: 'Grade 5', schoolAtPlan: 'Example Community School', modifiedOn: '2026-12-14T18:00:00Z', status: 'Awaiting Signatures', statusCode: 4 },
          { id: 'synthetic-plan-old', schoolYear: '2025 / 2026', gradeAtPlan: 'Grade 4', schoolAtPlan: 'Example Community School', modifiedOn: '2026-05-14T18:00:00Z', status: 'Completed', statusCode: 5 },
        ]
        if (data === undefined) { unexpected.push(url.pathname); return route.fulfill({ status: 501, json: {} }) }
        return route.fulfill({ json: data })
      })
      const page = await context.newPage()
      page.setDefaultTimeout(15000)
      page.on('pageerror', error => errors.push(error.message))
      await page.goto(origin)
      const rail = page.locator('#class-assignment-filter-rail')
      const field = label => rail.locator('label').filter({ has: page.getByText(label, { exact: true }) }).locator('select')
      await field('School').selectOption(schoolId)
      const selectStudent = async group => {
        await field('Section Group').selectOption(group)
        await page.getByRole('button', { name: /Example Teacher One/ }).click()
        await page.getByRole('button', { name: /Example Student 01/ }).click()
      }
      for (const group of ['Literacy', 'Numeracy']) {
        const before = reads.filter(path => path.startsWith('/api/connectivity/')).length
        await selectStudent(group)
        await page.getByRole('heading', { name: `Student ${group} Assessment History`, exact: true }).waitFor()
        assert.equal(await page.locator('.connectivity-history-panel').count(), 0)
        assert.equal(reads.filter(path => path.startsWith('/api/connectivity/')).length, before)
      }
      await selectStudent('Foundations')
      const stack = page.locator('.hd-student-history-stack')
      const plan = stack.locator('.student-plan-panel'), history = stack.locator('.connectivity-history-panel')
      await history.getByText('7 / 10', { exact: true }).waitFor()
      const concernStyle = await history.locator('.ui-badge').evaluate(element => ({ color: getComputedStyle(element).color,
        childColor: getComputedStyle(element.firstElementChild).color, casing: getComputedStyle(element.firstElementChild).textTransform,
        labelColor: getComputedStyle(element.closest('article').querySelector('div > span')).color }))
      assert.equal(concernStyle.casing, 'none'); assert.equal(concernStyle.color, concernStyle.childColor)
      assert.notEqual(concernStyle.color, concernStyle.labelColor, 'BES concern retains the semantic badge colour')
      assert.deepEqual(await stack.locator(':scope > section > header h2').allTextContents(), ['Student Program Plan History', 'Student Foundations Assessment History', 'Student Connectivity History'])
      assert.equal(await history.getByText('Descriptive term', { exact: true }).count(), 0)
      assert.equal(await history.getByRole('button', { name: /Add|Edit|Delete/ }).count(), 0)
      for (const panel of [plan, history, stack.locator('.assessment-history-panel').nth(1)]) {
        assert.ok((await panel.locator(':scope > header').evaluate(element => getComputedStyle(element).backgroundImage)).includes('linear-gradient'))
        for (const button of await panel.getByRole('group').getByRole('button').all()) {
          const style = await button.evaluate(element => ({ height: element.getBoundingClientRect().height, font: parseFloat(getComputedStyle(element).fontSize) }))
          assert.ok(style.height >= (profile.touch ? 44 : 36) && style.font >= 13)
          assert.ok((await button.getAttribute('class')).includes('ui-button'))
        }
      }
      const currentOpen = plan.getByRole('button', { name: /Open .*2026/ })
      await currentOpen.waitFor()
      assert.ok((await currentOpen.getAttribute('class')).includes('ui-button'))
      await plan.getByRole('button', { name: 'Previous Years', exact: true }).click()
      await plan.getByText('2025 / 2026', { exact: true }).waitFor()
      await plan.getByRole('button', { name: 'Current Year', exact: true }).click()
      if (process.env.NEXUS_CONNECTIVITY_HISTORY_PROOF === '1') {
        await stack.evaluate(element => { element.parentElement.scrollTop = 0 })
        await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/connectivity-history-${profile.name}.png`, import.meta.url)) })
        await history.scrollIntoViewIfNeeded()
        await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/connectivity-history-${profile.name}-records.png`, import.meta.url)) })
      }
      await history.getByRole('button', { name: /View 2026.*Fall/ }).click()
      const dialog = page.getByRole('dialog', { name: 'View survey', exact: true })
      await dialog.getByText('7 / 10', { exact: true }).waitFor()
      await dialog.getByText('Moderate Concern', { exact: true }).waitFor()
      assert.equal(await dialog.locator('.connectivity-survey__answers li').count(), 12)
      const groups = dialog.locator('.connectivity-survey__question-group')
      assert.deepEqual(await groups.locator(':scope > h3').allTextContents(), ['Questions 1–5', 'Questions 6–10', 'Optional questions 11–12'])
      assert.deepEqual(await Promise.all((await groups.all()).map(group => group.locator('li').count())), [5, 5, 2])
      const boxes = await Promise.all((await groups.all()).map(group => group.boundingBox()))
      assert.ok(boxes.every(box => Math.abs(box.y - boxes[0].y) < 1), 'All three question groups share one row')
      assert.ok(boxes[0].x < boxes[1].x && boxes[1].x < boxes[2].x)
      assert.equal(await dialog.getByRole('img', { name: 'Yes', exact: true }).count(), 8)
      assert.equal(await dialog.getByRole('img', { name: 'No', exact: true }).count(), 3)
      await groups.nth(2).getByText('Optional saved response with more detail.', { exact: true }).waitFor()
      assert.equal(await dialog.evaluate(element => element.scrollWidth <= element.clientWidth + 1), true)
      assert.ok(await groups.locator('h4').first().evaluate(element => parseFloat(getComputedStyle(element).fontSize) <= 13))
      if (process.env.NEXUS_CONNECTIVITY_HISTORY_PROOF === '1') await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/connectivity-history-${profile.name}-bes.png`, import.meta.url)) })
      await dialog.getByRole('button', { name: 'Close', exact: true }).click()
      await history.getByRole('button', { name: 'Previous Years', exact: true }).click()
      assert.equal(await history.locator('.assessment-history-record').count(), 2)
      await history.getByText('Low Concern', { exact: true }).waitFor()
      await history.getByText('High Concern', { exact: true }).waitFor()
      await history.getByRole('button', { name: /View 2025.*Spring/ }).click()
      await dialog.getByText('5 / 5', { exact: true }).waitFor()
      assert.equal(await dialog.locator('.connectivity-survey__answers li').count(), 5)
      assert.equal(await groups.count(), 1)
      const primaryGroup = await groups.boundingBox(), columns = await dialog.locator('.connectivity-survey__question-columns').boundingBox()
      assert.ok(Math.abs(primaryGroup.width - columns.width) < 1, 'The primary bank uses the full available width')
      if (process.env.NEXUS_CONNECTIVITY_HISTORY_PROOF === '1') await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/connectivity-history-${profile.name}-primary.png`, import.meta.url)) })
      await dialog.getByRole('button', { name: 'Close', exact: true }).click()
      assert.equal(await history.getByRole('button', { name: 'Previous Years', exact: true }).getAttribute('aria-pressed'), 'true')
      failSurvey = true
      await history.getByRole('button', { name: /View 2025.*Spring/ }).click()
      await dialog.getByText('Synthetic section access denied.', { exact: false }).waitFor()
      assert.equal(await dialog.locator('.connectivity-survey__answers li').count(), 0)
      await dialog.getByRole('button', { name: 'Close', exact: true }).click(); failSurvey = false
      failHistory = true
      await history.getByRole('button', { name: 'Refresh', exact: true }).click()
      await history.getByText('Synthetic section access denied.', { exact: false }).waitFor()
      assert.equal(await history.locator('.assessment-history-record').count(), 0)
      failHistory = false
      await history.getByRole('button', { name: 'Retry', exact: true }).click()
      await history.getByText('Low Concern', { exact: true }).waitFor()
      await history.getByRole('button', { name: 'Help with Connectivity history', exact: true }).click()
      const help = page.locator('#nexus-context-help-panel')
      await help.waitFor()
      assert.ok((await help.locator('iframe').getAttribute('src')).includes('#student-connectivity-history'))
      await help.getByRole('button', { name: 'Close help', exact: true }).click()
      await selectStudent('Homeroom')
      await history.getByText('7 / 10', { exact: true }).waitFor()
      assert.deepEqual(await stack.locator(':scope > section > header h2').allTextContents(), ['Student Program Plan History', 'Student Connectivity History'])
      await plan.getByRole('button', { name: /Open .*2026/ }).click()
      await page.getByText('Synthetic plan preview access check.', { exact: false }).waitFor()
      await page.getByRole('button', { name: 'Class Assignment', exact: true }).click()
      await plan.getByRole('heading', { name: 'Student Program Plan History', exact: true }).waitFor()
      await history.getByText('7 / 10', { exact: true }).waitFor()
      assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true)
      for (const panel of [plan, history]) assert.equal(await panel.evaluate(element => element.scrollWidth <= element.clientWidth + 1), true)
      assert.deepEqual(errors, []); assert.deepEqual(unexpected, [])
      console.log(`PASS ${profile.name}: Foundations/Homeroom order, hidden Literacy/Numeracy, shared plan controls, history years, BES, authorized viewer, denial/retry, contextual help and fit; no writes.`)
    } finally { await context.close() }
  }
} finally { await browser.close() }
