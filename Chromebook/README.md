# Chromebook layout screenshots

Simulated Chromium viewport captures of the running Nexus UI, starting at the 1024 × 768 minimum. A 1024 × 640 check allows for reduced usable browser height. These use synthetic API fixtures and mouse/keyboard input; they do not certify a physical ChromeOS device.

Filenames use `<screen>__<role>__<state>__<width>x<height>.png`. `captures.json` records each capture's viewport, browser, input mode, fixture source, timestamp and checks. Screen and state descriptions also appear in the generated `index.md`.

Regenerate from the repository root with `npm run capture --prefix tools/visual-review` while the local Vite server is running. Only routes defined by the screenshot fixtures are available; production APIs and real authentication sessions are not used.
