import { chromium } from 'playwright'
import assert from 'node:assert/strict'
import { fileURLToPath } from 'node:url'
import { fixture, schoolId, sectionId } from './fixtures.mjs'
import { screenerReportPdfFixture } from './screener-report-pdf-fixture.mjs'

const origin = 'http://127.0.0.1:5173'
const browser = await chromium.launch({ channel: 'msedge', headless: true, ignoreDefaultArgs: ['--hide-scrollbars'] })
try {
  for (const profile of [{ name: 'desktop', width: 1600, height: 1000 }, { name: 'chromebook', width: 1024, height: 640 },
    { name: 'tablet', width: 1024, height: 768, touch: true }, { name: 'teacher', width: 1024, height: 768, touch: true, teacher: true }]) {
    const context = await browser.newContext({ viewport: { width: profile.width, height: profile.height }, hasTouch: Boolean(profile.touch), serviceWorkers: 'block' })
    const unexpected = [], errors = [], queries = [], pdfQueries = [], completionQueries = []
    let denyResults = false, ambiguous = false
    try {
      await context.route('**/*', route => {
        const request = route.request(), url = new URL(request.url())
        if (url.origin !== origin) { unexpected.push(url.origin); return route.abort() }
        if (!url.pathname.startsWith('/api/')) return route.continue()
        if (url.pathname === '/api/class-assignments/completions/options') return route.fulfill({ json: { assessments:
          ['TOSREC', 'TOWRE', 'LeNS', 'PNSA'].map(value => ({ value, label: value, curriculum: value === 'PNSA' ? 'Numeracy' : 'Literacy' })) } })
        if (request.method() === 'POST' && url.pathname === '/api/class-assignments/completions/results') {
          const body = request.postDataJSON(); completionQueries.push(body)
          return route.fulfill({ json: { schoolYear: body.schoolYear, teacherSectionId: body.teacherSectionId, studentCount: 24,
            periodCount: body.periods.length, assessments: ['TOSREC', 'TOWRE', 'LeNS', 'PNSA'], resultToken: 'synthetic-completions-snapshot' } })
        }
        if (request.method() === 'POST' && url.pathname === '/api/class-assignments/completions/pdf') {
          assert.deepEqual(request.postDataJSON(), { resultToken: 'synthetic-completions-snapshot' })
          return route.fulfill({ contentType: 'application/pdf', body: screenerReportPdfFixture() })
        }
        if (request.method() === 'POST' && url.pathname === '/api/class-assignments/report-card/results') {
          const body = request.postDataJSON(); queries.push(body)
          if (denyResults) return route.fulfill({ status: 403, json: { title: 'Synthetic report access denied.' } })
          const empty = body.periods.length === 1 && body.periods[0] === 3
          return route.fulfill({ json: { schoolYear: body.schoolYear, teacherSectionId: body.teacherSectionId, resultToken: 'synthetic-report-snapshot', unavailableTypes: [], students: empty ? [] : [
            { id: 'example-student-1', name: 'Example Student 01', grade: 'Grade 5', gradeValue: 5, resultCount: 3 },
            { id: 'example-student-2', name: 'Example Student 02', grade: 'Grade 2', gradeValue: 2, resultCount: 2 },
            { id: 'example-student-3', name: 'Example Student 03', grade: 'Grade 5', gradeValue: 5, resultCount: 1 },
          ] } })
        }
        if (request.method() === 'POST' && url.pathname === '/api/class-assignments/report-card/pdf') {
          const body = request.postDataJSON(); pdfQueries.push(body)
          assert.equal(body.resultToken, 'synthetic-report-snapshot')
          assert.ok(body.studentIds.every(id => ['example-student-1', 'example-student-2', 'example-student-3'].includes(id)))
          return route.fulfill({ contentType: 'application/pdf', body: screenerReportPdfFixture() })
        }
        if (request.method() !== 'GET') { unexpected.push(request.method() + url.pathname); return route.abort() }
        let data = fixture(url.pathname, url.search)
        if (ambiguous && url.pathname === '/api/assessments/teacher-sections') data = [...data, { ...data[0], id: 'ambiguous-section', sectionNumber: '02' }]
        if (profile.teacher) {
          if (url.pathname === '/api/me') data = { ...data, activeDevelopmentRole: 'Teacher' }
          if (url.pathname === '/api/dataverse/access-context') data = { ...data, storedRole: 'Teacher', effectiveRole: 'Teacher' }
          if (url.pathname === '/api/assessments/context') data = { ...data, role: 'Teacher', defaultSchoolId: schoolId, schoolSelectionEnabled: false, teacherLockedToSignedInUser: true }
          if (url.pathname === '/api/assessments/teacher-sections') data = data.filter(row => row.teacherId === 'teacher-01')
        }
        if (data === undefined) { unexpected.push(url.pathname); return route.fulfill({ status: 501, json: {} }) }
        return route.fulfill({ json: data })
      })
      const page = await context.newPage(); page.setDefaultTimeout(15000)
      page.on('pageerror', error => errors.push(error.message))
      await page.goto(origin)
      const trigger = page.getByRole('button', { name: 'Reporting', exact: true })
      const dialog = page.getByRole('dialog', { name: 'Reporting', exact: true })
      const rail = page.locator('#class-assignment-filter-rail')
      const railField = label => rail.locator('label').filter({ has: page.getByText(label, { exact: true }) }).locator('select')
      const multiple = label => dialog.getByRole('group', { name: label, exact: true })
      const run = dialog.getByRole('button', { name: 'Get Results', exact: true })
      await trigger.click()
      await dialog.locator('.screener-report-filters input[type="checkbox"]').first().waitFor({ state: 'attached' })
      for (const label of ['School Year', 'Teacher Section', 'Student']) assert.equal(await dialog.getByLabel(label, { exact: true }).count(), 0)
      assert.equal(await multiple('Grade').count(), 0)
      assert.equal(await dialog.getByLabel('Course Name', { exact: true }).count(), 0)
      assert.equal(await run.isDisabled(), true)
      for (const label of ['Period', 'Assessment Group', 'Assessment Type']) {
        const control = multiple(label), summary = control.locator('summary')
        assert.equal(await control.evaluate(element => element.disabled), true)
        assert.equal(await summary.getAttribute('aria-disabled'), 'true')
        assert.equal(await summary.getAttribute('tabindex'), '-1')
        await summary.dispatchEvent('click')
        assert.equal(await control.locator('details').evaluate(element => element.open), false)
        assert.equal(await summary.evaluate(element => getComputedStyle(element).backgroundColor), await dialog.getByLabel('Teacher', { exact: true }).evaluate(element => getComputedStyle(element).backgroundColor))
      }
      assert.equal(queries.length, 0)
      await page.keyboard.press('Escape'); assert.equal(await trigger.evaluate(element => element === document.activeElement), true)
      if (!profile.teacher) await railField('School').selectOption(schoolId)
      await railField('Section Group').selectOption('Literacy')
      await page.getByRole('button', { name: /Example Teacher One/ }).click()
      await page.getByRole('button', { name: /Example Student 01/ }).click()
      await trigger.click()
      await dialog.getByLabel('Teacher', { exact: true }).locator('option[value="teacher-01"]').waitFor({ state: 'attached' })
      assert.equal(await dialog.getByLabel('Course Name', { exact: true }).inputValue(), 'ELA5')
      assert.deepEqual(await dialog.locator('form > .ui-field > label').allTextContents(), ['Report Type', 'School', 'Section Group', 'Course Name', 'Teacher'])
      assert.deepEqual(await dialog.locator('.screener-report-filters legend').allTextContents(), ['Period', 'Assessment Group', 'Assessment Type'])
      assert.equal(await dialog.getByLabel('Teacher', { exact: true }).isDisabled(), Boolean(profile.teacher))
      await multiple('Assessment Type').locator('summary').click()
      assert.equal(await multiple('Assessment Type').getByRole('checkbox', { name: 'CTOPP · Phonological Awareness (PA)', exact: true }).isChecked(), true)
      assert.equal(await multiple('Assessment Type').getByRole('checkbox', { name: 'CTOPP · CTOPP', exact: true }).isChecked(), false)
      await multiple('Assessment Type').locator('summary').click()
      for (const label of ['Period', 'Assessment Group', 'Assessment Type']) {
        const control = multiple(label); assert.equal(await control.evaluate(element => element.disabled), false)
        await control.locator('summary').click()
        await control.getByRole('button', { name: 'Clear', exact: true }).click()
        assert.equal(await control.getByRole('checkbox', { checked: true }).count(), 0)
        await control.getByRole('button', { name: 'All', exact: true }).click()
        await control.locator('summary').click()
      }
      if (!profile.teacher) {
        await dialog.getByLabel('Teacher', { exact: true }).selectOption('')
        for (const label of ['Period', 'Assessment Group', 'Assessment Type']) assert.equal(await multiple(label).evaluate(element => element.disabled), true)
        await dialog.getByLabel('Teacher', { exact: true }).selectOption('teacher-01')
      }
      await run.click()
      await dialog.getByLabel('Student', { exact: true }).waitFor()
      await dialog.locator('iframe[title="Student report card PDF preview"]').waitFor()
      assert.equal(queries.length, 1)
      assert.equal(queries[0].teacherSectionId, sectionId); assert.equal(queries[0].schoolYear, '2026 / 2027')
      assert.equal(queries[0].grades, null); assert.equal(queries[0].studentId, null)
      await multiple('Grade').locator('summary').click()
      assert.deepEqual(await multiple('Grade').getByRole('checkbox').evaluateAll(elements => elements.map(element => element.closest('label').textContent)), ['Grade 2', 'Grade 5'])
      await multiple('Grade').getByRole('button', { name: 'Clear', exact: true }).click()
      await multiple('Grade').getByRole('checkbox', { name: 'Grade 2', exact: true }).check()
      await multiple('Grade').locator('summary').click()
      assert.equal(await dialog.getByLabel('Student', { exact: true }).locator('option').count(), 2)
      await dialog.getByLabel('Student', { exact: true }).selectOption('example-student-2')
      await dialog.getByText('1 student · 2 results', { exact: true }).waitFor()
      await dialog.locator('iframe[title="Student report card PDF preview"]').waitFor()
      assert.ok(pdfQueries.length >= 2)
      assert.deepEqual(pdfQueries.at(-1).studentIds, ['example-student-2'])
      const [download] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download PDF', exact: true }).click()])
      assert.equal(download.suggestedFilename(), 'report-card-2026-2027.pdf')
      assert.equal(await download.failure(), null)
      assert.equal(queries.length, 1, 'Post-query Grade and Student filters reuse loaded results')
      const preview = await dialog.locator('.class-reporting-preview').boundingBox(), options = await dialog.locator('.class-reporting-options').boundingBox()
      assert.ok(preview.x + preview.width <= options.x && Math.abs(preview.y - options.y) < 1)
      if (process.env.NEXUS_REPORTING_PROOF === '1') await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/class-reporting-${profile.name}-results.png`, import.meta.url)) })
      await multiple('Period').locator('summary').click()
      await multiple('Period').getByRole('button', { name: 'Clear', exact: true }).click()
      await multiple('Period').getByRole('checkbox', { name: 'Spring', exact: true }).check()
      await multiple('Period').locator('summary').click()
      assert.equal(await dialog.getByLabel('Student', { exact: true }).count(), 0)
      assert.equal(queries.length, 1)
      await run.click(); await dialog.getByText('0 students · 0 results', { exact: true }).waitFor()
      assert.equal(await dialog.getByLabel('Student', { exact: true }).isDisabled(), true)
      denyResults = true
      await run.click(); await dialog.getByText('Synthetic report access denied.', { exact: true }).waitFor()
      assert.equal(await multiple('Grade').count(), 0)
      denyResults = false
      for (const group of ['Foundations', 'Homeroom', 'Numeracy']) {
        await dialog.getByLabel('Section Group', { exact: true }).selectOption(group)
        assert.equal(await dialog.getByLabel('Course Name', { exact: true }).count(), group === 'Numeracy' ? 1 : 0)
      }
      ambiguous = true
      await dialog.getByLabel('Section Group', { exact: true }).selectOption('Homeroom')
      await dialog.getByLabel('Teacher', { exact: true }).locator('option[value="teacher-01"]').waitFor({ state: 'attached' })
      if (!profile.teacher) await dialog.getByLabel('Teacher', { exact: true }).selectOption('teacher-01')
      await dialog.getByText('Open a teacher section in Class Assignments to set a single section for this report.', { exact: true }).waitFor()
      assert.equal(await run.isDisabled(), true, 'An ambiguous hidden section cannot widen the report query')
      ambiguous = false
      await dialog.getByRole('button', { name: 'Close', exact: true }).click()
      assert.equal(await railField('Section Group').inputValue(), 'Literacy')
      assert.equal(await railField('Student').inputValue(), 'example-student-1')
      await trigger.click(); assert.equal(await dialog.getByLabel('Student', { exact: true }).count(), 0)
      await dialog.getByRole('button', { name: 'Help for this form', exact: true }).click()
      const help = page.locator('#nexus-context-help-panel'); await help.waitFor()
      assert.ok((await help.locator('iframe').getAttribute('src')).includes('#class-assignment-reporting'))
      await help.getByRole('button', { name: 'Close help', exact: true }).click()
      await dialog.getByLabel('Report Type', { exact: true }).selectOption('completions')
      await multiple('Assessment').locator('input[type="checkbox"]').first().waitFor({ state: 'attached' })
      assert.deepEqual(await dialog.locator('.screener-report-filters legend').allTextContents(), ['Period', 'Assessment'])
      assert.equal(await dialog.getByLabel('Student', { exact: true }).count(), 0); assert.equal(await multiple('Grade').count(), 0)
      await multiple('Period').locator('summary').click()
      await multiple('Period').getByRole('button', { name: 'All', exact: true }).click()
      await multiple('Period').locator('summary').click()
      await run.click()
      await dialog.locator('iframe[title="Assessment completions PDF preview"]').waitFor()
      assert.equal(completionQueries.length, 1)
      assert.deepEqual(completionQueries[0].periods, [1, 2, 3]); assert.equal(completionQueries[0].assessments, null)
      assert.equal(completionQueries[0].teacherSectionId, sectionId)
      for (const key of ['grades', 'studentId', 'studentIds', 'assessmentTypeIds']) assert.equal(key in completionQueries[0], false)
      assert.equal(await dialog.getByLabel('Student', { exact: true }).count(), 0); assert.equal(await multiple('Grade').count(), 0)
      const [completionDownload] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download PDF', exact: true }).click()])
      assert.equal(completionDownload.suggestedFilename(), 'completions-2026-2027.pdf')
      await multiple('Assessment').locator('summary').click()
      await multiple('Assessment').getByRole('button', { name: 'Clear', exact: true }).click()
      assert.equal(await run.isDisabled(), true)
      await multiple('Assessment').getByRole('checkbox', { name: 'PNSA', exact: true }).check()
      await multiple('Assessment').locator('summary').click()
      await run.click(); await dialog.locator('iframe[title="Assessment completions PDF preview"]').waitFor()
      assert.deepEqual(completionQueries.at(-1).assessments, ['PNSA'])
      await dialog.getByRole('button', { name: 'Close Reporting', exact: true }).click()
      assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true)
      assert.deepEqual(errors, []); assert.deepEqual(unexpected, [])
      console.log(`PASS ${profile.name}: requested filter order, hidden year/section, conditional course, explicit Get Results, matched Grade/Student refinement without extra queries, invalidation, denial, role locks and two-panel fit; synthetic data only.`)
    } finally { await context.close() }
  }
} finally { await browser.close() }
