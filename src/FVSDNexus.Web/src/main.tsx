import { lazy, StrictMode, Suspense } from 'react'
import { createRoot } from 'react-dom/client'
import { DesignSystemExamples } from './design-system/DesignSystemExamples'
import { WorkspaceDeviceGuard } from './WorkspaceDeviceGuard'
import { ContextHelpProvider } from './ContextHelp'
import './styles/tokens.css'
import './styles/responsive.css'
import './styles/ui.css'
import './styles/layout.css'
import './index.css'

const query = new URLSearchParams(window.location.search)
const isLocalHost = ['localhost', '127.0.0.1', '::1'].includes(window.location.hostname)
const showDesignSystemExamples = isLocalHost && query.has('design-system')
const showViewportReview = import.meta.env.DEV && isLocalHost && query.has('viewport-review')
const ViewportReview = lazy(() => import('./design-system/ViewportReview').then(module => ({ default: module.ViewportReview })))
const showArchivePreview = window.location.pathname.replace(/\/$/, '') === '/archive-preview'
  || query.has('archive-preview')
const ArchivePreview = lazy(() => import('./App').then((module) => ({ default: module.App })))
const NexusShell = lazy(() => import('./design-system/HighDensityShellPreview')
  .then((module) => ({ default: module.HighDensityShellPreview })))

createRoot(document.getElementById('app')!).render(
  <StrictMode>
    <ContextHelpProvider>
      <Suspense fallback={<div role="status">Loading FVSD Nexus…</div>}>
        {showViewportReview ? <ViewportReview /> : showArchivePreview ? <ArchivePreview /> : showDesignSystemExamples ? <DesignSystemExamples /> : <NexusShell />}
      </Suspense>
      {!showViewportReview ? <WorkspaceDeviceGuard /> : null}
    </ContextHelpProvider>
  </StrictMode>,
)
