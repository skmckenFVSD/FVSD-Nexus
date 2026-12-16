import { useEffect, useState } from 'react'
import { Download, FileText, RefreshCw } from 'lucide-react'
import { Button } from './components/ui'

export function ScreenerReportPdfPreview({ resultToken, studentIds = [], schoolYear, summary, reportKind = 'report-card' }: {
  resultToken: string; studentIds?: string[]; schoolYear: string; summary: string; reportKind?: 'report-card' | 'completions'
}) {
  const [state, setState] = useState<{ kind: 'loading' | 'ready' | 'error'; url?: string; message?: string }>({ kind: 'loading' })
  const [retry, setRetry] = useState(0)
  const idsKey = JSON.stringify(studentIds)
  useEffect(() => {
    const controller = new AbortController(); let objectUrl: string | undefined
    setState({ kind: 'loading' })
    // Recompose from the authorized result snapshot; no assessment data is re-read.
    const timer = window.setTimeout(() => void (async () => {
      try {
        const response = await fetch(`/api/class-assignments/${reportKind}/pdf`, { method: 'POST', credentials: 'include', cache: 'no-store', redirect: 'manual',
          headers: { 'Content-Type': 'application/json' }, signal: controller.signal, body: JSON.stringify(reportKind === 'completions' ? { resultToken } : { resultToken, studentIds: JSON.parse(idsKey) }) })
        if (response.type === 'opaqueredirect' || response.status === 401) throw new Error('Reconnect your Microsoft session before previewing this report.')
        if (!response.ok) { const problem = await response.json().catch(() => null); throw new Error(problem?.title ?? 'The report PDF could not be prepared.') }
        if (!response.headers.get('content-type')?.includes('application/pdf')) throw new Error('The report PDF could not be loaded. Please reconnect your Microsoft session.')
        const content = await response.blob()
        if (controller.signal.aborted) return
        objectUrl = URL.createObjectURL(content); setState({ kind: 'ready', url: objectUrl })
      } catch (error) { if (!controller.signal.aborted) setState({ kind: 'error', message: error instanceof Error ? error.message : 'The report PDF could not be prepared.' }) }
    })(), 200)
    return () => { window.clearTimeout(timer); controller.abort(); if (objectUrl) URL.revokeObjectURL(objectUrl) }
  }, [resultToken, idsKey, retry, reportKind])
  const download = () => {
    if (!state.url) return
    const link = document.createElement('a'); link.href = state.url
    link.download = `${reportKind}-${schoolYear.replace(/\D+/g, '-').replace(/^-|-$/g, '')}.pdf`
    document.body.append(link); link.click(); link.remove()
  }
  return <>
    <div className="class-reporting-preview__document">
      {state.kind === 'ready' ? <iframe title={reportKind === 'completions' ? 'Assessment completions PDF preview' : 'Student report card PDF preview'} src={state.url} />
        : <div className="class-reporting-preview__empty" role={state.kind === 'error' ? 'alert' : 'status'}>
          {state.kind === 'loading' ? <RefreshCw size={28} aria-hidden="true" /> : <FileText size={28} aria-hidden="true" />}
          <strong>{state.kind === 'loading' ? 'Preparing PDF preview…' : state.message}</strong>
          {state.kind === 'error' ? <Button variant="secondary" onClick={() => setRetry(value => value + 1)}>Retry preview</Button> : null}
        </div>}
    </div>
    <footer className="class-reporting-preview__footer"><span>{summary}</span>
      <Button variant="secondary" disabled={state.kind !== 'ready'} icon={<Download size={16} aria-hidden="true" />} onClick={download}>Download PDF</Button>
    </footer>
  </>
}
