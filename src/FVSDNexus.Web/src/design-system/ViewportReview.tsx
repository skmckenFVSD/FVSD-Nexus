import { useEffect, useRef, useState } from 'react'
import { workspaceReviewViewports } from './deviceSupport'
import './ViewportReview.css'

// Local development utility: an iframe sets the real CSS viewport dimensions.
// It does not impersonate a device, alter input capabilities or bypass sign-in.
export function ViewportReview() {
  const [presetId, setPresetId] = useState('chromebook')
  const [page, setPage] = useState('/')
  const [fit, setFit] = useState(true)
  const [reload, setReload] = useState(0)
  const [available, setAvailable] = useState({ width: 0, height: 0 })
  const canvas = useRef<HTMLDivElement>(null)
  const preset = workspaceReviewViewports.find(item => item.id === presetId) ?? workspaceReviewViewports[0]
  useEffect(() => {
    const element = canvas.current
    if (!element) return
    const observer = new ResizeObserver(entries => {
      const { width, height } = entries[0].contentRect
      setAvailable({ width, height })
    })
    observer.observe(element)
    return () => observer.disconnect()
  }, [])
  const scale = fit && available.width > 0 && available.height > 0
    ? Math.max(.1, Math.min(1, (available.width - 32) / preset.width, (available.height - 32) / preset.height)) : 1
  return <main className="viewport-review">
    <header><div><h1>Viewport review</h1><p>Minimum supported layout: 1024 × 768 CSS pixels, landscape.</p></div>
      <a className="ui-button ui-button--secondary" href="/" target="_blank" rel="noopener noreferrer">Open app in full window</a>
    </header>
    <section className="viewport-review__controls" aria-label="Preview controls">
      <label>Screen size<select value={presetId} onChange={event => setPresetId(event.target.value)}>
        {workspaceReviewViewports.map(item => <option key={item.id} value={item.id}>{item.name} · {item.width} × {item.height}</option>)}
      </select></label>
      <label>Page<select value={page} onChange={event => setPage(event.target.value)}>
        <option value="/">Live Nexus app</option><option value="/?design-system">Shared controls and dialog examples</option>
      </select></label>
      <label className="viewport-review__fit"><input type="checkbox" checked={fit} onChange={event => setFit(event.target.checked)} />Fit preview to window</label>
      <button className="ui-button ui-button--secondary" type="button" onClick={() => setReload(value => value + 1)}>Reload preview</button>
    </section>
    <p className="viewport-review__note">{preset.input}. Layout preview only: browser engine, touch, screen orientation and device behaviour are unchanged. If sign-in is needed, open the app in a full window first.</p>
    <div ref={canvas} className="viewport-review__canvas">
      <div className="viewport-review__frame-space" style={{ width: preset.width * scale, height: preset.height * scale }}>
        <iframe key={reload} title="Nexus viewport preview" src={page} width={preset.width} height={preset.height}
          style={{ transform: `scale(${scale})` }} />
      </div>
    </div>
    <footer>{preset.width} × {preset.height} CSS pixels · Displayed at {Math.round(scale * 100)}% · Use Chrome DevTools for touch and rotation emulation.</footer>
  </main>
}
