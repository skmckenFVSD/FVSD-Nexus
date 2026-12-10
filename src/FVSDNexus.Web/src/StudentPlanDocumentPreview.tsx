import { useEffect, useState } from 'react'
import { CircleAlert, FileText, RefreshCw, X } from 'lucide-react'
import { Button } from './components/ui'

type Props = {
  id: string
  endpoint: string
  planVersion: string
  excludedModuleIds: string[]
  notesAfterSectionModuleIds: string[]
  onClose?: () => void
  embedded?: boolean
  previewEnabled?: boolean
  compressed?: boolean
  openingPageOnly?: boolean
  pageBreakOverrides?: Record<string, boolean>
  detailsOverrides?: Record<string, boolean>
  builderPreview?: boolean
}
type PreviewState =
  | { kind: 'loading' }
  | { kind: 'unavailable' }
  | { kind: 'empty' }
  | { kind: 'error'; message: string }
  | { kind: 'ready'; url: string; previewScope: string | null }

export function StudentPlanDocumentPreview({ id, endpoint, planVersion, excludedModuleIds, notesAfterSectionModuleIds, onClose, embedded = false, previewEnabled = true, compressed = false, openingPageOnly = false, pageBreakOverrides = {}, detailsOverrides = {}, builderPreview = false }: Props) {
  const [state, setState] = useState<PreviewState>({ kind: 'loading' })
  const [refresh, setRefresh] = useState(0)
  const requestBody = JSON.stringify({ excludedModuleIds, notesAfterSectionModuleIds, compressed, openingPageOnly, pageBreakOverrides, detailsOverrides, builderPreview })

  useEffect(() => {
    if (!previewEnabled) {
      setState({ kind: 'empty' })
      return
    }
    const controller = new AbortController()
    let objectUrl: string | undefined
    setState({ kind: 'loading' })
    void (async () => {
      try {
        const response = await fetch(endpoint, {
          method: 'POST', credentials: 'include', cache: 'no-store', signal: controller.signal,
          headers: { 'Content-Type': 'application/json', 'If-Match': planVersion }, body: requestBody,
        })
        if (response.redirected || response.status === 401) throw new Error('Sign in again to preview this plan.')
        if (!response.ok) {
          const problem = await response.json().catch(() => null) as { code?: string; title?: string } | null
          if (controller.signal.aborted) return
          if (response.status === 503 && problem?.code === 'document_preview_unavailable') {
            setState({ kind: 'unavailable' })
            return
          }
          throw new Error(problem?.title ?? 'The document preview could not be loaded. Please try again.')
        }
        if (!response.headers.get('content-type')?.includes('application/pdf'))
          throw new Error('The document preview could not be loaded. Please try again.')
        const pdf = await response.blob()
        if (controller.signal.aborted) return
        objectUrl = URL.createObjectURL(pdf)
        setState({ kind: 'ready', url: objectUrl, previewScope: response.headers.get('X-Nexus-Preview-Scope') })
      } catch (error) {
        if (!controller.signal.aborted) setState({ kind: 'error', message: error instanceof Error ? error.message : 'The document preview could not be loaded.' })
      }
    })()
    return () => { controller.abort(); if (objectUrl) URL.revokeObjectURL(objectUrl) }
  }, [endpoint, planVersion, requestBody, refresh, previewEnabled])

  return <aside id={id} className="ipp-documents-panel ipp-no-print" aria-label="Document preview">
    <header>
      <div><span>Current saved plan</span><h3>{embedded ? 'PDF Preview' : 'Preview document'}</h3></div>
      {!embedded && onClose ? <Button variant="ghost" size="small" aria-label="Close document preview" icon={<X size={16} aria-hidden="true" />} onClick={onClose} /> : null}
    </header>
    <div className="ipp-documents-panel-body">
      {state.kind === 'ready' ? <div className="ipp-document-viewer">
        <div className="ipp-document-viewer-toolbar"><span>{state.previewScope === 'opening-page' ? 'Opening-page preview · Remaining modules are not included yet' : state.previewScope === 'builder-preview' ? 'Builder preview · Remaining section builders are being added' : 'PDF preview · not saved as an export'}</span></div>
        <iframe src={state.url} title="Current student plan PDF preview" />
      </div> : <div className="ipp-documents-state" role={state.kind === 'error' ? 'alert' : 'status'}>
        {state.kind === 'loading' ? <RefreshCw size={24} className="spin" aria-hidden="true" /> : state.kind === 'error' ? <CircleAlert size={24} aria-hidden="true" /> : <FileText size={24} aria-hidden="true" />}
        <strong>{state.kind === 'loading' ? 'Preparing PDF preview…' : state.kind === 'unavailable' ? 'PDF preview is not available yet.' : state.kind === 'empty' ? 'Choose a module to include.' : state.message}</strong>
        <span>{state.kind === 'unavailable' ? 'Please try again later.' : state.kind === 'empty' ? 'Use a printer control to include a module in this PDF.' : state.kind === 'loading' ? 'Using the saved plan and selected export modules.' : 'Refresh the preview after resolving the issue.'}</span>
      </div>}
    </div>
    <footer>
      <Button variant="secondary" size="small" disabled={state.kind === 'loading' || !previewEnabled} icon={<RefreshCw size={16} aria-hidden="true" />} onClick={() => setRefresh(value => value + 1)}>Refresh preview</Button>
      {!embedded && onClose ? <Button variant="secondary" size="small" onClick={onClose}>Close</Button> : null}
    </footer>
  </aside>
}
