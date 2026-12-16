import { chromium } from 'playwright'
import assert from 'node:assert/strict'
import { fileURLToPath } from 'node:url'
import { fixture, schoolId } from './fixtures.mjs'
import { screenersFixture } from './screeners-fixture.mjs'
import { connectivityFixture } from './connectivity-fixture.mjs'

const origin = 'http://127.0.0.1:5173', schoolB = '33333333-3333-4333-8333-333333333333'
const browser = await chromium.launch({ channel: 'msedge', headless: true, ignoreDefaultArgs: ['--hide-scrollbars'] })
try {
  for (const profile of [
    { name: 'desktop', width: 1600, height: 1000 },
    { name: 'chromebook', width: 1024, height: 640 },
    { name: 'tablet', width: 1024, height: 768, touch: true },
    { name: 'teacher', width: 1024, height: 768, touch: true, role: 'Teacher' },
    { name: 'single-school-executive', width: 1194, height: 834, singleSchool: true },
  ]) {
    const context = await browser.newContext({ viewport: { width: profile.width, height: profile.height }, hasTouch: Boolean(profile.touch),
      timezoneId: 'America/Edmonton', serviceWorkers: 'block' })
    const errors = [], unexpected = [], queries = []
    const role = profile.role || 'Executive'
    let surveyFailure = false, manyMissing = false
    try {
      await context.route('**/*', route => {
        const request = route.request(), url = new URL(request.url())
        if (url.origin !== origin) { unexpected.push(url.origin); return route.abort() }
        if (!url.pathname.startsWith('/api/')) return route.continue()
        if (request.method() !== 'GET') { unexpected.push(`${request.method()} ${url.pathname}`); return route.fulfill({ status: 501, json: {} }) }
        queries.push(url.pathname + url.search)
        if (surveyFailure && url.pathname.endsWith('/surveys')) return route.fulfill({ status: 403, json: { title: 'Survey access is no longer available.' } })
        let data = connectivityFixture(url, role) ?? screenersFixture(url) ?? fixture(url.pathname, url.search)
        if (url.pathname === '/api/program-plans/dashboard') data = { schoolYear: '2026 / 2027', plans: [], sections: [{ id: 'plan-section', schoolId: url.searchParams.get('schoolId') || schoolId,
          schoolName: 'Example Community School', sectionGroup: 'Foundations', teacherId: 'teacher-01', teacherName: 'Example Teacher One', courseName: 'Foundations' }] }
        if (data === undefined) { unexpected.push(url.pathname); return route.fulfill({ status: 501, json: {} }) }
        if (url.pathname === '/api/me') data.activeDevelopmentRole = role
        if (url.pathname === '/api/assessments/context') {
          data.role = role
          if (profile.singleSchool || role === 'Teacher') { data.schools = data.schools.slice(0, 1); data.schoolSelectionEnabled = false; data.defaultSchoolId = schoolId }
          data.teacherLockedToSignedInUser = role === 'Teacher'
        }
        if (url.pathname === '/api/connectivity/dashboard' && manyMissing) {
          data.students.forEach(row => { row.surveys = [] })
          data.periods.forEach(window => { window.completed = 0 })
          data.accountability.forEach(teacher => { teacher.completed = 0; teacher.completionRate = 0 })
        }
        return route.fulfill({ json: data })
      })
      const page = await context.newPage()
      page.setDefaultTimeout(15000)
      page.on('pageerror', error => errors.push(error.message))
      await page.goto(origin)
      const go = name => page.getByRole('button', { name, exact: true }).click()
      const classes = page.locator('#class-assignment-filter-rail'), screeners = page.locator('#student-screeners-filter-rail'), plans = page.locator('#student-program-plans-filter-rail')
      const classField = label => classes.locator('label').filter({ has: page.getByText(label, { exact: true }) }).locator('select')
      const waitValue = async (locator, value) => {
        await locator.waitFor()
        await page.waitForFunction(({ id, value }) => document.getElementById(id)?.value === value, { id: await locator.evaluate(element => {
          if (!element.id) element.id = `connectivity-check-${Math.random().toString(16).slice(2)}`
          return element.id
        }), value })
      }
      if (!profile.singleSchool && role === 'Executive') {
        await classField('School').selectOption(schoolId)
        await classField('Section Group').selectOption('Literacy')
        await classField('Course Name').selectOption('ELA5')
        await classField('Teacher').selectOption('teacher-01')
      }
      await go('Student Connectivity')
      const landing = page.locator('.connectivity-landing'), rail = landing.locator('#student-connectivity-filter-rail')
      const field = label => rail.getByLabel(label, { exact: true })
      if (profile.singleSchool) {
        await landing.getByText('Select a permitted school', { exact: true }).filter({ hasNot: page.locator('option') }).last().waitFor()
        assert.equal(await field('School').isEnabled(), true, 'An Executive can select their only permitted school')
        await field('School').selectOption(schoolId)
      }
      await waitValue(field('School'), schoolId)
      await landing.getByRole('heading', { name: 'Completion by Period', exact: true }).waitFor()
      assert.equal(await field('Section Group').inputValue(), 'Homeroom'); assert.equal(await field('Section Group').isDisabled(), true)
      assert.equal(await rail.getByLabel('Course Name', { exact: true }).count(), 0)
      assert.equal(await rail.getByLabel('Assessment Type', { exact: true }).count(), 0)
      assert.deepEqual(await field('Survey Period').locator('option').allTextContents(), ['Fall', 'Spring'])
      assert.equal(await field('Teacher').inputValue(), '')
      await landing.locator('.hd-screeners-summary').waitFor()
      assert.equal(await landing.getByLabel('Show students', { exact: true }).count(), 0)
      assert.equal(await landing.locator('.connectivity-students article').getByText('Completed', { exact: true }).count(), 0)
      assert.equal(await landing.locator('.connectivity-students article').count(), role === 'Teacher' ? 1 : 5)
      assert.equal(await landing.getByRole('button', { name: /Add survey|Edit survey|Delete survey/i }).count(), 0)
      const menu = await page.locator('.hd-navigation__item-label').allTextContents()
      assert.equal(menu.indexOf('Student Connectivity'), menu.indexOf('Student Screeners') + 1)
      assert.equal(menu.indexOf('Student Program Plans'), menu.indexOf('Student Connectivity') + 1)
      assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true)
      if (role === 'Teacher') {
        assert.equal(await field('Teacher').isDisabled(), true)
        await landing.getByRole('heading', { name: 'Your completion', exact: true }).waitFor()
      } else {
        manyMissing = true
        await landing.getByRole('button', { name: 'Refresh', exact: true }).click()
        await landing.getByRole('heading', { name: 'Fall · Not recorded (30)', exact: true }).waitFor()
        await landing.getByRole('button', { name: 'Next', exact: true }).click()
        await landing.getByText('Connectivity Student 30', { exact: true }).waitFor()
        await landing.getByRole('button', { name: 'Previous', exact: true }).click()
        manyMissing = false
        await landing.getByRole('button', { name: 'Refresh', exact: true }).click()
        await landing.getByRole('heading', { name: 'Fall · Not recorded (5)', exact: true }).waitFor()
      }
      if (!profile.singleSchool && role === 'Executive') {
        await field('Teacher').selectOption('homeroom-02')
        await field('Survey Period').selectOption('3')
        await landing.getByRole('heading', { name: 'Teacher completion', exact: true }).waitFor()
        await go('Class Assignments')
        await waitValue(classField('Section Group'), 'Literacy'); await waitValue(classField('Course Name'), 'ELA5'); await waitValue(classField('Teacher'), 'teacher-01')
        await go('Student Screeners')
        await waitValue(screeners.getByLabel('Section Group', { exact: true }), 'Literacy')
        await screeners.getByLabel('Assessment Period', { exact: true }).selectOption('2')
        await go('Student Program Plans')
        await plans.waitFor()
        await go('Student Connectivity')
        await waitValue(field('Teacher'), 'homeroom-02'); await waitValue(field('Survey Period'), '3')
        await field('School').selectOption(schoolB)
        await go('Class Assignments')
        await waitValue(classField('School'), schoolB); await waitValue(classField('Section Group'), ''); await waitValue(classField('Teacher'), '')
        await go('Student Screeners')
        await waitValue(screeners.getByLabel('School', { exact: true }), schoolB)
        await waitValue(screeners.getByLabel('Section Group', { exact: true }), '')
        await waitValue(screeners.getByLabel('Assessment Period', { exact: true }), '2')
        await go('Student Program Plans')
        await waitValue(plans.locator('label').filter({ has: page.getByText('School', { exact: true }) }).locator('select'), schoolB)
        await go('Student Connectivity')
        await field('School').selectOption(schoolId)
      }
      await field('Survey Period').selectOption('3')
      await landing.locator('.hd-screeners-summary article').filter({ hasText: 'Not started' }).waitFor()
      assert.equal(await landing.locator('.hd-screeners-summary').getByText('Missing', { exact: true }).count(), 0)
      assert.equal(await landing.locator('.connectivity-students article').count(), 0)
      await landing.getByText('The Spring survey window has not started.', { exact: true }).waitFor()
      await field('Survey Period').selectOption('1')
      await landing.getByRole('heading', { name: `Fall · Not recorded (${role === 'Teacher' ? 1 : 5})`, exact: true }).waitFor()
      assert.equal(await landing.getByText('Connectivity Student 02', { exact: true }).count(), 0, 'Completed students are excluded')
      if (process.env.NEXUS_CONNECTIVITY_PROOF === '1') {
        await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/connectivity-${profile.name}.png`, import.meta.url)) })
        await landing.locator('.connectivity-students').evaluate(element => {
          const body = element.closest('.hd-screeners-dashboard__body')
          body.scrollTop += element.getBoundingClientRect().top - body.getBoundingClientRect().top - 16
        })
        await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/connectivity-${profile.name}-students.png`, import.meta.url)) })
      }
      await landing.getByRole('button', { name: 'View history', exact: true }).first().click()
      const dialog = page.getByRole('dialog', { name: 'View survey', exact: true })
      await dialog.locator('.connectivity-survey__answers li').nth(11).waitFor()
      assert.equal(await dialog.locator('.connectivity-survey__answers li').count(), 12)
      assert.equal(await dialog.locator('.connectivity-survey__answers script').count(), 0)
      await dialog.getByText('A saved answer\n<script>display as text</script>', { exact: true }).waitFor()
      assert.ok(await dialog.getByText('Not recorded', { exact: true }).count() > 0)
      assert.equal(await dialog.getByRole('button', { name: /Add|Edit|Delete/ }).count(), 0)
      await dialog.getByLabel('Saved survey', { exact: true }).selectOption('previous-survey')
      assert.equal(await dialog.locator('.connectivity-survey__answers li').count(), 5)
      await dialog.getByRole('button', { name: 'Help for this form', exact: true }).click()
      const help = page.locator('#nexus-context-help-panel')
      await help.waitFor()
      assert.ok((await help.locator('iframe').getAttribute('src')).includes('#view-a-connectivity-survey'))
      await help.getByRole('button', { name: 'Close help', exact: true }).click()
      for (const part of [dialog.locator('.ui-dialog__header'), dialog.locator('.ui-dialog__footer')]) {
        const bounds = await part.boundingBox()
        assert.ok(bounds.x >= 0 && bounds.y >= 0 && bounds.x + bounds.width <= profile.width + 1 && bounds.y + bounds.height <= profile.height + 1, 'Survey chrome stays inside the viewport')
      }
      await dialog.getByRole('button', { name: 'Close', exact: true }).focus()
      if (process.env.NEXUS_CONNECTIVITY_PROOF === '1') await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/connectivity-${profile.name}-survey.png`, import.meta.url)) })
      await page.keyboard.press('Escape'); await dialog.waitFor({ state: 'detached' })
      assert.equal(await landing.locator('.connectivity-students article').count(), role === 'Teacher' ? 1 : 5)
      surveyFailure = true
      await landing.getByRole('button', { name: 'View history', exact: true }).first().click()
      await dialog.getByRole('alert').getByText('Survey access is no longer available.', { exact: false }).waitFor()
      assert.equal(await dialog.locator('.connectivity-survey__answers li').count(), 0)
      surveyFailure = false
      await dialog.getByRole('button', { name: 'Retry', exact: true }).click()
      await dialog.locator('.connectivity-survey__answers li').nth(11).waitFor()
      await dialog.getByRole('button', { name: 'Close', exact: true }).click()
      for (const button of await landing.locator('.ui-button:visible').all()) {
        if (await button.getAttribute('class').then(value => value.includes('nexus-context-help-button'))) continue
        assert.ok((await button.boundingBox()).height >= (profile.touch ? 44 : 36))
      }
      const dashboardQueries = queries.filter(query => query.startsWith('/api/connectivity/dashboard'))
      assert.ok(dashboardQueries.length > 0)
      assert.ok(dashboardQueries.every(query => !/sectionGroup|courseNumber|assessmentType|period=2/.test(query)))
      assert.deepEqual(errors, []); assert.deepEqual(unexpected, [])
      console.log(`PASS ${profile.name}: Homeroom/Fall/Spring filters, School-only sharing, read-only current/historical surveys, safe text, denial/retry, pagination and viewport fit; no writes.`)
    } finally { await context.close() }
  }
} finally { await browser.close() }
