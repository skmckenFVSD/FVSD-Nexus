import { chromium } from 'playwright'
import assert from 'node:assert/strict'
import { fixture, schoolId } from './fixtures.mjs'
import { screenersFixture } from './screeners-fixture.mjs'

const origin = 'http://127.0.0.1:5173'
const schoolB = '33333333-3333-4333-8333-333333333333'
const browser = await chromium.launch({ channel: 'msedge', headless: true })
try {
  for (const touch of [false, true]) {
    const context = await browser.newContext({ viewport: { width: 1024, height: 768 }, hasTouch: touch,
      timezoneId: 'America/Edmonton', serviceWorkers: 'block' })
    const unexpected = [], errors = [], calls = []
    let role = 'Executive'
    try {
      await context.route('**/*', route => {
        const request = route.request(), url = new URL(request.url())
        if (url.origin !== origin) { unexpected.push(url.origin); return route.abort() }
        if (!url.pathname.startsWith('/api/')) return route.continue()
        calls.push(`${request.method()} ${url.pathname}${url.search}`)
        // This role change is simulated locally; no write is sent to a service.
        if (request.method() === 'POST' && url.pathname === '/api/development/role') {
          role = request.postDataJSON().role
          return route.fulfill({ json: { activeDevelopmentRole: role, rlsIdentity: 'layout-review@example.invalid', rlsEvaluation: 'Synthetic' } })
        }
        if (request.method() !== 'GET') { unexpected.push(`${request.method()} ${url.pathname}`); return route.fulfill({ status: 501, json: {} }) }
        let data
        if (url.pathname === '/api/program-plans/dashboard') data = { schoolYear: url.searchParams.get('schoolYear'), plans: [], sections: [
          { id: 'plan-section-a', schoolId: url.searchParams.get('schoolId') || schoolId, schoolName: 'Example school', sectionGroup: 'Foundations', teacherId: 'teacher-01', teacherName: 'Example Teacher One', courseName: 'Foundations' },
          { id: 'plan-section-b', schoolId: url.searchParams.get('schoolId') || schoolId, schoolName: 'Example school', sectionGroup: 'Foundations', teacherId: 'teacher-02', teacherName: 'Example Teacher Two', courseName: 'Foundations' },
        ] }
        else if (url.pathname === '/api/integrations/docusign/status') data = { configured: false, connected: false,
          environment: 'Synthetic', authenticationMode: 'JwtGrant', designatedAccountEmail: '', connectedEmail: null,
          missingConfiguration: [], mcpEndpoint: '' }
        else data = screenersFixture(url) ?? fixture(url.pathname, url.search)
        if (data === undefined) { unexpected.push(url.pathname); return route.fulfill({ status: 501, json: {} }) }
        if (url.pathname === '/api/assessments/context') data.role = role === 'Data Analyst' ? 'Data Administrator' : role
        if (url.pathname === '/api/me') data.activeDevelopmentRole = role
        if (url.pathname === '/api/assessments/dashboard') data.teachers.push({ value: 'teacher-02', label: 'Example Teacher Two' })
        return route.fulfill({ json: data })
      })
      const page = await context.newPage()
      page.setDefaultTimeout(12000)
      page.on('pageerror', error => errors.push(error.message))
      await page.goto(origin)
      const classes = page.locator('#class-assignment-filter-rail')
      const screeners = page.locator('#student-screeners-filter-rail')
      const plans = page.locator('#student-program-plans-filter-rail')
      const field = (rail, label) => rail === screeners ? rail.getByLabel(label, { exact: true })
        : rail.locator('label').filter({ has: page.getByText(label, { exact: true }) }).locator('select')
      const go = name => page.getByRole('button', { name, exact: true }).click()
      const value = async (locator, expected) => {
        await locator.waitFor()
        await page.waitForFunction(({ id, expected }) => document.getElementById(id)?.value === expected,
          { id: await locator.evaluate(element => { if (!element.id) element.id = `test-control-${Math.random().toString(16).slice(2)}`; return element.id }), expected })
      }
      await field(classes, 'School').selectOption(schoolId)
      await field(classes, 'Section Group').selectOption('Literacy')
      await page.getByRole('button', { name: /Example Teacher One/ }).click()
      await page.getByRole('button', { name: /Example Student 01/ }).click()
      await value(field(classes, 'Student'), 'example-student-1')
      await go('Student Screeners')
      await value(field(screeners, 'School'), schoolId)
      await value(field(screeners, 'Section Group'), 'Literacy')
      await value(field(screeners, 'Course Name'), 'ELA5')
      await value(field(screeners, 'Teacher'), 'teacher-01')
      await page.getByRole('heading', { name: 'Completion by Period', exact: true }).waitFor()
      await field(screeners, 'Assessment Period').selectOption('2')
      await go('Class Assignments')
      await value(field(classes, 'Student'), 'example-student-1')
      await go('Student Program Plans')
      await value(field(plans, 'School'), schoolId)
      await value(field(plans, 'Section group'), '')
      await value(field(plans, 'Teacher'), 'teacher-01')
      await field(plans, 'School year').selectOption('2025 / 2026')
      await field(plans, 'Plan status').selectOption('Draft')
      const contextCalls = calls.filter(call => call === 'GET /api/assessments/context').length
      await go('Student Screeners')
      await value(field(screeners, 'Assessment Period'), '2')
      await go('Class Assignments')
      await value(field(classes, 'Student'), 'example-student-1')
      await go('Student Program Plans')
      await value(field(plans, 'School year'), '2025 / 2026')
      await value(field(plans, 'Plan status'), 'Draft')
      assert.equal(calls.filter(call => call === 'GET /api/assessments/context').length, contextCalls, 'Returning pages retain their mounted context')
      await field(plans, 'Section group').selectOption('Foundations')
      await field(plans, 'Teacher').selectOption('teacher-02')
      await go('Student Screeners')
      await value(field(screeners, 'Section Group'), 'Foundations')
      await value(field(screeners, 'Teacher'), 'teacher-02')
      await go('Class Assignments')
      await value(field(classes, 'Section Group'), 'Foundations')
      await value(field(classes, 'Teacher'), 'teacher-02')
      assert.equal(await field(classes, 'Student').count(), 0, 'Changed class scope drops the old student')
      await go('Security and access')
      await page.getByRole('heading', { name: 'Signed-in identity', exact: true }).waitFor()
      await go('Class Assignments')
      await value(field(classes, 'Teacher'), 'teacher-02')
      assert.equal(calls.filter(call => call === 'GET /api/assessments/context').length, contextCalls, 'Unrelated destinations retain visited pages')
      await field(classes, 'Section Group').selectOption('Homeroom')
      await go('Student Screeners')
      await value(field(screeners, 'Section Group'), '')
      await go('Class Assignments')
      await value(field(classes, 'Section Group'), 'Homeroom')
      await field(classes, 'Section Group').selectOption('Literacy')
      await field(classes, 'Course Name').selectOption('ELA6')
      await field(classes, 'Teacher').selectOption('teacher-03')
      await go('Student Screeners')
      await value(field(screeners, 'Section Group'), 'Literacy')
      await value(field(screeners, 'Course Name'), '')
      await value(field(screeners, 'Teacher'), '')
      await go('Class Assignments')
      await value(field(classes, 'Course Name'), 'ELA6')
      await value(field(classes, 'Teacher'), 'teacher-03')
      await go('Student Screeners')
      await field(screeners, 'School').selectOption(schoolB)
      await go('Student Program Plans')
      await value(field(plans, 'School'), schoolB)
      await value(field(plans, 'Section group'), '')
      await value(field(plans, 'Teacher'), '')
      await value(field(plans, 'Plan status'), 'Draft')
      await go('Class Assignments')
      await value(field(classes, 'School'), schoolB)
      await value(field(classes, 'Section Group'), '')
      await classes.getByRole('button', { name: 'Reset filters', exact: true }).click()
      await go('Student Screeners')
      await value(field(screeners, 'School'), '')
      await value(field(screeners, 'Assessment Period'), '2')
      await field(screeners, 'School').selectOption(schoolId)
      await page.getByRole('heading', { name: 'Completion by Period', exact: true }).waitFor()
      await go('Class Assignments')
      await value(field(classes, 'School'), schoolId)
      await page.getByRole('button', { name: 'Open development controls', exact: true }).click()
      await page.locator('.hd-development-rail label').filter({ has: page.getByText('Simulated role', { exact: true }) }).locator('select').selectOption('Data Administrator')
      await value(field(classes, 'School'), '')
      assert.equal(await field(classes, 'Student').count(), 0)
      assert.deepEqual(errors, []); assert.deepEqual(unexpected, [])
      assert.ok(calls.every(call => call.startsWith('GET ') || call === 'POST /api/development/role'))
      console.log(`PASS ${touch ? 'tablet' : 'chromebook'}: shared school/group/course/teacher, retained student/period/plan filters, unsupported group/course/teacher, Settings return, reset, no remount fetches, role isolation; synthetic requests only.`)
    } catch (error) {
      console.error({ errors, unexpected, calls, rails: await context.pages()[0]?.locator('aside').evaluateAll(elements => elements.map(element => [element.id, element.className])), body: (await context.pages()[0]?.locator('body').innerText())?.slice(0, 1800) })
      throw error
    } finally { await context.close() }
  }
} finally { await browser.close() }
