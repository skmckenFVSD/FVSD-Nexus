# Liquid Glass comparison renderer

The three source files are copied verbatim from the Button registry of [Liquid Glass UI](https://liquidglass.onemorethink.dev/docs), by Bilal Abdullah Gursen, fetched on December 10, 2026 (the published documentation identifies v3.4). MIT licensed; the upstream LICENSE is included.

Source: https://liquidglass.onemorethink.dev/r/button.json

Only the dependency-free GlassLayer and its engine/DOM helpers are used behind existing Nexus buttons. The upstream GlassButton, UI SDK packages and Tailwind are not installed. Integration and styling live outside these files in StudentPlanComposerGlass.tsx, StudentPlanComposer.css and StudentScreenersCopilotHybrid.css. This uses the upstream supported GlassLayer host pattern rather than reimplementing its renderer.

The renderer is lazy-loaded for the local Compose Plan Hybrid style and the Student Screeners Copilot controls. Existing native buttons and the layout switch use tinted glass with pull disabled. Panel containers and cards use solid CSS surfaces and shadows; no panel/PDF backdrop snapshots are requested. For Compose, Standard is the initial selection in local development and production; Hybrid remains available through the Development-only selector. Appearance is not saved or sent to the PDF endpoint. The rejected Paper cards and full Liquid glass variants have been removed. The December 14 flat modal refinement changes Standard only; the Hybrid renderer and comparison styling remain intact.

The December 15 Copilot treatment is enabled in production for that component only: its trigger, close, suggestions, send and confirmation controls reuse ComposerButton. Its scoped stylesheet supplies raised solid surfaces, 5px corners and a CSS button finish while the renderer loads or when WebGL is unavailable. Native focus, disabled and busy behaviour remain in the shared Button; reduced motion is respected by the renderer and CSS. Forced colours hide the decorative canvas and restore system-colour buttons. Other dashboard controls and cards retain their standard styling.

Do not edit the vendor sources. Refresh them together from upstream and review the changes. SHA-256 of the original UTF-8 source content:

- `dom-snapshot.ts`: `e06be704dd90a0fa22d278f29b25c6238d9cf793a63c51fcdd35d882708edbda`
- `engine.ts`: `830682d7f3e2fd6f3b87aae0be6411b93410e74c4458dcb41fc3e4b16ce9301d`
- `glass-layer.tsx`: `753e76d20341a800edeed3538a982e4d127709a2a71321a8fd738fe3ec387bf4`
