import { useEffect, useId, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { ChevronDown, ChevronRight, Eye, PencilLine, Plus, RefreshCw, Save, X } from 'lucide-react'
import { Button } from './components/ui'
import { RichTextEditor, RichTextView } from './components/RichTextEditor'
import './StudentPlanBehaviourPlans.css'

const fields = [
  ['areasOfSuccess', 'Areas of success'],
  ['strategiesThatWorkedWell', 'Strategies that worked well'],
  ['goalsAndObjectivesRequiringOngoingSupport', 'Goals and objectives requiring ongoing support'],
  ['behaviourIssues', 'Behaviour issues'],
  ['behaviourStrategiesAttemptedAndEffective', 'Behaviour strategies attempted and effective'],
  ['recommendations', 'Recommendations'],
  ['transitionPlan', 'Transition plan'],
] as const
type Field = typeof fields[number][0]
type Values = Record<Field, string>
type Reflection = Values & { id: string; name: string; planId: string; isActive: boolean; eTag: string | null }
type ResponseData = { planId: string; schoolYear: string; canEdit: boolean; records: Reflection[] }
type Input = Values & { id?: string; eTag?: string | null }
async function requestError(response: Response) {
  try { const data = await response.json() as { title?: string }; return data.title || `Request failed (${response.status}).` }
  catch { return `Request failed (${response.status}).` }
}

export function StudentPlanReflectionTransition({ baseUrl }: { baseUrl: string }) {
  const [response, setResponse] = useState<ResponseData | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [reload, setReload] = useState(0)
  const [editor, setEditor] = useState<{ record: Reflection | null; readOnly: boolean } | null>(null)
  const trigger = useRef<HTMLButtonElement | null>(null)
  const refreshButton = useRef<HTMLButtonElement>(null)
  useEffect(() => {
    const controller = new AbortController()
    setLoading(true); setError('')
    fetch(`${baseUrl}/reflection-transition`, { credentials: 'include', signal: controller.signal })
      .then(async result => { if (!result.ok) throw new Error(await requestError(result)); const data = await result.json() as ResponseData; if (!controller.signal.aborted) setResponse(data) })
      .catch(cause => { if (!controller.signal.aborted) setError(cause instanceof Error ? cause.message : 'Reflection and Transition could not be loaded.') })
      .finally(() => { if (!controller.signal.aborted) setLoading(false) })
    return () => controller.abort()
  }, [baseUrl, reload])
  function open(record: Reflection | null, readOnly: boolean, button: HTMLButtonElement) { trigger.current = button; setEditor({ record, readOnly }) }
  function close() { setEditor(null); requestAnimationFrame(() => (trigger.current?.isConnected ? trigger.current : refreshButton.current)?.focus({ preventScroll: true })) }
  async function save(input: Input) {
    const result = await fetch(`${baseUrl}/reflection-transition/changes`, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(input) })
    if (!result.ok) {
      // Another user may have created the sole plan while this Add dialog was open.
      if (result.status === 409) setReload(value => value + 1)
      throw new Error(await requestError(result))
    }
    setResponse(await result.json() as ResponseData); close()
  }
  return <div className="ipp-module-document-body ipp-behaviour-document" aria-busy={loading}>
    <div className="ipp-behaviour-toolbar ipp-reflection-toolbar"><div>
      <Button ref={refreshButton} variant="secondary" size="small" icon={<RefreshCw size={16} />} disabled={loading} onClick={() => setReload(value => value + 1)}>Refresh</Button>
      {response?.canEdit && response.records.length === 0 && !error ? <Button variant="primary" size="small" icon={<Plus size={16} />} disabled={loading} onClick={event => open(null, false, event.currentTarget)}>Add Reflection and Transition Plan</Button> : null}
    </div></div>
    {error ? <div className="error-banner" role="alert">{error}</div> : null}
    {loading && !response ? <p role="status">Loading Reflection and Transition…</p> : response && !error ? <>
      {!response.canEdit ? <p className="ipp-behaviour-muted">Previous school-year plans are available to view.</p> : null}
      {!response.records.length ? <p className="ipp-behaviour-empty">No Reflection and Transition Plan has been recorded for this IPP.</p> : null}
      {response.records.length > 1 ? <p role="alert" className="error-banner">Multiple existing records are attached to this IPP. An administrator should review them before another plan is added.</p> : null}
      <div className="ipp-behaviour-list">{response.records.map(record => <section key={record.id} className="ipp-behaviour-card">
        <header><h3>Reflection and Transition Plan{!record.isActive ? ' (inactive)' : ''}</h3><div>
          <Button variant="secondary" size="small" icon={<Eye size={16} />} disabled={loading} onClick={event => open(record, true, event.currentTarget)}>View</Button>
          {response.canEdit && record.isActive ? <Button variant="secondary" size="small" icon={<PencilLine size={16} />} disabled={loading || !record.eTag} onClick={event => open(record, false, event.currentTarget)}>Edit</Button> : null}
        </div></header>
      </section>)}</div>
    </> : null}
    {editor ? <ReflectionEditor record={editor.record} readOnly={editor.readOnly} onClose={close} onSave={save} /> : null}
  </div>
}

function ReflectionEditor({ record, readOnly, onClose, onSave }: { record: Reflection | null; readOnly: boolean; onClose: () => void; onSave: (input: Input) => Promise<void> }) {
  const dialog = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  const [values, setValues] = useState<Values>(() => Object.fromEntries(fields.map(([name]) => [name, record?.[name] ?? ''])) as Values)
  const [expanded, setExpanded] = useState<Set<Field>>(() => new Set())
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [discard, setDiscard] = useState(false)
  const initial = useRef(JSON.stringify(values))
  const dirty = initial.current !== JSON.stringify(values)
  useEffect(() => { dialog.current?.showModal() }, [])
  function close() { if (!busy) { if (!readOnly && dirty) setDiscard(true); else onClose() } }
  async function submit(event: FormEvent) {
    event.preventDefault(); if (busy || readOnly || discard) return
    const oversized = fields.find(([name]) => values[name].length > 10000)
    if (oversized) { setExpanded(current => new Set(current).add(oversized[0])); setError(`${oversized[1]} cannot exceed 10,000 characters, including formatting.`); return }
    setBusy(true); setError('')
    try { await onSave({ ...values, ...(record ? { id: record.id, eTag: record.eTag } : {}) }) }
    catch (cause) { setError(cause instanceof Error ? cause.message : 'The Reflection and Transition Plan could not be saved.'); setBusy(false) }
  }
  return <dialog ref={dialog} className="ipp-attendance-dialog ipp-behaviour-dialog" aria-labelledby={titleId} onCancel={event => { event.preventDefault(); close() }}>
    <form onSubmit={event => void submit(event)}>
      <header><div><span>Reflection and Transition</span><h2 id={titleId}>{readOnly ? 'View' : record ? 'Update' : 'Add'} Reflection and Transition Plan</h2></div><Button variant="ghost" size="small" className="ipp-button-on-dark" aria-label="Close Reflection and Transition Plan" disabled={busy} onClick={close}><X size={16} /></Button></header>
      <div className="ipp-attendance-dialog-body ipp-behaviour-form">
        {error ? <div className="error-banner" role="alert">{error}</div> : null}
        {discard ? <section className="ipp-behaviour-discard"><p>Discard your unsaved changes?</p><Button variant="secondary" size="small" onClick={() => setDiscard(false)}>Keep editing</Button><Button variant="danger-soft" size="small" onClick={onClose}>Discard changes</Button></section> : null}
        <div className="ipp-behaviour-sections">{fields.map(([name, label]) => {
          const open = expanded.has(name), regionId = `${titleId}-${name}`
          return <section key={name} className="ipp-behaviour-section">
            <h3><button type="button" aria-expanded={open} aria-controls={regionId} disabled={busy || discard} onClick={() => setExpanded(current => { const next = new Set(current); if (next.has(name)) next.delete(name); else next.add(name); return next })}>
              {open ? <ChevronDown size={18} aria-hidden="true" /> : <ChevronRight size={18} aria-hidden="true" />}<span>{label}</span>
            </button></h3>
            <div id={regionId} hidden={!open} className="ipp-behaviour-section-body">{open ? readOnly ? <RichTextView value={values[name]} /> : <RichTextEditor label={label} value={values[name]} disabled={busy || discard} onChange={value => setValues(current => ({ ...current, [name]: value }))} /> : null}</div>
          </section>
        })}</div>
      </div>
      <footer><Button variant="secondary" size="small" disabled={busy} onClick={close}>{readOnly ? 'Close' : 'Cancel'}</Button>{!readOnly ? <Button type="submit" variant="primary" size="small" icon={<Save size={16} />} disabled={busy || discard}>{busy ? 'Saving…' : 'Save Reflection and Transition Plan'}</Button> : null}</footer>
    </form>
  </dialog>
}
