import { chromium } from 'playwright'
import assert from 'node:assert/strict'
import { writeFile } from 'node:fs/promises'
import { fileURLToPath } from 'node:url'
import { fixture, schoolId } from './fixtures.mjs'
import { screenersFixture } from './screeners-fixture.mjs'

const origin = 'http://127.0.0.1:5173'
const captures = []
const browser = await chromium.launch({ channel: 'msedge', headless: true, ignoreDefaultArgs: ['--hide-scrollbars'] })
try {
  for (const profile of [
    { name: 'desktop', width: 1600, height: 1000, touch: false },
    { name: 'chromebook', folder: 'Chromebook', width: 1024, height: 768, touch: false },
    { name: 'chromebook-short', folder: 'Chromebook', width: 1024, height: 640, touch: false },
    { name: 'tablet', folder: 'Tablet', width: 1024, height: 768, touch: true },
    { name: 'tablet-wide', folder: 'Tablet', width: 1194, height: 834, touch: true },
  ]) {
    const context = await browser.newContext({ viewport: { width: profile.width, height: profile.height },
      screen: { width: profile.width, height: profile.height }, hasTouch: profile.touch, reducedMotion: 'reduce', serviceWorkers: 'block' })
    const unexpected = [], errors = [], dashboardQueries = []
    try {
      await context.route('**/*', route => {
        const request = route.request(), url = new URL(request.url())
        if (url.origin !== origin) { unexpected.push(url.origin); return route.abort() }
        if (!url.pathname.startsWith('/api/')) return route.continue()
        const data = request.method() === 'GET' ? screenersFixture(url) ?? fixture(url.pathname, url.search) : undefined
        if (url.pathname === '/api/assessments/dashboard') dashboardQueries.push(url.search)
        if (data === undefined) { unexpected.push(`${request.method()} ${url.pathname}`); return route.fulfill({ status: 501, json: {} }) }
        return route.fulfill({ json: data })
      })
      const page = await context.newPage()
      page.setDefaultTimeout(15000)
      page.on('pageerror', error => errors.push(error.message))
      await page.goto(origin)
      await page.getByRole('button', { name: 'Student Screeners', exact: true }).click()
      const landing = page.locator('.screeners-landing')
      const rail = landing.locator('#student-screeners-filter-rail')
      const dashboard = landing.locator('.hd-screeners-dashboard')
      const body = landing.locator('.hd-screeners-dashboard__body')
      const help = page.getByRole('region', { name: 'Context help', exact: true })
      async function capture(state) {
        if (process.env.NEXUS_SCREENERS_CAPTURE !== '1') return
        const file = `student-screeners__executive__${state}__${profile.width}x${profile.height}.png`
        const path = profile.folder ? new URL(`../../${profile.folder}/${file}`, import.meta.url)
          : new URL(`../../.azure/screeners-${state}-${profile.name}.png`, import.meta.url)
        await page.screenshot({ path: fileURLToPath(path) })
        if (profile.folder) captures.push({ folder: profile.folder, file, state, width: profile.width, height: profile.height, touch: profile.touch })
      }
      await dashboard.getByText('Select a permitted school', { exact: true }).waitFor()
      await dashboard.locator('.screeners-landing__scope--required').getByText('School required', { exact: true }).waitFor()
      assert.equal(dashboardQueries.length, 0, 'No completion request before explicit school selection')
      assert.equal(await rail.getByRole('button', { name: 'Reset filters', exact: true }).count(), 0)
      assert.equal(await rail.getByLabel('Section Group', { exact: true }).isDisabled(), true)
      assert.equal(await rail.getByLabel('Assessment Type', { exact: true }).isDisabled(), true)
      assert.equal(await rail.getByLabel('Assessment Type', { exact: true }).evaluate(element => getComputedStyle(element).backgroundColor), 'rgb(226, 230, 234)')
      const filterLabel = await rail.locator('header > div:first-child > span').boundingBox()
      const dashboardLabel = await dashboard.locator('.hd-screeners-dashboard__heading > div:first-child > span').boundingBox()
      assert.ok(Math.abs(filterLabel.y - dashboardLabel.y) <= 1, 'Both heading stacks start at the same height')
      await capture('school-required')
      await rail.getByRole('button', { name: 'Help with Student Screeners filters', exact: true }).click()
      await help.frameLocator('iframe').getByRole('heading', { name: 'Student Screeners filters', exact: true }).waitFor()
      await help.getByRole('button', { name: 'Close help', exact: true }).click()
      await rail.getByLabel('School', { exact: true }).selectOption(schoolId)
      await landing.getByRole('heading', { name: 'Completion by Period', exact: true }).waitFor()
      assert.equal(await dashboard.locator('.screeners-landing__scope').count(), 0, 'Scope label disappears once a school is selected')
      assert.equal(await rail.getByRole('button', { name: 'Reset filters', exact: true }).isVisible(), true)
      for (const select of await rail.locator('select').all()) {
        const metrics = await select.evaluate(element => ({ font: parseFloat(getComputedStyle(element).fontSize), height: element.getBoundingClientRect().height }))
        assert.equal(metrics.font, profile.touch ? 16 : 14)
        assert.ok(metrics.height >= (profile.touch ? 44 : 40))
      }
      for (const button of await landing.locator('.ui-button:not(.nexus-context-help-button,.nexus-info-button)').all()) {
        const style = await button.evaluate(element => ({ font: parseFloat(getComputedStyle(element).fontSize), height: element.getBoundingClientRect().height,
          radius: parseFloat(getComputedStyle(element).borderTopLeftRadius) }))
        assert.equal(style.font, profile.touch ? 16 : 14)
        assert.ok(style.height >= (profile.touch ? 44 : 36), `Action minimum height: ${await button.innerText()}`)
        assert.ok(style.radius <= 5)
      }
      for (const card of await landing.locator('.hd-screeners-summary article,.hd-screeners-periods,.hd-screeners-actions,.hd-screeners-accountability,.hd-screeners-missing').all()) {
        const style = await card.evaluate(element => ({ radius: parseFloat(getComputedStyle(element).borderRadius), border: getComputedStyle(element).borderTopWidth, shadow: getComputedStyle(element).boxShadow }))
        assert.ok(style.radius <= 5); assert.equal(style.border, '0px'); assert.notEqual(style.shadow, 'none')
      }
      assert.equal(await landing.evaluate(element => element.scrollWidth <= element.clientWidth + 1), true)
      assert.equal(await body.evaluate(element => element.scrollWidth <= element.clientWidth + 1), true)
      await capture('school-selected')
      if (process.env.NEXUS_SCREENERS_STYLE_PROOF === '1') {
        await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/screeners-language-cards-${profile.name}.png`, import.meta.url)) })
        await landing.locator('.hd-screeners-actions').scrollIntoViewIfNeeded()
        await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/screeners-priority-pills-${profile.name}.png`, import.meta.url)) })
        await body.evaluate(element => { element.scrollTop = 0 })
      }
      const windows = landing.getByRole('region', { name: 'Completion by Period', exact: true })
      await windows.getByRole('button', { name: /^Winter/ }).click()
      await rail.getByLabel('Assessment Period', { exact: true }).evaluate(element => element.value === '2' || Promise.reject(new Error('Period is not synchronized')))
      await landing.getByRole('heading', { name: 'Winter · Testing not started', exact: true }).waitFor()
      const headingBefore = await dashboard.locator('.hd-screeners-dashboard__heading').boundingBox()
      await body.evaluate(element => { element.scrollTop = element.scrollHeight })
      assert.equal((await dashboard.locator('.hd-screeners-dashboard__heading').boundingBox()).y, headingBefore.y)
      const missing = await landing.locator('.hd-screeners-missing').boundingBox(), bodyBounds = await body.boundingBox()
      assert.ok(bodyBounds.y + bodyBounds.height - (missing.y + missing.height) >= 12, 'The final panel retains bottom padding')
      await capture('scrolled-to-end')
      await dashboard.getByRole('button', { name: 'Help with Student Screeners dashboard', exact: true }).click()
      await help.frameLocator('iframe').getByRole('heading', { name: 'Student Screeners dashboard', exact: true }).waitFor()
      await help.getByRole('button', { name: 'Close help', exact: true }).click()
      await dashboard.getByRole('button', { name: 'Open Copilot', exact: true }).click()
      const copilot = landing.getByRole('complementary', { name: 'Nexus Copilot chat', exact: true })
      await copilot.waitFor()
      await copilot.scrollIntoViewIfNeeded()
      assert.equal(await body.evaluate(element => element.scrollWidth <= element.clientWidth + 1), true, 'Copilot layout fits the available panel width')
      for (const button of await copilot.locator('.ui-button').all()) {
        const bounds = await button.boundingBox()
        assert.ok(bounds.width >= (profile.touch ? 44 : 36) && bounds.height >= (profile.touch ? 44 : 36), 'Copilot actions use shared pointer target sizes')
      }
      assert.equal(await copilot.getByRole('button', { name: 'Send message', exact: true }).isDisabled(), true)
      await copilot.getByRole('button', { name: 'Close Copilot', exact: true }).click()
      await rail.getByRole('button', { name: 'Close filters', exact: true }).click()
      await body.evaluate(element => { element.scrollTop = 0 })
      await capture('filters-closed')
      await page.locator('.hd-workspace__filter-trigger').click()
      await rail.getByRole('button', { name: 'Reset filters', exact: true }).click()
      await dashboard.getByText('Select a permitted school', { exact: true }).waitFor()
      assert.equal(await rail.getByLabel('School', { exact: true }).inputValue(), '')
      assert.equal(await rail.getByRole('button', { name: 'Reset filters', exact: true }).count(), 0)
      assert.deepEqual(errors, []); assert.deepEqual(unexpected, [])
      console.log(`PASS ${profile.name}: shared shapes, controls and type, headers, disabled/default states, scrolling, period selection, help and Copilot fit; no writes.`)
    } finally { await context.close() }
  }
} finally { await browser.close() }
for (const folder of ['Tablet', 'Chromebook']) {
  const rows = captures.filter(row => row.folder === folder)
  if (!rows.length) continue
  await writeFile(new URL(`../../${folder}/screeners-captures.json`, import.meta.url), JSON.stringify({ source: 'Synthetic screeners-fixture.mjs; isolated Chromium; no live API', captures: rows }, null, 2) + '\n')
  await writeFile(new URL(`../../${folder}/screeners.md`, import.meta.url), `# Student Screeners landing review\n\nSynthetic data at exact CSS viewport sizes; not a real-device or live-data test.\n\n| State | Viewport | Capture |\n|---|---|---|\n${rows.map(row => `| ${row.state} | ${row.width} × ${row.height} | [PNG](${row.file}) |`).join('\n')}\n`)
}
