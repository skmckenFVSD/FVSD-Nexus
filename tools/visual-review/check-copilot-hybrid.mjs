import { chromium } from 'playwright'
import assert from 'node:assert/strict'
import { fileURLToPath } from 'node:url'
import { fixture, schoolId } from './fixtures.mjs'
import { screenersFixture } from './screeners-fixture.mjs'

const origin = 'http://127.0.0.1:5173'
const browser = await chromium.launch({ channel: 'msedge', headless: true, ignoreDefaultArgs: ['--hide-scrollbars'] })
try {
  for (const profile of [
    { name: 'desktop', width: 1600, height: 1000 },
    { name: 'chromebook', width: 1024, height: 640 },
    { name: 'tablet', width: 1024, height: 768, touch: true, reduced: true },
    { name: 'fallback', width: 1024, height: 768, noWebgl: true },
    { name: 'forced-colors', width: 1024, height: 768, noWebgl: true, forced: true },
  ]) {
    const context = await browser.newContext({ viewport: { width: profile.width, height: profile.height }, hasTouch: Boolean(profile.touch),
      reducedMotion: profile.reduced ? 'reduce' : 'no-preference', forcedColors: profile.forced ? 'active' : 'none', serviceWorkers: 'block' })
    const unexpected = [], errors = [], simulatedPosts = []
    let releaseReply, fail = false
    try {
      if (profile.noWebgl) await context.addInitScript(() => {
        const original = HTMLCanvasElement.prototype.getContext
        HTMLCanvasElement.prototype.getContext = function(kind, ...args) {
          return /webgl/i.test(kind) ? null : original.call(this, kind, ...args)
        }
      })
      await context.route('**/*', async route => {
        const request = route.request(), url = new URL(request.url())
        if (url.origin !== origin) { unexpected.push(url.origin); return route.abort() }
        if (!url.pathname.startsWith('/api/')) return route.continue()
        if (request.method() === 'POST' && url.pathname === '/api/copilot/chat') {
          simulatedPosts.push({ path: url.pathname, body: request.postDataJSON() })
          if (fail) return route.fulfill({ status: 503, json: { title: 'Synthetic assistant unavailable.' } })
          await new Promise(resolve => { releaseReply = resolve })
          return route.fulfill({ json: { message: 'Synthetic response for the selected TOWRE dashboard.', conversationId: 'synthetic-conversation',
            responseId: 'synthetic-response', handoffId: 'synthetic-handoff', handoffStatus: 'RequiresConfirmation',
            handoffTitle: 'Synthetic proposed action', handoffMessage: 'This test never contacts Work IQ.' } })
        }
        if (request.method() === 'POST' && url.pathname === '/api/copilot/handoff/synthetic-handoff/cancel') {
          simulatedPosts.push({ path: url.pathname, body: request.postDataJSON() })
          return route.fulfill({ json: { message: 'Synthetic proposal cancelled.', handoffStatus: 'Cancelled' } })
        }
        const data = request.method() === 'GET' ? screenersFixture(url) ?? fixture(url.pathname, url.search) : undefined
        if (data === undefined) { unexpected.push(request.method() + url.pathname); return route.fulfill({ status: 501, json: {} }) }
        return route.fulfill({ json: data })
      })
      const page = await context.newPage()
      page.setDefaultTimeout(12000)
      page.on('pageerror', error => errors.push(error.message))
      await page.goto(origin)
      await page.getByRole('button', { name: 'Student Screeners', exact: true }).click()
      const landing = page.locator('.screeners-landing'), rail = landing.locator('#student-screeners-filter-rail')
      const trigger = landing.getByRole('button', { name: 'Open Copilot', exact: true })
      await landing.locator('.hd-screeners-dashboard').getByText('Select a permitted school', { exact: true }).waitFor()
      assert.equal(await trigger.isDisabled(), true)
      await rail.getByLabel('School', { exact: true }).selectOption(schoolId)
      await rail.getByLabel('Assessment Type', { exact: true }).selectOption('TOWRE')
      await trigger.click()
      const panel = landing.getByRole('complementary', { name: 'Nexus Copilot chat', exact: true })
      await panel.scrollIntoViewIfNeeded()
      if (!profile.noWebgl) await landing.locator('.hd-copilot-trigger--hybrid[data-glass-ready]').waitFor()
      if (process.env.NEXUS_COPILOT_HYBRID_PROOF === '1') {
        await panel.evaluate(element => {
          const body = element.closest('.hd-screeners-dashboard__body')
          body.scrollTop += element.getBoundingClientRect().top - body.getBoundingClientRect().top - 16
        })
        await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/copilot-hybrid-${profile.name}-initial.png`, import.meta.url)) })
      }
      assert.equal(await panel.getAttribute('class').then(value => value.includes('hd-screeners-copilot--hybrid')), true)
      const glassHosts = landing.locator('[data-glass-host]')
      const scoped = await glassHosts.evaluateAll(elements => elements.every(element => element.closest('.hd-screeners-copilot--hybrid') || element.classList.contains('hd-copilot-trigger--hybrid')))
      assert.equal(scoped, true, 'Only Copilot receives Hybrid glass hosts')
      assert.equal(await landing.locator('.hd-screeners-summary [data-glass-host]').count(), 0)
      const surfaces = await panel.evaluate(element => ({ background: getComputedStyle(element).backgroundColor,
        shadow: getComputedStyle(element).boxShadow, radius: parseFloat(getComputedStyle(element).borderRadius),
        width: element.clientWidth, content: element.scrollWidth }))
      assert.ok(surfaces.radius <= 5 && surfaces.content <= surfaces.width + 1)
      if (!profile.forced) assert.notEqual(surfaces.shadow, 'none')
      const prompt = panel.getByLabel('Message Copilot', { exact: true })
      const send = panel.getByRole('button', { name: 'Send message', exact: true })
      assert.equal(await send.isDisabled(), true)
      const suggestion = panel.getByRole('button', { name: 'Summarize outstanding results', exact: true })
      await suggestion.focus(); await page.keyboard.press('Enter')
      assert.equal(await prompt.inputValue(), 'Summarize outstanding results')
      assert.equal(await send.isEnabled(), true)
      if (profile.noWebgl && !profile.forced) {
        assert.notEqual(await suggestion.evaluate(element => getComputedStyle(element, '::before').backgroundImage), 'none')
        assert.equal(await suggestion.getAttribute('data-glass-ready'), null)
      }
      await send.click()
      await panel.getByText('Working with the governed Nexus context…', { exact: true }).waitFor()
      assert.equal(await send.isDisabled(), true)
      releaseReply()
      await panel.getByText('Synthetic response for the selected TOWRE dashboard.', { exact: true }).waitFor()
      await panel.getByRole('button', { name: 'Confirm action', exact: true }).waitFor()
      await panel.getByRole('button', { name: 'Cancel', exact: true }).click()
      await panel.locator('.hd-screeners-copilot__handoff').getByText('Cancelled', { exact: true }).waitFor()
      assert.equal(simulatedPosts[0].body.assessmentType, 'TOWRE')
      assert.equal(simulatedPosts[0].body.schoolId, schoolId)
      fail = true
      await prompt.fill('Synthetic error-state check')
      await send.click()
      await panel.getByRole('alert').getByText('Synthetic assistant unavailable.', { exact: true }).waitFor()
      for (const button of await panel.locator('.ui-button').all()) {
        const bounds = await button.boundingBox()
        assert.ok(bounds.height >= (profile.touch ? 44 : 36), 'Hybrid retains accessible native target sizes')
      }
      if (process.env.NEXUS_COPILOT_HYBRID_PROOF === '1') {
        await panel.scrollIntoViewIfNeeded()
        await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/copilot-hybrid-${profile.name}.png`, import.meta.url)) })
      }
      await panel.getByRole('button', { name: 'Close Copilot', exact: true }).click()
      await panel.waitFor({ state: 'detached' })
      assert.equal(await rail.getByLabel('Assessment Type', { exact: true }).inputValue(), 'TOWRE')
      assert.deepEqual(errors, []); assert.deepEqual(unexpected, [])
      assert.equal(simulatedPosts.length, 3)
      console.log(`PASS ${profile.name}: scoped Hybrid controls, solid surfaces, keyboard suggestions, disabled/busy/send/error states, simulated handoff cancel, preserved scope and close; no service messages or writes.`)
    } finally { await context.close() }
  }
} finally { await browser.close() }
