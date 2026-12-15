import { useCallback, useEffect, useId, useLayoutEffect, useRef, useState } from 'react'
import { createPortal } from 'react-dom'
import type { ReactNode } from 'react'
import { ArrowLeftRight, BookOpen, Download, ExternalLink, X } from 'lucide-react'
import { Button } from './components/ui'
import { guideTopicUrl, helpTopics, matchingGuideTopics } from './helpTopics'
import type { GuideTopic } from './helpTopics'
import { ContextHelpVisibilityContext, HelpContext } from './helpContext'
import type { HelpOpenOptions } from './helpContext'
import { contextHelpPlacement } from './contextHelpPlacement'
import type { HelpSide } from './contextHelpPlacement'
import './ContextHelp.css'

export { useContextHelp } from './helpContext'
export { ContextHelpButton } from './ContextHelpButton'

export function ContextHelpProvider({ children }: { children: ReactNode }) {
  const [request, setRequest] = useState<{ topic: string; mode: 'context' | 'guide'; trigger: HTMLElement | null; requestId: number } | null>(null)
  const [visible, setVisible] = useState(true)
  const open = useCallback((id: string, options?: HelpOpenOptions) => {
    const trigger = options?.trigger ?? (document.activeElement instanceof HTMLElement ? document.activeElement : null)
    setRequest(previous => ({ topic: id, mode: options?.mode ?? 'context', trigger, requestId: (previous?.requestId ?? 0) + 1 }))
  }, [])
  const close = useCallback(() => setRequest(null), [])
  useEffect(() => {
    const key = (event: KeyboardEvent) => {
      if (event.key !== 'F1' || !(event.target instanceof Element)) return
      const id = event.target.closest<HTMLElement>('[data-help-topic]')?.dataset.helpTopic
      if (!id) return
      event.preventDefault(); event.stopPropagation(); open(id, { trigger: event.target instanceof HTMLElement ? event.target : null })
    }
    document.addEventListener('keydown', key, true)
    return () => document.removeEventListener('keydown', key, true)
  }, [open])
  return <HelpContext.Provider value={open}><ContextHelpVisibilityContext.Provider value={{ visible, setVisible }}>
    {children}{request?.mode === 'guide' ? <HelpWindow requestedTopic={request.topic} trigger={request.trigger} onClose={close} />
      : request ? <FloatingContextHelp requestedTopic={request.topic} trigger={request.trigger} requestId={request.requestId} onClose={close}
        onGuide={topic => open(topic, { mode: 'guide', trigger: request.trigger })} /> : null}
  </ContextHelpVisibilityContext.Provider></HelpContext.Provider>
}

function useGuideContent(requestedTopic: string, onClose?: () => void) {
  const guideFrame = useRef<HTMLIFrameElement>(null)
  const [catalog, setCatalog] = useState<{ draft: boolean; updated: string; topics: GuideTopic[] } | null>(null)
  const [selected, setSelected] = useState(requestedTopic)
  const [error, setError] = useState('')
  const [retry, setRetry] = useState(0)
  useEffect(() => { setSelected(requestedTopic) }, [requestedTopic])
  useEffect(() => {
    const controller = new AbortController()
    setError('')
    fetch('/help/topics.json', { signal: controller.signal, credentials: 'same-origin' })
      .then(async response => {
        if (!response.ok || !response.headers.get('content-type')?.includes('application/json')) throw new Error('The User Guide could not be loaded.')
        const value = await response.json()
        if (!value || value.version !== 1 || !Array.isArray(value.topics) || !value.topics.length
          || !value.topics.every((row: GuideTopic) => row && typeof row.id === 'string' && typeof row.title === 'string' && typeof row.chapter === 'string'))
          throw new Error('The User Guide index could not be read.')
        if (!controller.signal.aborted) setCatalog(value)
      })
      .catch(cause => { if (!controller.signal.aborted) setError(cause instanceof Error ? cause.message : 'The User Guide could not be loaded.') })
    return () => controller.abort()
  }, [retry])
  useEffect(() => {
    const changed = (event: MessageEvent) => {
      // The sandbox gives the guide an opaque origin. Accept only this frame
      // and a known static guide ID; no document or identity data is exchanged.
      if (event.source !== guideFrame.current?.contentWindow) return
      if (event.data?.type === 'nexus-help-close') onClose?.()
      if (event.data?.type === 'nexus-help-topic' && catalog?.topics.some(row => row.id === event.data.id)) setSelected(event.data.id)
    }
    window.addEventListener('message', changed)
    return () => window.removeEventListener('message', changed)
  }, [catalog, onClose])
  const knownTopic = catalog?.topics.find(row => row.id === selected)
  const current = knownTopic ?? catalog?.topics.find(row => row.id === helpTopics.navigation) ?? catalog?.topics[0]
  return { guideFrame, catalog, current, knownTopic, error, setSelected, retry: () => setRetry(value => value + 1) }
}

function HelpWindow({ requestedTopic, trigger, onClose }: { requestedTopic: string; trigger: HTMLElement | null; onClose: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null)
  const returnFocus = useRef<HTMLElement | null>(null)
  const titleId = useId()
  const searchId = useId()
  const [search, setSearch] = useState('')
  const { guideFrame, catalog, current, knownTopic, error, setSelected, retry } = useGuideContent(requestedTopic)
  useEffect(() => {
    // Retain the original trigger across StrictMode's effect setup/cleanup replay.
    const focus = returnFocus.current ?? trigger ?? (document.activeElement instanceof HTMLElement ? document.activeElement : null)
    returnFocus.current = focus
    dialog.current?.showModal()
    return () => { if (focus?.isConnected) focus.focus({ preventScroll: true }) }
  }, [])
  useEffect(() => { setSearch('') }, [requestedTopic])
  const matches = catalog ? matchingGuideTopics(catalog.topics, search) : []
  return <dialog ref={dialog} className="nexus-help-dialog" aria-labelledby={titleId}
    onKeyDown={event => { if (event.key === 'Escape') event.stopPropagation() }}
    onCancel={event => { event.preventDefault(); event.stopPropagation(); onClose() }}>
    <header><div><h2 id={titleId}>User Guide</h2><p>{catalog?.draft ? 'Working draft · ' : ''}Help for the current screen and controls</p></div><Button variant="ghost" size="small" aria-label="Close help" icon={<X size={18} />} onClick={onClose} /></header>
    {error ? <div className="nexus-help-error" role="alert"><p>{error}</p><Button variant="secondary" onClick={retry}>Retry</Button></div>
      : !catalog ? <p className="nexus-help-loading" role="status">Loading the User Guide…</p>
      : <div className="nexus-help-body">
        <nav aria-label="User Guide topics"><label htmlFor={searchId}>Find a topic</label><input id={searchId} type="search" value={search} onChange={event => setSearch(event.target.value)} />
          <div className="nexus-help-topic-list">{matches.map(row => <button type="button" key={row.id} aria-current={current?.id === row.id ? 'page' : undefined}
            onClick={() => setSelected(row.id)}><small>{row.chapter}</small><span>{row.title}</span></button>)}
            {!matches.length ? <p role="status">No matching topics. Try a shorter search.</p> : null}</div>
        </nav>
        <div className="nexus-help-content">
          {!knownTopic ? <p role="status">Specific guidance is not available yet. Showing guide navigation.</p> : null}
          {current ? <iframe ref={guideFrame} title={`User Guide: ${current.title}`} src={guideTopicUrl(current.id, true)} sandbox="allow-scripts" /> : null}
        </div>
      </div>}
    <footer><span><BookOpen size={15} aria-hidden="true" />{catalog ? `Guide updated ${catalog.updated}` : 'Nexus staff guide'} · F1 on linked controls</span>
      <a className="ui-button ui-button--secondary ui-button--small" href={guideTopicUrl(current?.id ?? requestedTopic)} target="_blank" rel="noopener noreferrer"><ExternalLink size={16} aria-hidden="true" />Open full guide</a>
      <a className="ui-button ui-button--secondary ui-button--small" href="/api/help/user-guide.pdf" target="_blank" rel="noopener noreferrer"><Download size={16} aria-hidden="true" />Printable PDF</a>
      <Button variant="secondary" size="small" onClick={onClose}>Close</Button></footer>
  </dialog>
}

function activeHelpHost(): HTMLElement {
  // Stay within a native modal's inert boundary when helping inside a form.
  // The manual popover still paints above that form without blocking it.
  return [...document.querySelectorAll<HTMLDialogElement>('dialog[open]')].filter(element => element.matches(':modal')).at(-1)
    ?? [...document.querySelectorAll<HTMLElement>('[role="dialog"][aria-modal="true"]')].at(-1) ?? document.body
}

function FloatingContextHelp({ requestedTopic, trigger, requestId, onClose, onGuide }: {
  requestedTopic: string; trigger: HTMLElement | null; requestId: number; onClose: () => void; onGuide: (topic: string) => void
}) {
  const panel = useRef<HTMLDivElement>(null)
  const titleId = useId()
  const [host, setHost] = useState(activeHelpHost)
  const [side, setSide] = useState<HelpSide>(() => contextHelpPlacement({ width: window.innerWidth, height: window.innerHeight }, trigger?.getBoundingClientRect()).side)
  const [placement, setPlacement] = useState(() => contextHelpPlacement({ width: window.innerWidth, height: window.innerHeight }, trigger?.getBoundingClientRect()))
  const close = useCallback(() => {
    if (panel.current?.contains(document.activeElement) && trigger?.isConnected) trigger.focus({ preventScroll: true })
    onClose()
  }, [onClose, trigger])
  const { guideFrame, catalog, current, knownTopic, error, retry } = useGuideContent(requestedTopic, close)
  const supportsPopover = typeof HTMLElement.prototype.showPopover === 'function'
  useLayoutEffect(() => { setSide(contextHelpPlacement({ width: window.innerWidth, height: window.innerHeight }, trigger?.getBoundingClientRect()).side) }, [requestedTopic, trigger])
  useLayoutEffect(() => {
    const workspace = document.querySelector<HTMLElement>('.hd-workspace')
    const place = () => {
      const rail = [...document.querySelectorAll<HTMLElement>('.hd-filter-rail')].map(element => element.getBoundingClientRect()).find(bounds => bounds.width > 0)
      const body = workspace && [...workspace.children].find((element): element is HTMLElement => element instanceof HTMLElement
        && !element.matches('.hd-workspace__header') && element.getBoundingClientRect().height > 0
        && !['absolute', 'fixed'].includes(getComputedStyle(element).position))
      const bounds = body?.getBoundingClientRect()
      const padding = body ? getComputedStyle(body) : undefined
      const bodyBounds = bounds && { top: bounds.top + (parseFloat(padding?.paddingTop ?? '0') || 0),
        bottom: bounds.bottom - (parseFloat(padding?.paddingBottom ?? '0') || 0),
        left: bounds.left + (parseFloat(padding?.paddingLeft ?? '0') || 0),
        right: bounds.right - (parseFloat(padding?.paddingRight ?? '0') || 0) }
      setPlacement(contextHelpPlacement({ width: window.visualViewport?.width ?? window.innerWidth, height: window.visualViewport?.height ?? window.innerHeight },
        trigger?.isConnected ? trigger.getBoundingClientRect() : undefined, rail?.width, side, bodyBounds))
    }
    const resize = new ResizeObserver(place)
    const observeBody = () => {
      resize.disconnect()
      if (workspace) {
        resize.observe(workspace)
        for (const child of workspace.children) resize.observe(child)
      }
      place()
    }
    const changes = new MutationObserver(observeBody)
    if (workspace) changes.observe(workspace, { childList: true })
    observeBody()
    window.addEventListener('resize', place)
    window.visualViewport?.addEventListener('resize', place)
    return () => { resize.disconnect(); changes.disconnect(); window.removeEventListener('resize', place); window.visualViewport?.removeEventListener('resize', place) }
  }, [trigger, side, host])
  useEffect(() => {
    const observer = new MutationObserver(() => setHost(previous => { const next = activeHelpHost(); return previous === next ? previous : next }))
    observer.observe(document.body, { childList: true, subtree: true, attributes: true, attributeFilter: ['open', 'aria-modal'] })
    return () => observer.disconnect()
  }, [])
  useLayoutEffect(() => {
    const element = panel.current
    // Native dialogs can dismiss a popover without changing React state.
    // An explicit Help request must reopen it even for the same topic/host.
    if (supportsPopover) element?.showPopover()
    return () => { if (supportsPopover && element?.matches(':popover-open')) element.hidePopover() }
  }, [host, supportsPopover, requestId])
  return createPortal(<div ref={panel} id="nexus-context-help-panel" role="region" aria-labelledby={titleId} tabIndex={-1}
    popover={supportsPopover ? 'manual' : undefined} className="nexus-context-help-panel" data-side={placement.side}
    style={{ left: placement.left, top: placement.top, width: placement.width, height: placement.height }}
    onPointerDown={event => { if (!(event.target instanceof Element) || !event.target.closest('button,a,input,iframe')) panel.current?.focus({ preventScroll: true }) }}
    onKeyDown={event => {
      if (event.key === 'Escape') { event.preventDefault(); event.stopPropagation(); close() }
      // Portalled React events do not pass through the form's focus trap.
      // Keep its keyboard boundary intact when leaving the last help action.
      if (event.key === 'Tab' && host !== document.body) {
        const controls = [...host.querySelectorAll<HTMLElement>('a[href],button:not(:disabled),input:not(:disabled),select:not(:disabled),textarea:not(:disabled),iframe,[tabindex]:not([tabindex="-1"])')]
          .filter(element => element.getClientRects().length > 0)
        const edge = event.shiftKey ? controls[0] : controls.at(-1)
        if (document.activeElement === edge) {
          event.preventDefault()
          const next = event.shiftKey ? controls.at(-1) : controls[0]
          next?.focus()
        }
      }
    }}>
    <header><h2 id={titleId}>Context help</h2><div>
      <Button variant="ghost" size="small" aria-label={`Move help to ${placement.side === 'left' ? 'right' : 'left'}`} title="Move help to the other side"
        icon={<ArrowLeftRight size={16} />} onClick={() => setSide(placement.side === 'left' ? 'right' : 'left')} />
      <Button variant="ghost" size="small" aria-label="Close help" icon={<X size={18} />} onClick={close} />
    </div></header>
    {error ? <div className="nexus-help-error" role="alert"><p>{error}</p><Button variant="secondary" onClick={retry}>Retry</Button></div>
      : !catalog ? <p className="nexus-help-loading" role="status">Loading help…</p>
      : <div className="nexus-help-content">
        {!knownTopic ? <p role="status">Specific guidance is not available yet. Showing guide navigation.</p> : null}
        {current ? <iframe ref={guideFrame} title={`Context help: ${current.title}`} src={guideTopicUrl(current.id, true, true)} sandbox="allow-scripts" /> : null}
      </div>}
    <footer><span>{catalog?.draft ? 'Working draft · ' : ''}Keep working with help open</span>
      <Button variant="secondary" size="small" icon={<BookOpen size={15} />} onClick={() => onGuide(current?.id ?? requestedTopic)}>Open guide</Button>
    </footer>
  </div>, host)
}
