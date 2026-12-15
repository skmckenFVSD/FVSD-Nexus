import { chromium } from 'playwright'
import assert from 'node:assert/strict'
import { fileURLToPath } from 'node:url'
import { fixture, schoolId } from './fixtures.mjs'

const origin = 'http://127.0.0.1:5173'
const browser = await chromium.launch({ channel: 'msedge', headless: true, ignoreDefaultArgs: ['--hide-scrollbars'] })
try {
  for (const profile of [{ name: 'desktop', width: 1600, height: 1000, touch: false },
    { name: 'chromebook', width: 1024, height: 768, touch: false }, { name: 'shallow-chromebook', width: 1024, height: 640, touch: false },
    { name: 'tablet', width: 1024, height: 768, touch: true }]) {
    const context = await browser.newContext({ viewport: { width: profile.width, height: profile.height },
      screen: { width: profile.width, height: profile.height }, hasTouch: profile.touch, reducedMotion: 'reduce', timezoneId: 'America/Edmonton', serviceWorkers: 'block' })
    const unexpected = [], errors = []
    try {
      await context.route('**/*', route => {
        const request = route.request(), url = new URL(request.url())
        if (url.origin !== origin) { unexpected.push(url.origin); return route.abort() }
        if (!url.pathname.startsWith('/api/')) return route.continue()
        const data = request.method() === 'GET' ? fixture(url.pathname, url.search) : undefined
        if (url.pathname === '/api/assessments/context' && data) data.role = 'Data Administrator'
        if (data === undefined) { unexpected.push(`${request.method()} ${url.pathname}`); return route.fulfill({ status: 501, json: {} }) }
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
      await history.getByRole('button', { name: 'View TOSREC Fall assessment', exact: true }).click()
      const view = page.getByRole('dialog', { name: 'View Student Assessment', exact: true })
      await view.getByRole('region', { name: 'Assessment Scoring', exact: true }).getByText('Average', { exact: true }).waitFor()
      async function checkShell(dialog) {
        const bounds = await dialog.boundingBox()
        assert.ok(bounds.x >= 15 && bounds.y >= 15 && bounds.x + bounds.width <= profile.width - 15 && bounds.y + bounds.height <= profile.height - 15, 'Modal stays inside the viewport gutters')
        const style = await dialog.evaluate(element => {
          const css = getComputedStyle(element)
          return { border: css.borderTopWidth, radius: parseFloat(css.borderRadius), shadow: css.boxShadow,
            header: getComputedStyle(element.querySelector('.ui-dialog__header')).backgroundImage,
            footer: getComputedStyle(element.querySelector('.ui-dialog__footer')).backgroundImage,
            title: getComputedStyle(element.querySelector('.ui-dialog__header h2')).fontSize,
            note: getComputedStyle(element.querySelector('.ui-dialog__footer > span')).fontSize,
            backdrop: getComputedStyle(element, '::backdrop').backdropFilter }
        })
        assert.equal(style.border, '0px'); assert.ok(style.radius <= 5); assert.notEqual(style.shadow, 'none')
        assert.match(style.header, /linear-gradient/); assert.equal(style.footer, style.header)
        assert.equal(style.title, '20px'); assert.equal(style.note, '12px'); assert.equal(style.backdrop, 'none')
        for (const control of await dialog.locator('.ui-field input,.ui-field select,.ui-field textarea,.ui-dialog__footer .ui-button').all()) {
          const metrics = await control.evaluate(element => ({ font: parseFloat(getComputedStyle(element).fontSize), height: element.getBoundingClientRect().height }))
          assert.equal(metrics.font, profile.touch ? 16 : 14)
          assert.ok(metrics.height >= (profile.touch ? 44 : 36))
        }
        const body = dialog.locator('.ui-dialog__body')
        for (const panel of await body.locator(':scope > .ui-panel').all()) {
          assert.equal(await panel.evaluate(element => element.scrollHeight <= element.clientHeight + 1), true, 'Cards retain their full content height inside the scrolling body')
        }
        const footer = dialog.locator('.ui-dialog__footer')
        const before = await footer.boundingBox()
        await body.evaluate(element => { element.scrollTop = element.scrollHeight })
        const after = await footer.boundingBox()
        assert.equal(after.y, before.y, 'Footer stays fixed while the body scrolls')
        assert.equal(await body.evaluate(element => element.scrollWidth <= element.clientWidth + 1), true, 'The modal body does not overflow horizontally')
        await body.evaluate(element => { element.scrollTop = 0 })
      }
      await checkShell(view)
      assert.equal(await view.getByRole('combobox', { name: 'Total Correct', exact: true }).inputValue(), '23')
      assert.equal(await view.getByRole('combobox', { name: 'Total Error', exact: true }).inputValue(), '3')
      assert.equal(await view.getByLabel(/^Assessment Date/).isDisabled(), true)
      assert.equal(await view.locator('.assessment-result-field strong').evaluate(element => getComputedStyle(element).backgroundColor), 'rgb(146, 208, 80)')
      if (process.env.NEXUS_ASSESSMENT_STYLE_PROOF === '1') await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/assessment-modal-view-${profile.name}.png`, import.meta.url)) })
      // Load the Program Plan stylesheet last to catch its former global overrides.
      await page.evaluate(async () => {
        document.querySelector('.assessment-entry-dialog').classList.add('ipp-screener-assessment-dialog')
        await new Promise((resolve, reject) => { const link = document.createElement('link'); link.rel = 'stylesheet'; link.href = '/src/StudentPlanScreeners.css'; link.onload = resolve; link.onerror = reject; document.head.append(link) })
      })
      await checkShell(view)
      await view.getByRole('button', { name: 'Help with this assessment', exact: true }).click()
      const help = page.getByRole('region', { name: 'Context help', exact: true })
      await help.frameLocator('iframe').getByRole('heading', { name: 'TOSREC assessment guidance', exact: true }).waitFor()
      await help.getByRole('button', { name: 'Close help', exact: true }).click()
      assert.equal(await view.isVisible(), true)
      await view.getByRole('button', { name: 'Delete Assessment', exact: true }).click()
      const deletion = page.getByRole('alertdialog', { name: 'Confirm Deletion of Record', exact: true })
      await deletion.getByRole('button', { name: 'Cancel', exact: true }).click()
      await deletion.waitFor({ state: 'detached' })
      await view.getByRole('button', { name: 'Edit', exact: true }).click()
      const edit = page.getByRole('dialog', { name: 'Edit Student Assessment', exact: true })
      await edit.getByRole('combobox', { name: 'Total Error', exact: true }).selectOption('0')
      assert.equal(await edit.locator('.assessment-readonly-field').filter({ hasText: 'Raw Score' }).locator('strong').innerText(), '23')
      assert.equal(await edit.getByRole('button', { name: 'Save Assessment', exact: true }).isEnabled(), true)
      await edit.getByRole('button', { name: 'Cancel', exact: true }).click()
      const discard = page.getByRole('alertdialog', { name: 'Discard unsaved changes?', exact: true })
      await discard.getByRole('button', { name: 'Keep editing', exact: true }).focus()
      await page.keyboard.press('Shift+Tab')
      assert.equal(await discard.getByRole('button', { name: 'Discard changes', exact: true }).evaluate(element => element === document.activeElement), true)
      await discard.getByRole('button', { name: 'Keep editing', exact: true }).click()
      assert.equal(await edit.getByRole('combobox', { name: 'Total Error', exact: true }).inputValue(), '0')
      await edit.getByRole('button', { name: 'Cancel', exact: true }).click()
      await discard.getByRole('button', { name: 'Discard changes', exact: true }).click()
      await edit.waitFor({ state: 'detached' })
      await history.getByRole('button', { name: 'View TOSREC Winter assessment', exact: true }).click()
      await view.getByRole('textbox', { name: 'Exempt Reason', exact: true }).waitFor()
      assert.equal(await view.getByRole('region', { name: 'Assessment Scoring', exact: true }).count(), 0)
      assert.equal(await view.getByRole('textbox', { name: 'Exempt Reason', exact: true }).isDisabled(), true)
      await view.getByRole('button', { name: 'Close assessment', exact: true }).click()
      await history.getByRole('button', { name: 'Add Assessment', exact: true }).click()
      const add = page.getByRole('dialog', { name: 'Add Student Assessment', exact: true })
      await add.getByLabel('Assessment Type', { exact: true }).selectOption('TOSREC')
      await add.getByLabel(/^Assessment Date/).fill('2026-12-15')
      await add.getByRole('combobox', { name: 'Period', exact: true }).selectOption('1')
      await add.getByRole('combobox', { name: 'Exempt', exact: true }).selectOption('no')
      await add.getByRole('combobox', { name: 'Total Correct', exact: true }).selectOption('23')
      await add.getByRole('combobox', { name: 'Total Error', exact: true }).selectOption('3')
      assert.equal(await add.getByRole('button', { name: 'Save Assessment', exact: true }).isEnabled(), true)
      await checkShell(add)
      if (process.env.NEXUS_ASSESSMENT_STYLE_PROOF === '1') await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/assessment-modal-add-${profile.name}.png`, import.meta.url)) })
      if (process.env.NEXUS_ASSESSMENT_STYLE_PROOF === '1') {
        await add.locator('.ui-dialog__body').evaluate(element => { element.scrollTop = element.scrollHeight })
        await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/assessment-modal-add-scrolled-${profile.name}.png`, import.meta.url)) })
      }
      await add.getByRole('button', { name: 'Cancel', exact: true }).click()
      await discard.getByRole('button', { name: 'Discard changes', exact: true }).click()
      assert.deepEqual(errors, []); assert.deepEqual(unexpected, [])
      console.log(`PASS ${profile.name}: shared modal shell/type scale, fixed footer and scrolling body, Program Plan reuse, native help, view/edit/add, scoring, exemption, discard and delete-cancel; no writes.`)
    } finally { await context.close() }
  }
} finally { await browser.close() }
