import { lazy, StrictMode, Suspense } from 'react'
import { createRoot } from 'react-dom/client'
import { DesignSystemExamples } from './design-system/DesignSystemExamples'
import './styles/tokens.css'
import './styles/responsive.css'
import './styles/ui.css'
import './styles/layout.css'
import './index.css'

const query = new URLSearchParams(window.location.search)
const isLocalHost = ['localhost', '127.0.0.1', '::1'].includes(window.location.hostname)
const showDesignSystemExamples = isLocalHost && query.has('design-system')
const showArchivePreview = window.location.pathname.replace(/\/$/, '') === '/archive-preview'
  || query.has('archive-preview')
const ArchivePreview = lazy(() => import('./App').then((module) => ({ default: module.App })))
const NexusShell = lazy(() => import('./design-system/HighDensityShellPreview')
  .then((module) => ({ default: module.HighDensityShellPreview })))

createRoot(document.getElementById('app')!).render(
  <StrictMode>
    <Suspense fallback={<div role="status">Loading FVSD Nexus…</div>}>
      {showArchivePreview ? <ArchivePreview /> : showDesignSystemExamples ? <DesignSystemExamples /> : <NexusShell />}
    </Suspense>
  </StrictMode>,
)
