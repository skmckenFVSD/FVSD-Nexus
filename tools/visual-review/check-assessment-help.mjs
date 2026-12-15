import { chromium } from 'playwright'
import assert from 'node:assert/strict'
import { fileURLToPath } from 'node:url'
import { fixture, schoolId } from './fixtures.mjs'

const origin = 'http://127.0.0.1:5173'
const browser = await chromium.launch({ channel: 'msedge', headless: true })
try {
  for (const touch of [false, true]) {
    const context = await browser.newContext({ viewport: { width: 1024, height: 768 }, hasTouch: touch,
      timezoneId: 'America/Edmonton', serviceWorkers: 'block' })
    const unexpected = [], errors = []
    try {
      await context.route('**/*', route => {
        const request = route.request(), url = new URL(request.url())
        if (url.origin !== origin) { unexpected.push(url.origin); return route.abort() }
        if (!url.pathname.startsWith('/api/')) return route.continue()
        const data = request.method() === 'GET' ? fixture(url.pathname, url.search) : undefined
        if (data === undefined) { unexpected.push(`${request.method()} ${url.pathname}`); return route.fulfill({ status: 501, json: {} }) }
        if (url.pathname === '/api/assessments/context') data.role = 'Data Administrator'
        return route.fulfill({ json: data })
      })
      const page = await context.newPage()
      page.setDefaultTimeout(10000)
      if (process.env.NEXUS_HELP_POPOVER_FALLBACK === '1') await page.addInitScript(() => {
        Object.defineProperty(HTMLElement.prototype, 'showPopover', { value: undefined, configurable: true })
      })
      await page.clock.setFixedTime(new Date('2026-12-15T10:00:00-07:00'))
      page.on('pageerror', error => errors.push(error.message))
      await page.goto(origin)
      const rail = page.locator('#class-assignment-filter-rail')
      await rail.getByLabel(/^School/).selectOption(schoolId)
      await rail.getByLabel(/^Section Group/).selectOption('Literacy')
      async function openStudent() {
        await page.getByRole('button', { name: /Example Teacher One/ }).click()
        await page.getByRole('button', { name: /Example Student 01/ }).click()
      }
      await openStudent()
      let history = page.getByRole('region', { name: 'Student Literacy Assessment History', exact: true })
      const help = page.getByRole('region', { name: 'Context help', exact: true })
      const native = page.getByRole('dialog', { name: 'View Student Assessment', exact: true })
      await history.getByRole('button', { name: 'Help with assessment history', exact: true }).click()
      await help.frameLocator('iframe').getByRole('heading', { name: "Read a student's assessment history", exact: true }).waitFor()
      await history.getByRole('button', { name: 'View TOSREC Fall assessment', exact: true }).click()
      await native.getByRole('button', { name: 'Help with this assessment', exact: true }).click()
      await help.frameLocator('iframe').getByRole('heading', { name: 'TOSREC assessment guidance', exact: true }).waitFor()
      assert.equal(await help.evaluate(element => Boolean(element.closest('dialog:modal'))), true)
      assert.equal(await help.getByRole('heading', { name: 'Context help', exact: true }).evaluate(element => getComputedStyle(element).color), 'rgb(255, 255, 255)')
      await help.getByRole('button', { name: 'Close help', exact: true }).hover()
      assert.equal(await help.getByRole('button', { name: 'Close help', exact: true }).evaluate(element => getComputedStyle(element).backgroundColor), 'rgba(255, 255, 255, 0.16)')
      // A browser can hide a popover independently of React's request state.
      // Clicking Help again must restore it even when topic and host are unchanged.
      const popover = await help.evaluate(element => typeof element.hidePopover === 'function' && element.hasAttribute('popover'))
      if (popover) {
        await help.evaluate(element => element.hidePopover())
        await native.getByRole('button', { name: 'Help with this assessment', exact: true }).click()
        await help.waitFor({ state: 'visible' })
      }
      await help.getByRole('button', { name: 'Close help', exact: true }).click()
      await native.getByRole('button', { name: 'Close assessment', exact: true }).focus()
      await page.keyboard.press('F1')
      await help.frameLocator('iframe').getByRole('heading', { name: 'TOSREC assessment guidance', exact: true }).waitFor()
      if (process.env.NEXUS_HELP_STYLE_PROOF === '1') await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/assessment-help-tosrec-${touch ? 'tablet' : 'chromebook'}.png`, import.meta.url)) })
      await native.getByRole('button', { name: 'Edit', exact: true }).click()
      const edit = page.getByRole('dialog', { name: 'Edit Student Assessment', exact: true })
      await edit.getByRole('button', { name: 'Help with this assessment', exact: true }).click()
      await help.frameLocator('iframe').getByRole('heading', { name: 'TOSREC assessment guidance', exact: true }).waitFor()
      await help.getByRole('button', { name: 'Close help', exact: true }).click()
      await edit.getByRole('button', { name: 'Cancel', exact: true }).click()
      await history.getByRole('button', { name: 'Add Assessment', exact: true }).click()
      const add = page.getByRole('dialog', { name: 'Add Student Assessment', exact: true })
      await add.getByLabel('Assessment Type', { exact: true }).selectOption('TOSREC')
      await add.getByRole('button', { name: 'Help with this assessment', exact: true }).click()
      await help.frameLocator('iframe').getByRole('heading', { name: 'TOSREC assessment guidance', exact: true }).waitFor()
      await help.getByRole('button', { name: 'Close help', exact: true }).click()
      await add.getByRole('button', { name: 'Cancel', exact: true }).click()
      await page.getByRole('alertdialog').getByRole('button', { name: 'Discard changes', exact: true }).click()
      for (const [focus, types] of [['Literacy', ['TOSWRF', 'TOWRE', 'CTOPP', 'LeNS', 'ADLOF', 'NLM', 'CELF-P']], ['Numeracy', ['WRAT-5', 'PNSA']]]) {
        if (focus === 'Numeracy') {
          await page.getByRole('button', { name: 'Back to student list', exact: true }).click()
          await rail.getByLabel(/^Section Group/).selectOption('Numeracy')
          await openStudent()
          history = page.getByRole('region', { name: 'Student Numeracy Assessment History', exact: true })
        }
        for (const type of types) {
          await history.getByRole('region', { name: type, exact: true }).getByRole('button', { name: /^View / }).click()
          const dialog = page.getByRole('dialog', { name: `View ${type} Assessment`, exact: true })
          await dialog.getByRole('button', { name: 'Help for this form', exact: true }).click()
          const frame = help.frameLocator('iframe')
          await frame.getByRole('heading', { name: `${type} assessment guidance`, exact: true }).waitFor()
          await frame.getByText(new RegExp(`^Guidance to add: ${type} `)).waitFor()
          if (type === 'PNSA' && process.env.NEXUS_HELP_STYLE_PROOF === '1') await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/assessment-help-placeholder-${touch ? 'tablet' : 'chromebook'}.png`, import.meta.url)) })
          await help.getByRole('button', { name: 'Close help', exact: true }).click()
          assert.equal(await dialog.isVisible(), true)
          await dialog.getByRole('button', { name: 'Close dialog', exact: true }).click()
        }
      }
      assert.deepEqual(errors, []); assert.deepEqual(unexpected, [])
      console.log(`PASS ${touch ? 'tablet' : 'chromebook'}: TOSREC Add/View/Edit, F1, existing help, repeated opening and all nine assessment placeholders; no writes.`)
    } finally { await context.close() }
  }
} finally { await browser.close() }
