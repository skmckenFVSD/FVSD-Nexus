import { Component, lazy, Suspense } from 'react'
import type { ReactNode } from 'react'
import { Button } from './components/ui'
import type { ButtonProps } from './components/ui/Button'

// Keep the current dialog's native buttons, keyboard behaviour and fallback CSS.
// The upstream renderer loads only when the comparison is selected.
const GlassLayer = lazy(() => import('./vendor/liquid-glass/glass-layer'))

class GlassFallback extends Component<{ children: ReactNode }, { failed: boolean }> {
  state = { failed: false }
  static getDerivedStateFromError() { return { failed: true } }
  render() { return this.state.failed ? null : this.props.children }
}

export function ComposerGlassSurface({ still = false }: { still?: boolean }) {
  return <GlassFallback><Suspense fallback={null}>
    <GlassLayer material="tinted" pull={false} swell={!still} tint={.84} blur={0} optics={{ shadow: .5 }} />
  </Suspense></GlassFallback>
}

export function ComposerButton({ glass, icon, ...props }: ButtonProps & { glass: boolean }) {
  return <Button {...props} data-glass-host={glass ? '' : undefined}
    icon={glass ? <><ComposerGlassSurface />{icon}</> : icon} />
}

export function ComposerWordDocumentIcon() {
  return <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    <path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8zM14 2v6h6M7 11l2 7 3-7 3 7 2-7" />
  </svg>
}
