import { chromium } from 'playwright'
import assert from 'node:assert/strict'
import { fixture, schoolId } from './fixtures.mjs'

const origin = 'http://127.0.0.1:5173'
const browser = await chromium.launch({ channel: 'msedge', headless: true })
try {
  for (const [role, editCurrent, editOther, deletion] of [
    ['Data Administrator', true, true, true], ['School Administrator', true, false, true],
    ['Teacher', true, false, false], ['Executive', false, false, false],
    ['Student Support', false, false, false], ['Specialist Support', false, false, false],
  ]) {
    const context = await browser.newContext({ viewport: { width: 1024, height: 768 }, timezoneId: 'America/Edmonton', serviceWorkers: 'block' })
    const unexpected = [], errors = []
    try {
      await context.route('**/*', route => {
        const request = route.request(), url = new URL(request.url())
        if (url.origin !== origin) { unexpected.push(url.origin); return route.abort() }
        if (!url.pathname.startsWith('/api/')) return route.continue()
        const data = request.method() === 'GET' ? fixture(url.pathname, url.search) : undefined
        if (data === undefined) { unexpected.push(`${request.method()} ${url.pathname}`); return route.fulfill({ status: 501, json: {} }) }
        if (url.pathname === '/api/assessments/context') data.role = role
        if (url.pathname === '/api/me') data.activeDevelopmentRole = role
        return route.fulfill({ json: data })
      })
      const page = await context.newPage()
      page.setDefaultTimeout(15000)
      await page.clock.setFixedTime(new Date('2026-12-15T10:00:00-07:00'))
      page.on('pageerror', error => errors.push(error.message))
      await page.goto(origin)
      const rail = page.locator('#class-assignment-filter-rail')
      await rail.getByLabel(/^School/).selectOption(schoolId)
      await rail.getByLabel(/^Section Group/).selectOption('Literacy')
      await page.getByRole('button', { name: /Example Teacher One/ }).click()
      await page.getByRole('button', { name: /Example Student 01/ }).click()
      const history = page.getByRole('region', { name: 'Student Literacy Assessment History', exact: true })
      const view = page.getByRole('dialog', { name: 'View Student Assessment', exact: true })
      async function checkActions(period, edit, remove) {
        await history.getByRole('button', { name: `View TOSREC ${period} assessment`, exact: true }).click()
        await view.waitFor()
        assert.equal(await view.getByRole('button', { name: 'Edit', exact: true }).count(), edit ? 1 : 0, `${role}: ${period} Edit`)
        assert.equal(await view.getByRole('button', { name: 'Delete Assessment', exact: true }).count(), remove ? 1 : 0, `${role}: ${period} Delete`)
      }
      await checkActions('Fall', editCurrent, deletion)
      if (editCurrent) {
        await view.getByRole('button', { name: 'Edit', exact: true }).click()
        const edit = page.getByRole('dialog', { name: 'Edit Student Assessment', exact: true })
        await edit.getByLabel(/^Assessment Date/).fill('2027-03-31')
        await edit.getByRole('combobox', { name: 'Period', exact: true }).selectOption('2')
        await edit.getByRole('combobox', { name: 'Exempt', exact: true }).selectOption('yes')
        await edit.getByRole('textbox', { name: 'Exempt Reason', exact: true }).fill('Synthetic governance review')
        assert.equal(await edit.getByRole('button', { name: 'Save Assessment', exact: true }).isEnabled(), editOther, 'Changing the date cannot bypass the period rule; March 31 is Winter')
        if (!editOther) await edit.getByText('Assessment Date must remain within the current period.', { exact: true }).waitFor()
        await edit.getByLabel(/^Assessment Date/).fill('2025-10-15')
        await edit.getByText('Assessment Date must be within the current school year.', { exact: true }).waitFor()
        assert.equal(await edit.getByRole('button', { name: 'Save Assessment', exact: true }).isEnabled(), false)
        await edit.getByRole('button', { name: 'Cancel', exact: true }).click()
        await page.getByRole('alertdialog').getByRole('button', { name: 'Discard changes', exact: true }).click()
      } else await view.getByRole('button', { name: 'Close assessment', exact: true }).click()
      await checkActions('Winter', editOther, deletion)
      await view.getByRole('button', { name: 'Close assessment', exact: true }).click()
      await history.getByRole('button', { name: 'Previous Years', exact: true }).click()
      await checkActions('Fall', false, false)
      await view.getByRole('button', { name: 'Close assessment', exact: true }).click()
      assert.deepEqual(errors, []); assert.deepEqual(unexpected, [])
      console.log(`PASS ${role}: current/other-period and previous-year actions, date-boundary protection; no writes.`)
    } finally { await context.close() }
  }
} finally { await browser.close() }
