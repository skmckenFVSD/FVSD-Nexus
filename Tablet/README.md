# Tablet layout screenshots

Simulated landscape viewport captures of the running Nexus UI. These are Chromium layout checks with synthetic API fixtures, not photographs or Safari/iPadOS device validation.

Filenames use `<screen>__<role>__<state>__<width>x<height>.png`. `captures.json` records each capture's viewport, browser, input mode, fixture source, timestamp and checks. Screen and state descriptions also appear in the generated `index.md`.

Regenerate from the repository root with `npm run capture --prefix tools/visual-review` while the local Vite server is running. Only routes defined by the screenshot fixtures are available; production APIs and real authentication sessions are not used.
