import { chromium } from 'playwright'
import assert from 'node:assert/strict'
import { fileURLToPath } from 'node:url'
import { fixture, schoolId } from './fixtures.mjs'

const origin = 'http://127.0.0.1:5173'
const browser = await chromium.launch({ channel: 'msedge', headless: true, ignoreDefaultArgs: ['--hide-scrollbars'] })
try {
  for (const profile of [{ name: 'desktop', width: 1600, height: 1000, touch: false },
    { name: 'chromebook', width: 1024, height: 768, touch: false }, { name: 'tablet', width: 1024, height: 768, touch: true }]) {
    const context = await browser.newContext({ viewport: { width: profile.width, height: profile.height }, hasTouch: profile.touch,
      screen: { width: profile.width, height: profile.height }, reducedMotion: 'reduce', timezoneId: 'America/Edmonton', serviceWorkers: 'block' })
    const unexpected = [], errors = []
    try {
      await context.route('**/*', route => {
        const request = route.request(), url = new URL(request.url())
        if (url.origin !== origin) { unexpected.push(url.origin); return route.abort() }
        if (!url.pathname.startsWith('/api/')) return route.continue()
        const data = request.method() === 'GET' ? fixture(url.pathname, url.search) : undefined
        if (data === undefined) { unexpected.push(`${request.method()} ${url.pathname}`); return route.fulfill({ status: 501, json: {} }) }
        return route.fulfill({ json: data })
      })
      const page = await context.newPage()
      page.on('pageerror', error => errors.push(error.message))
      await page.goto(origin)
      const rail = page.locator('#class-assignment-filter-rail')
      const contextHelp = page.getByRole('region', { name: 'Context help', exact: true })
      await page.getByRole('button', { name: 'Help with teacher sections', exact: true }).click()
      await contextHelp.frameLocator('iframe').getByRole('heading', { name: 'Find your class', exact: true }).waitFor()
      await contextHelp.getByRole('button', { name: 'Close help', exact: true }).click()
      await rail.getByLabel(/^School/).selectOption(schoolId)
      await rail.getByLabel(/^Section Group/).selectOption('Literacy')
      await page.getByRole('button', { name: /Example Teacher One/ }).click()
      await page.getByRole('button', { name: 'Help with assigned students', exact: true }).click()
      await contextHelp.frameLocator('iframe').getByRole('heading', { name: 'Open a student', exact: true }).waitFor()
      await contextHelp.getByRole('button', { name: 'Close help', exact: true }).click()
      assert.equal(await page.locator('.hd-class-sections__count').evaluate(element => getComputedStyle(element).textTransform), 'none')
      const headerFits = await page.locator('.hd-class-sections__heading').evaluate(element => {
        const header = element.getBoundingClientRect(), actions = element.querySelector('.hd-class-sections__heading-actions').getBoundingClientRect()
        return actions.left >= header.left && actions.right <= header.right && actions.bottom <= header.bottom
      })
      assert.equal(headerFits, true, 'Student count and Help stay within the section header')
      await page.getByRole('button', { name: /Example Student 01/ }).click()
      const history = page.getByRole('region', { name: 'Student Literacy Assessment History', exact: true })
      const tosrec = history.getByRole('region', { name: 'TOSREC', exact: true })
      await tosrec.getByText('2 records', { exact: true }).waitFor()
      assert.equal(await tosrec.locator('.assessment-history-record').count(), 2)
      assert.deepEqual(await history.locator('.assessment-history-group h3').allTextContents(), ['TOSREC', 'TOSWRF', 'TOWRE', 'CTOPP', 'LeNS', 'ADLOF', 'NLM', 'CELF-P'])
      assert.equal(await history.getByRole('button', { name: 'Current Year', exact: true }).getAttribute('aria-pressed'), 'true')
      assert.equal(await tosrec.getByText('95', { exact: true }).count(), 1)
      const term = tosrec.locator('.assessment-history-term strong').filter({ hasText: 'Average' })
      assert.equal(await term.evaluate(element => getComputedStyle(element).backgroundColor), 'rgb(146, 208, 80)', 'Governed result colour is preserved')
      assert.equal(await history.getByText('Exempt', { exact: true }).count(), 2)
      await history.getByRole('region', { name: 'CTOPP', exact: true }).getByText('Composite score', { exact: true }).waitFor()
      await history.getByRole('region', { name: 'LeNS', exact: true }).getByText('Total performance', { exact: true }).waitFor()
      await history.getByRole('region', { name: 'ADLOF', exact: true }).getByText('Oct', { exact: true }).waitFor()
      await history.getByRole('region', { name: 'NLM', exact: true }).getByText('A', { exact: true }).waitFor()
      for (const button of [history.getByRole('button', { name: 'Add Assessment', exact: true }),
        history.getByRole('button', { name: 'Previous Years', exact: true }), history.getByRole('button', { name: 'View TOSREC Fall assessment', exact: true })]) {
        const style = await button.evaluate(element => { const css = getComputedStyle(element); return { height: element.getBoundingClientRect().height,
          font: parseFloat(css.fontSize), radius: parseFloat(css.borderRadius) } })
        assert.ok(style.height >= (profile.touch ? 44 : 36) && style.font >= 13 && style.radius <= 5)
      }
      const geometry = await history.evaluate(element => { const box = element.getBoundingClientRect(); return { width: box.width,
        content: element.scrollWidth, left: box.left, right: box.right, header: getComputedStyle(element.querySelector('header')).backgroundImage } })
      assert.ok(geometry.content <= geometry.width + 1 && geometry.left >= 0 && geometry.right <= profile.width)
      assert.match(geometry.header, /linear-gradient/)
      const back = page.getByRole('button', { name: 'Back to student list', exact: true })
      const backFits = await back.evaluate(element => {
        const button = element.getBoundingClientRect(), context = element.closest('.hd-selected-course').getBoundingClientRect()
        return button.left >= context.left && button.right <= context.right
      })
      assert.equal(backFits, true, 'Student context and Back action stay inside the card')
      assert.equal(await history.locator('.assessment-history-record > div > span').first().evaluate(element => getComputedStyle(element).textTransform), 'none')
      if (process.env.NEXUS_ASSESSMENT_STYLE_PROOF === '1') await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/assessment-history-${profile.name}.png`, import.meta.url)) })
      if (process.env.NEXUS_ASSESSMENT_STYLE_PROOF === '1') {
        await history.getByRole('region', { name: 'ADLOF', exact: true }).scrollIntoViewIfNeeded()
        await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/assessment-history-variants-${profile.name}.png`, import.meta.url)) })
      }
      await history.getByRole('button', { name: 'Previous Years', exact: true }).click()
      await history.getByText('1 record', { exact: true }).waitFor()
      assert.equal(await history.locator('.assessment-history-record').count(), 1)
      assert.equal(await history.getByText('2025 / 2026', { exact: true }).count(), 1)
      await history.getByRole('button', { name: 'View TOSREC Fall assessment', exact: true }).click()
      const view = page.getByRole('dialog', { name: 'View Student Assessment', exact: true })
      await view.waitFor()
      await view.getByRole('button', { name: 'Close assessment', exact: true }).click()
      await history.getByRole('button', { name: 'Current Year', exact: true }).click()
      await history.getByRole('button', { name: 'View NLM A assessment', exact: true }).click()
      const nlm = page.getByRole('dialog', { name: 'View NLM Assessment', exact: true })
      await nlm.getByText('A', { exact: true }).waitFor()
      await nlm.getByRole('button', { name: 'Close dialog', exact: true }).click()
      await history.getByRole('button', { name: 'Add Assessment', exact: true }).click()
      const add = page.getByRole('dialog', { name: 'Add Student Assessment', exact: true })
      await add.waitFor()
      await add.getByRole('button', { name: 'Close assessment', exact: true }).click()
      await history.getByRole('button', { name: 'Help with assessment history', exact: true }).click()
      const help = page.getByRole('region', { name: 'Context help', exact: true })
      await help.frameLocator('iframe').getByRole('heading', { name: "Read a student's assessment history", exact: true }).waitFor()
      await help.getByRole('button', { name: 'Close help', exact: true }).click()
      await back.click()
      await history.waitFor({ state: 'detached' })
      await page.getByRole('button', { name: /Example Student 01/ }).waitFor()
      for (const [focus, expected] of [['Numeracy', ['WRAT-5', 'PNSA']], ['Foundations', ['TOSREC', 'TOSWRF', 'TOWRE', 'LeNS', 'WRAT-5', 'PNSA']]]) {
        await rail.getByLabel(/^Section Group/).selectOption(focus)
        await page.getByRole('button', { name: /Example Teacher One/ }).click()
        await page.getByRole('button', { name: /Example Student 01/ }).click()
        assert.equal(await rail.getByLabel(/^Section Group/).inputValue(), focus, 'Choosing a class preserves the selected section group instead of replacing it with its curriculum label')
        const focusedHistory = page.getByRole('region', { name: `Student ${focus} Assessment History`, exact: true })
        await focusedHistory.getByRole('region', { name: 'PNSA', exact: true }).waitFor()
        assert.deepEqual(await focusedHistory.locator('.assessment-history-group h3').allTextContents(), expected)
        await focusedHistory.getByRole('region', { name: 'PNSA', exact: true }).getByText('Weighted score', { exact: true }).waitFor()
        await page.getByRole('button', { name: 'Back to student list', exact: true }).click()
      }
      assert.deepEqual(errors, [])
      assert.deepEqual(unexpected, [])
      console.log(`PASS ${profile.name}: ten assessment types, Literacy/Numeracy/Foundations routing, labels, month/form context, year filtering, colours, TOSREC entry points, read-only detail views and contextual help.`)
    } finally { await context.close() }
  }
} finally { await browser.close() }
