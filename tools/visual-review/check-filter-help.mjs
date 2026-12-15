import { chromium } from 'playwright'
import assert from 'node:assert/strict'
import { fileURLToPath } from 'node:url'
import { fixture, schoolId } from './fixtures.mjs'

const origin = 'http://127.0.0.1:5173'
const browser = await chromium.launch({ channel: 'msedge', headless: true, ignoreDefaultArgs: ['--hide-scrollbars'] })
try {
  for (const touch of [false, true]) {
    const context = await browser.newContext({ viewport: { width: 1024, height: 768 }, screen: { width: 1024, height: 768 }, hasTouch: touch,
      reducedMotion: 'reduce', serviceWorkers: 'block' })
    const unexpected = []
    const errors = []
    try {
      await context.route('**/*', route => {
        const request = route.request()
        const url = new URL(request.url())
        if (url.origin !== origin) { unexpected.push(url.origin); return route.abort() }
        if (url.pathname === '/help/assets/layout-image-test.svg') return route.fulfill({ contentType: 'image/svg+xml',
          body: '<svg xmlns="http://www.w3.org/2000/svg" width="1200" height="600"><rect width="1200" height="600" fill="#1f4e79"/></svg>' })
        if (!url.pathname.startsWith('/api/')) return route.continue()
        const data = request.method() === 'GET' ? fixture(url.pathname, url.search) : undefined
        if (data === undefined) { unexpected.push(`${request.method()} ${url.pathname}`); return route.fulfill({ status: 501, json: {} }) }
        return route.fulfill({ json: data })
      })
      const page = await context.newPage()
      if (process.env.NEXUS_HELP_POPOVER_FALLBACK === '1') await page.addInitScript(() => {
        Object.defineProperty(HTMLElement.prototype, 'showPopover', { value: undefined, configurable: true })
      })
      page.setDefaultTimeout(15000)
      page.on('pageerror', error => errors.push(error.message))
      await page.goto(origin)
      const rail = page.locator('#class-assignment-filter-rail')
      await page.getByText('Select a School', { exact: true }).waitFor()
      await rail.getByLabel(/^School/).selectOption(schoolId)
      await page.getByText('Select a Section Group', { exact: true }).waitFor()
      const help = rail.getByRole('button', { name: 'Help with Class Assignment filters', exact: true })
      async function checkHelpStyle(control, iconOnly = true) {
        const style = await control.evaluate(element => {
          const value = getComputedStyle(element)
          const face = getComputedStyle(element, '::before')
          return { color: value.color, icon: getComputedStyle(element.querySelector('svg')).color,
            image: face.backgroundImage, faceWidth: parseFloat(face.width), faceHeight: parseFloat(face.height), shadow: value.boxShadow, radius: value.borderRadius,
            border: value.borderTopWidth, focusVisible: element.matches(':focus-visible'), width: element.getBoundingClientRect().width, height: element.getBoundingClientRect().height }
        })
        assert.equal(style.color, 'rgb(255, 255, 255)')
        assert.equal(style.icon, style.color)
        assert.match(style.image, /linear-gradient/)
        if (!style.focusVisible) assert.equal(style.shadow, 'none')
        assert.equal(style.radius, '4px')
        assert.equal(style.border, '0px')
        const targetSize = touch ? 44 : iconOnly ? 32 : 36
        assert.ok(style.width >= targetSize && style.height >= targetSize)
        if (iconOnly) {
          assert.equal(style.faceWidth, touch ? 36 : 32)
          assert.equal(style.faceHeight, style.faceWidth)
        }
        return style
      }
      const helpStyle = await checkHelpStyle(help)
      const closeBox = await rail.getByRole('button', { name: 'Close filters', exact: true }).boundingBox()
      const faceRatio = helpStyle.faceWidth / closeBox.width
      assert.ok(faceRatio >= .8 && faceRatio <= .9, 'Contextual Help face is 10 to 20 percent smaller than Close')
      const helpBox = await help.boundingBox()
      const copyBox = await rail.locator('.hd-filter-rail__header > div:first-child').boundingBox()
      assert.ok(helpBox.x >= copyBox.x + copyBox.width + 4, 'Help target stays clear of the header text')
      const headerHelp = page.locator('.hd-workspace__header-actions [data-context-help]')
      await checkHelpStyle(headerHelp, false)
      const toggle = page.getByRole('switch', { name: 'Show contextual help', exact: true })
      assert.equal(await toggle.getAttribute('aria-checked'), 'true', 'Contextual icons default to on')
      assert.equal(await toggle.locator('.nexus-context-help-toggle__label').isVisible(), true, 'The switch has a persistent visible label')
      assert.equal(await toggle.locator('.nexus-context-help-toggle__state').innerText(), 'On')
      async function checkToggleLayout() {
        const bounds = await toggle.evaluate(element => {
          const label = element.querySelector('.nexus-context-help-toggle__label').getBoundingClientRect()
          const thumb = element.querySelector('.nexus-context-help-toggle__thumb').getBoundingClientRect()
          const track = element.querySelector('.nexus-context-help-toggle__track').getBoundingClientRect()
          return { labelLeft: label.left + 32, labelRight: label.right - 32, thumbLeft: thumb.left, thumbRight: thumb.right,
            trackLeft: track.left, trackRight: track.right, height: element.getBoundingClientRect().height }
        })
        assert.ok(bounds.thumbLeft >= bounds.trackLeft && bounds.thumbRight <= bounds.trackRight, 'Sliding button stays inside the pill')
        assert.ok(bounds.labelRight <= bounds.thumbLeft || bounds.thumbRight <= bounds.labelLeft, 'Label and sliding button do not overlap')
        assert.ok(bounds.height >= (touch ? 44 : 36), 'Labelled switch retains its pointer target')
      }
      await checkToggleLayout()
      const switchStyle = await toggle.locator('.nexus-context-help-toggle__track').evaluate(element => getComputedStyle(element).backgroundImage)
      assert.equal(switchStyle, helpStyle.image, 'Switch and Help share the same glass palette')
      const headerClearance = await page.locator('.hd-workspace__header').evaluate(element => {
        const heading = element.querySelector('.hd-workspace__heading').getBoundingClientRect()
        const actions = element.querySelector('.hd-workspace__header-actions').getBoundingClientRect()
        return { headingRight: heading.right, actionsLeft: actions.left, actionsRight: actions.right, headerRight: element.getBoundingClientRect().right }
      })
      assert.ok(headerClearance.headingRight <= headerClearance.actionsLeft && headerClearance.actionsRight <= headerClearance.headerRight, 'Header actions fit at 1024px')
      if (process.env.NEXUS_HELP_STYLE_PROOF === '1') {
        await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/context-help-glass-${touch ? 'tablet' : 'chromebook'}.png`, import.meta.url)),
          clip: { x: 76, y: 0, width: 948, height: 220 } })
      }
      if (touch) await help.tap()
      else await help.click()
      const dialog = page.getByRole('region', { name: 'Context help', exact: true })
      await dialog.waitFor()
      assert.equal(await help.evaluate(element => element === document.activeElement), true, 'Opening context help leaves focus in the workspace')
      const frame = dialog.frameLocator('iframe')
      await frame.getByRole('heading', { name: 'Class Assignment filters', exact: true }).waitFor()
      assert.equal(await frame.locator('article.topic:visible').count(), 1, 'Context help shows just the selected topic')
      assert.match(await dialog.locator('iframe').getAttribute('src'), /\?embed=1&compact=1#class-assignment-filters$/)
      assert.equal(await page.locator('dialog:modal').count(), 0, 'Context help does not introduce a blocking modal')
      assert.equal(await dialog.getAttribute('data-side'), 'right', 'Left-side Filters open help on the right')
      const panelBounds = await dialog.boundingBox()
      const railBounds = await rail.boundingBox()
      assert.equal(panelBounds.width, railBounds.width, 'Context help matches the filter rail width')
      assert.ok(Math.abs(panelBounds.y - railBounds.y) < 1 && Math.abs(panelBounds.height - railBounds.height) < 1, 'Context help aligns with the body top and fills its height')
      assert.ok(panelBounds.x >= railBounds.x + railBounds.width, 'Help leaves Filters unobstructed')
      await page.setViewportSize(touch ? { width: 1194, height: 834 } : { width: 1600, height: 1200 })
      await page.waitForFunction(() => {
        const panel = document.getElementById('nexus-context-help-panel').getBoundingClientRect()
        const body = document.querySelector('.hd-class-sections').getBoundingClientRect()
        return Math.abs(panel.top - body.top) < 1 && Math.abs(panel.bottom - body.bottom) < 1 && panel.height > 640
      })
      await dialog.getByRole('button', { name: 'Move help to left', exact: true }).click()
      const expandedLeft = await dialog.boundingBox()
      assert.ok(Math.abs(expandedLeft.x - (await rail.boundingBox()).x) < 1, 'Left help respects the body edge with the full navigation menu')
      if (process.env.NEXUS_HELP_STYLE_PROOF === '1') await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/context-help-body-left-${touch ? 'tablet' : 'chromebook'}.png`, import.meta.url)) })
      await dialog.getByRole('button', { name: 'Move help to right', exact: true }).click()
      if (process.env.NEXUS_HELP_STYLE_PROOF === '1') await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/context-help-body-${touch ? 'tablet' : 'chromebook'}.png`, import.meta.url)) })
      await page.setViewportSize({ width: 1024, height: 768 })
      await page.waitForFunction(() => {
        const panel = document.getElementById('nexus-context-help-panel').getBoundingClientRect()
        const body = document.querySelector('.hd-class-sections').getBoundingClientRect()
        return Math.abs(panel.top - body.top) < 1 && Math.abs(panel.bottom - body.bottom) < 1 && panel.width === 288
      })
      await frame.locator('article.topic:visible .topic-body').evaluate(element => {
        const image = document.createElement('img')
        image.id = 'responsive-image-test'
        image.alt = 'Synthetic scalable help image'
        image.src = '/help/assets/layout-image-test.svg'
        image.width = 1200; image.height = 600
        element.prepend(image)
      })
      const image = frame.getByAltText('Synthetic scalable help image', { exact: true })
      await image.evaluate(element => element.decode())
      const imageBounds = await image.boundingBox()
      assert.ok(imageBounds.width <= panelBounds.width - 24 && Math.abs(imageBounds.width / imageBounds.height - 2) < .01, 'Large images shrink proportionally inside compact help')
      const compactStyle = await frame.locator('body').evaluate(element => ({ font: getComputedStyle(element).fontSize,
        width: document.documentElement.clientWidth, content: document.documentElement.scrollWidth }))
      assert.equal(compactStyle.font, '13px')
      assert.ok(compactStyle.content <= compactStyle.width, 'Compact topic wraps without horizontal overflow')
      await image.evaluate(element => element.remove())
      if (process.env.NEXUS_HELP_STYLE_PROOF === '1') await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/context-help-floating-${touch ? 'tablet' : 'chromebook'}.png`, import.meta.url)) })
      await rail.getByLabel(/^Section Group/).focus()
      await rail.getByLabel(/^Section Group/).selectOption('Literacy')
      assert.equal(await dialog.isVisible(), true, 'Help remains open while changing filters')
      assert.equal(await rail.getByLabel(/^Section Group/).evaluate(element => element === document.activeElement), true, 'Working controls can regain focus')
      await rail.getByLabel(/^School/).focus()
      await page.keyboard.press('Escape')
      assert.equal(await dialog.isVisible(), true, 'Escape in the workspace does not dismiss companion help')
      await page.getByRole('button', { name: /Example Teacher One/ }).click({ position: { x: 20, y: 20 } })
      await page.getByRole('button', { name: /Example Student 01/ }).waitFor()
      assert.equal(await dialog.isVisible(), true, 'Help remains open when moving from sections to the roster')
      await dialog.getByRole('button', { name: 'Move help to left', exact: true }).click()
      assert.equal(await dialog.getAttribute('data-side'), 'left')
      const leftPanel = await dialog.boundingBox()
      assert.ok(Math.abs(leftPanel.x - (await rail.boundingBox()).x) < 1, 'Left help starts at the body content edge, beyond the menu')
      assert.equal(leftPanel.width, panelBounds.width)
      await dialog.getByRole('button', { name: 'Move help to right', exact: true }).click()
      await dialog.getByRole('button', { name: 'Open guide', exact: true }).click()
      const fullGuide = page.getByRole('dialog', { name: 'User Guide', exact: true })
      await fullGuide.frameLocator('iframe').getByRole('heading', { name: 'Class Assignment filters', exact: true }).waitFor()
      assert.equal(await dialog.count(), 0, 'Open guide replaces the compact panel with the full topic browser')
      await fullGuide.getByRole('button', { name: 'Close help', exact: true }).click()
      if (touch) await help.tap()
      else await help.click()
      await dialog.frameLocator('iframe').getByRole('heading', { name: 'Class Assignment filters', exact: true }).waitFor()
      await dialog.getByRole('button', { name: 'Close help', exact: true }).click()
      await dialog.waitFor({ state: 'detached' })
      await page.waitForFunction(() => document.activeElement?.getAttribute('aria-label') === 'Help with Class Assignment filters')
      assert.equal(await rail.getByLabel(/^School/).inputValue(), schoolId, 'Help preserves the selected school')
      assert.equal(await help.evaluate(element => element === document.activeElement), true, 'Closing help restores the trigger focus')
      if (touch) await toggle.tap()
      else await toggle.click()
      assert.equal(await toggle.getAttribute('aria-checked'), 'false')
      assert.equal(await toggle.locator('.nexus-context-help-toggle__state').innerText(), 'Off')
      await checkToggleLayout()
      if (process.env.NEXUS_HELP_STYLE_PROOF === '1') {
        await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/context-help-glass-${touch ? 'tablet' : 'chromebook'}-off.png`, import.meta.url)),
          clip: { x: 76, y: 0, width: 948, height: 220 } })
      }
      await help.waitFor({ state: 'detached' })
      assert.equal(await headerHelp.isVisible(), true, 'Main Help stays visible when contextual icons are hidden')
      await rail.getByLabel(/^School/).focus()
      await page.keyboard.press('F1')
      await dialog.frameLocator('iframe')
        .getByRole('heading', { name: 'Class Assignment filters', exact: true }).waitFor()
      await dialog.locator('iframe').focus()
      await page.keyboard.press('Escape')
      await dialog.waitFor({ state: 'detached' })
      assert.equal(await rail.getByLabel(/^School/).inputValue(), schoolId)
      await headerHelp.click()
      await page.getByRole('dialog', { name: 'User Guide', exact: true }).frameLocator('iframe')
        .getByRole('heading', { name: 'Find your class', exact: true }).waitFor()
      await page.keyboard.press('Escape')
      await page.getByRole('dialog', { name: 'User Guide', exact: true }).waitFor({ state: 'detached' })
      await toggle.focus()
      await page.keyboard.press('Space')
      await help.waitFor()
      assert.equal(await toggle.getAttribute('aria-checked'), 'true', 'Keyboard restores contextual icons')
      await toggle.click()
      await page.goto(`${origin}/?design-system`)
      assert.equal(await toggle.getAttribute('aria-checked'), 'true', 'A fresh app load defaults to contextual help on')
      await toggle.click()
      await page.getByRole('button', { name: 'Open standard dialog', exact: true }).click()
      const hiddenForm = page.getByRole('dialog', { name: 'Standard dialog', exact: true })
      assert.equal(await hiddenForm.locator('[data-context-help]').count(), 0, 'New dialogs respect the global visibility setting')
      await page.keyboard.press('Escape')
      await hiddenForm.waitFor({ state: 'detached' })
      await toggle.click()
      await page.getByRole('button', { name: 'Open standard dialog', exact: true }).click()
      const form = page.getByRole('dialog', { name: 'Standard dialog', exact: true })
      const formHelp = form.getByRole('button', { name: 'Help for this form', exact: true })
      await checkHelpStyle(formHelp)
      if (touch) await formHelp.tap()
      else await formHelp.click()
      await dialog.frameLocator('iframe')
        .getByRole('heading', { name: 'Find your way around', exact: true }).waitFor()
      assert.equal(await dialog.getAttribute('data-side'), 'left', 'Right-side form Help opens a left-side companion')
      await form.getByLabel('Title', { exact: true }).fill('Working alongside help')
      assert.equal(await dialog.isVisible(), true)
      if (process.env.NEXUS_HELP_STYLE_PROOF === '1') await page.screenshot({ path: fileURLToPath(new URL(`../../.azure/context-help-form-${touch ? 'tablet' : 'chromebook'}.png`, import.meta.url)) })
      await dialog.getByRole('button', { name: 'Open guide', exact: true }).focus()
      await page.keyboard.press('Tab')
      assert.equal(await formHelp.evaluate(element => element === document.activeElement), true, 'Tab from the help footer returns to the form')
      await dialog.getByRole('heading', { name: 'Context help', exact: true }).click()
      assert.equal(await dialog.evaluate(element => element === document.activeElement), true, 'Clicking the panel gains focus')
      await page.keyboard.press('Escape')
      await dialog.waitFor({ state: 'detached' })
      assert.equal(await form.isVisible(), true, 'Closing contextual help leaves the underlying form open')
      await page.waitForFunction(() => document.activeElement?.getAttribute('aria-label') === 'Help for this form')
      await page.emulateMedia({ forcedColors: 'active' })
      assert.equal(await formHelp.evaluate(element => getComputedStyle(element, '::before').backgroundImage), 'none')
      await page.emulateMedia({ forcedColors: 'none' })
      await page.keyboard.press('Escape')
      await form.waitFor({ state: 'detached' })
      await page.evaluate(() => {
        const native = document.createElement('dialog')
        native.id = 'native-help-test'
        const input = document.createElement('input')
        input.setAttribute('aria-label', 'Native test field')
        input.dataset.helpTopic = 'find-your-way-around'
        native.append(input)
        document.body.append(native)
        native.showModal()
        input.focus()
      })
      await page.keyboard.press('F1')
      await dialog.frameLocator('iframe').getByRole('heading', { name: 'Find your way around', exact: true }).waitFor()
      assert.equal(await dialog.evaluate(element => Boolean(element.closest('#native-help-test'))), true, 'Help stays inside the native modal inert boundary')
      await page.getByLabel('Native test field', { exact: true }).fill('Native form remains usable')
      await dialog.locator('iframe').focus()
      await page.keyboard.press('Escape')
      await dialog.waitFor({ state: 'detached' })
      assert.equal(await page.locator('#native-help-test').evaluate(element => element.open), true, 'Escape in help preserves the native form')
      await page.getByLabel('Native test field', { exact: true }).focus()
      await page.keyboard.press('F1')
      await dialog.frameLocator('iframe').getByRole('heading', { name: 'Find your way around', exact: true }).waitFor()
      await dialog.getByRole('button', { name: 'Move help to left', exact: true }).or(dialog.getByRole('button', { name: 'Move help to right', exact: true })).click()
      await page.evaluate(() => document.getElementById('native-help-test').remove())
      await page.waitForFunction(() => document.getElementById('nexus-context-help-panel')?.parentElement === document.body)
      assert.equal(await dialog.isVisible(), true, 'Help survives leaving a form')
      await dialog.getByRole('button', { name: 'Close help', exact: true }).click()
      assert.deepEqual(errors, [])
      assert.deepEqual(unexpected, [])
      console.log(`PASS ${touch ? 'Tablet touch profile' : 'Chromebook mouse/keyboard'}: glass controls, global toggle, nonmodal context help, opposite-side placement, filter-width sizing, responsive images/text, working filters/forms, native modal boundary, help survives form close, full guide, focus recovery and Escape.`)
    } finally { await context.close() }
  }
} finally { await browser.close() }
