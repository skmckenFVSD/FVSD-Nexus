import { useEffect, useId, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { Eye, PencilLine, Plus, Printer, RefreshCw, Save, X } from 'lucide-react'
import { Button } from './components/ui'
import { WritingReview } from './GoalWritingReview'
import { buildStrengthWritingPrompt } from './strengthCopilotPrompt'
import './StudentPlanStrengths.css'

type Strength = { id: string; description: string; date: string | null; includeInExport: boolean; addedBy: string; createdOn: string | null; statusLabel: string; editable: boolean; eTag: string | null }
type StrengthsResponse = { planId: string; schoolYear: string; canEdit: boolean; strengths: Strength[] }
type StrengthInput = { description: string; date: string | null; includeInExport: boolean }

function plainText(value: string) {
  if (!/<[a-z!][^>]*>/i.test(value)) return value.trim()
  const document = new DOMParser().parseFromString(value, 'text/html')
  document.querySelectorAll('script,style').forEach(node => node.remove())
  document.querySelectorAll('br').forEach(node => node.replaceWith('\n'))
  document.querySelectorAll('p,div,li').forEach(node => node.append('\n'))
  return (document.body.textContent ?? '').replaceAll('\u00a0', ' ').trim()
}
function dateLabel(date: string | null) {
  if (!date) return 'Not recorded'
  const parsed = new Date(`${date.slice(0, 10)}T12:00:00`)
  return Number.isNaN(parsed.getTime()) ? 'Not recorded' : new Intl.DateTimeFormat('en-CA', { month: 'short', day: 'numeric', year: 'numeric' }).format(parsed)
}
function today() {
  const now = new Date()
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`
}
async function requestError(response: Response) {
  try { const problem = await response.json() as { title?: string }; return problem.title || `Request failed (${response.status}).` }
  catch { return `Request failed (${response.status}).` }
}

export function StudentPlanStrengths({ baseUrl }: { baseUrl: string }) {
  const [response, setResponse] = useState<StrengthsResponse | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [reload, setReload] = useState(0)
  const [notice, setNotice] = useState('')
  const [editor, setEditor] = useState<{ strength: Strength | null; readOnly: boolean } | null>(null)
  const addButton = useRef<HTMLButtonElement>(null)
  const trigger = useRef<HTMLButtonElement | null>(null)
  useEffect(() => {
    const controller = new AbortController()
    setLoading(true); setError('')
    fetch(`${baseUrl}/strengths`, { credentials: 'include', signal: controller.signal })
      .then(async result => { if (!result.ok) throw new Error(await requestError(result)); const data = await result.json() as StrengthsResponse; if (!controller.signal.aborted) setResponse(data) })
      .catch(cause => { if (!controller.signal.aborted) setError(cause instanceof Error ? cause.message : 'Strengths could not be loaded.') })
      .finally(() => { if (!controller.signal.aborted) setLoading(false) })
    return () => controller.abort()
  }, [baseUrl, reload])
  function close() { setEditor(null); requestAnimationFrame(() => (trigger.current?.isConnected ? trigger.current : addButton.current)?.focus({ preventScroll: true })) }
  function open(strength: Strength | null, readOnly: boolean, button: HTMLButtonElement) { trigger.current = button; setEditor({ strength, readOnly }) }
  async function save(input: StrengthInput) {
    const strength = editor?.strength
    const result = await fetch(`${baseUrl}/strengths${strength ? `/${strength.id}` : ''}`, {
      method: strength ? 'PATCH' : 'POST', credentials: 'include',
      headers: { 'Content-Type': 'application/json', ...(strength?.eTag ? { 'If-Match': strength.eTag } : {}) }, body: JSON.stringify(input),
    })
    if (!result.ok) throw new Error(await requestError(result))
    setResponse(await result.json() as StrengthsResponse); setNotice(strength ? 'Strength updated.' : 'Strength added.'); close()
  }
  return <div className="ipp-module-document-body ipp-strengths-document" aria-busy={loading}>
    <div className="ipp-strengths-toolbar"><span>{response ? `${response.strengths.length} ${response.strengths.length === 1 ? 'strength' : 'strengths'}` : ''}</span><div>
      <Button variant="secondary" size="small" icon={<RefreshCw size={16} />} disabled={loading} onClick={() => setReload(value => value + 1)}>Refresh</Button>
      <Button ref={addButton} variant="primary" size="small" icon={<Plus size={16} />} disabled={loading || !response?.canEdit || Boolean(error)} onClick={event => open(null, false, event.currentTarget)}>Add strength</Button>
    </div></div>
    {notice ? <p role="status" className="ipp-strengths-notice">{notice}</p> : null}
    {error ? <div className="error-banner" role="alert">{error}</div> : null}
    {loading && !response ? <p role="status">Loading strengths…</p> : response && !error ? <>
      {!response.strengths.length ? <div className="ipp-strengths-empty">No strengths have been recorded. Add the student's strengths, interests and successful learning conditions.</div> : null}
      <div className="ipp-strengths-grid">{response.strengths.map((strength, index) => <section key={strength.id} className="ipp-strength-card" data-export={strength.includeInExport}>
        <header><h3>Strength {index + 1}</h3><span>{dateLabel(strength.date)}</span></header>
        <div className="ipp-strength-card-body"><span className={`ipp-strength-export ${strength.includeInExport ? 'included' : ''}`}><Printer size={14} aria-hidden="true" />{strength.includeInExport ? 'Included in export' : 'Not included in export'}</span>
          <p className="ipp-strength-comments">{plainText(strength.description) || 'No comments recorded.'}</p>
        </div>
        <footer><div><span>Added by <strong>{strength.addedBy}</strong></span><span>Created {dateLabel(strength.createdOn)} · {strength.statusLabel}</span></div><div className="ipp-strength-actions">
          <Button variant="secondary" size="small" icon={<Eye size={16} />} onClick={event => open(strength, true, event.currentTarget)}>View</Button>
          {response.canEdit && strength.editable ? <Button variant="secondary" size="small" icon={<PencilLine size={16} />} disabled={!strength.eTag || loading} onClick={event => open(strength, false, event.currentTarget)}>Edit</Button> : null}
        </div></footer>
      </section>)}</div>
    </> : null}
    {editor ? <StrengthEditor key={editor.strength?.id ?? 'new'} strength={editor.strength} readOnly={editor.readOnly} onClose={close} onSave={save} /> : null}
  </div>
}

function StrengthEditor({ strength, readOnly, onClose, onSave }: { strength: Strength | null; readOnly: boolean; onClose: () => void; onSave: (input: StrengthInput) => Promise<void> }) {
  const dialog = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  const [description, setDescription] = useState(plainText(strength?.description ?? ''))
  const [date, setDate] = useState(strength ? strength.date?.slice(0, 10) ?? '' : today())
  const [includeInExport, setIncludeInExport] = useState(strength?.includeInExport ?? true)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [discard, setDiscard] = useState(false)
  const initial = useRef({ description, date, includeInExport })
  const dirty = JSON.stringify(initial.current) !== JSON.stringify({ description, date, includeInExport })
  useEffect(() => { dialog.current?.showModal() }, [])
  function close() { if (!busy) { if (!readOnly && dirty) setDiscard(true); else onClose() } }
  async function submit(event: FormEvent) {
    event.preventDefault(); if (busy || readOnly) return
    setBusy(true); setError('')
    try { await onSave({ description, date: date || null, includeInExport }) }
    catch (cause) { setError(cause instanceof Error ? cause.message : 'The strength could not be saved.'); setBusy(false) }
  }
  return <dialog ref={dialog} className="ipp-attendance-dialog ipp-strength-dialog" aria-labelledby={titleId} onCancel={event => { event.preventDefault(); close() }}>
    <form onSubmit={event => void submit(event)}>
      <header><div><span>Strengths</span><h2 id={titleId}>{readOnly ? 'View strength' : strength ? 'Update strength' : 'Add strength'}</h2></div><Button variant="ghost" size="small" type="button" className="ipp-button-on-dark" aria-label="Close strength form" disabled={busy} onClick={close}><X size={16} /></Button></header>
      <div className="ipp-attendance-dialog-body ipp-strength-form">
        {error ? <div className="error-banner" role="alert">{error}</div> : null}
        {discard ? <section className="ipp-strength-discard" aria-label="Unsaved changes"><p>Discard your unsaved changes?</p><Button variant="secondary" size="small" type="button" onClick={() => setDiscard(false)}>Keep editing</Button><Button variant="danger-soft" size="small" type="button" onClick={onClose}>Discard changes</Button></section> : null}
        <label><span>Section</span><input value="Strengths" disabled /></label>
        <label><span>Comments</span><textarea autoFocus={!readOnly} rows={7} maxLength={4000} value={description} readOnly={readOnly} disabled={busy} onChange={event => setDescription(event.target.value)} /></label>
        {!readOnly ? <WritingReview prompt={buildStrengthWritingPrompt(description)} disabled={busy || discard} canReview={Boolean(description.trim())} label="Strength writing support" description="Get a supportive alternative for the strength statement while keeping your observations and meaning." saveInstruction="Review the suggestion and paste your chosen wording into Comments, then save the strength." /> : null}
        <div className="ipp-strength-form-row"><label><span>Date added</span><input type="date" value={date} readOnly={readOnly} disabled={busy} onChange={event => setDate(event.target.value)} /></label><label><span>Include in export</span><select value={includeInExport ? 'yes' : 'no'} disabled={readOnly || busy} required onChange={event => setIncludeInExport(event.target.value === 'yes')}><option value="yes">Yes</option><option value="no">No</option></select></label></div>
        {readOnly && strength ? <p className="ipp-strength-readonly">Added by {strength.addedBy} · {strength.statusLabel}</p> : null}
      </div>
      <footer><Button variant="secondary" size="small" type="button" disabled={busy} onClick={close}>{readOnly ? 'Close' : 'Cancel'}</Button>{!readOnly ? <Button variant="primary" size="small" type="submit" icon={<Save size={16} />} disabled={busy || discard}>{busy ? 'Saving…' : 'Save strength'}</Button> : null}</footer>
    </form>
  </dialog>
}
