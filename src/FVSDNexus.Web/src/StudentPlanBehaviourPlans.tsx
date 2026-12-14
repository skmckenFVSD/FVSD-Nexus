import { useEffect, useId, useRef, useState } from 'react'
import type { FormEvent, RefObject } from 'react'
import { ChevronDown, ChevronRight, ChevronUp, Eye, PencilLine, Plus, RefreshCw, Save, Trash2, X } from 'lucide-react'
import { Button } from './components/ui'
import { RichTextEditor, RichTextView } from './components/RichTextEditor'
import './StudentPlanBehaviourPlans.css'

type CrisisPlan = { id: string; name: string; addedOrder: number; sortOrder: number; behaviour: string; trigger: string; effectiveStrategy: string; effectiveConsequences: string; eTag: string | null }
const crisisFields = [['behaviour', 'Behaviour'], ['trigger', 'Trigger'], ['effectiveStrategy', 'Effective strategy'], ['effectiveConsequences', 'Effective consequences']] as const
type CrisisValues = Record<typeof crisisFields[number][0], string>
type CrisisChange = { operation: 'create' | 'update' | 'delete' | 'order'; id?: string; eTag?: string | null; entry?: CrisisValues; order?: { id: string; eTag: string | null }[] }
const crisisLabel = (plan: CrisisPlan) => `Plan Item ${String(plan.addedOrder).padStart(2, '0')}`
const planItemCount = (count: number) => `${count} ${count === 1 ? 'Plan Item' : 'Plan Items'}`
const fields = [
  ['keyUnderstandings', 'Key Understandings'],
  ['antecedentEvents', 'Antecedent Events'],
  ['warningSigns', 'Warning Signs'],
  ['encouragementOfAppropriateStrategies', 'Encouragement of Appropriate Strategies'],
  ['planForInvolvingParents', 'Plan for Involving Parents'],
  ['helpPeersLearn', 'Help Peers Learn'],
  ['additionalSupports', 'Additional Supports'],
] as const
type Field = typeof fields[number][0]
type TextFields = Record<Field, string>
type BehaviourPlan = TextFields & { id: string; name: string; startDate: string | null; endDate: string | null; eTag: string | null; crisisManagementPlans: CrisisPlan[] }
type ResponseData = { planId: string; schoolYear: string; canEdit: boolean; behaviourPlans: BehaviourPlan[] }
type Input = TextFields & { startDate: string; endDate: string | null; id?: string; eTag?: string | null }
type EditorState = { plan: BehaviourPlan | null; readOnly: boolean }
function today() {
  const parts = new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Edmonton', year: 'numeric', month: '2-digit', day: '2-digit' }).formatToParts(new Date())
  return ['year', 'month', 'day'].map(type => parts.find(part => part.type === type)?.value).join('-')
}
function dateLabel(value: string | null) {
  return value ? new Intl.DateTimeFormat('en-CA', { month: 'short', day: 'numeric', year: 'numeric' }).format(new Date(`${value.slice(0, 10)}T12:00:00`)) : 'Not recorded'
}
async function requestError(response: Response) {
  try { const data = await response.json() as { title?: string }; return data.title || `Request failed (${response.status}).` }
  catch { return `Request failed (${response.status}).` }
}

export function StudentPlanBehaviourPlans({ baseUrl }: { baseUrl: string }) {
  const [response, setResponse] = useState<ResponseData | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [reload, setReload] = useState(0)
  const [editor, setEditor] = useState<EditorState | null>(null)
  const trigger = useRef<HTMLButtonElement | null>(null)
  const addButton = useRef<HTMLButtonElement>(null)
  useEffect(() => {
    const controller = new AbortController()
    setLoading(true); setError('')
    fetch(`${baseUrl}/behaviour-plans`, { credentials: 'include', signal: controller.signal })
      .then(async result => { if (!result.ok) throw new Error(await requestError(result)); const data = await result.json() as ResponseData; if (!controller.signal.aborted) setResponse(data) })
      .catch(cause => { if (!controller.signal.aborted) setError(cause instanceof Error ? cause.message : 'Behaviour Plans could not be loaded.') })
      .finally(() => { if (!controller.signal.aborted) setLoading(false) })
    return () => controller.abort()
  }, [baseUrl, reload])
  function open(plan: BehaviourPlan | null, readOnly: boolean, button: HTMLButtonElement) { trigger.current = button; setNotice(''); setEditor({ plan, readOnly }) }
  function close() { setEditor(null); requestAnimationFrame(() => (trigger.current?.isConnected ? trigger.current : addButton.current)?.focus({ preventScroll: true })) }
  async function save(input: Input) {
    const result = await fetch(`${baseUrl}/behaviour-plans/changes`, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(input) })
    if (!result.ok) throw new Error(await requestError(result))
    setResponse(await result.json() as ResponseData); setNotice(input.id ? 'Behaviour Plan updated.' : 'Behaviour Plan added.'); close()
  }
  async function changeCrisis(command: CrisisChange) {
    const parent = editor?.plan
    if (!parent?.eTag) throw new Error('Save or reload the Behaviour Plan before changing crisis entries.')
    const result = await fetch(`${baseUrl}/crisis-management-plans/changes`, {
      method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ ...command, behaviourPlanId: parent.id, behaviourPlanETag: parent.eTag }),
    })
    if (!result.ok) throw new Error(await requestError(result))
    const next = await result.json() as ResponseData
    const updated = next.behaviourPlans.find(row => row.id === parent.id)
    if (!updated) throw new Error('The Behaviour Plan is no longer available. Reload this section.')
    setResponse(next)
    // Keep the same parent editor mounted: its draft content and disclosure state
    // survive child operations while the saved parent/child versions are refreshed.
    setEditor(current => current?.plan?.id === parent.id ? { ...current, plan: updated } : current)
  }
  return <div className="ipp-module-document-body ipp-behaviour-document" aria-busy={loading}>
    <div className="ipp-behaviour-toolbar"><span>{response ? `${response.behaviourPlans.length} Behaviour ${response.behaviourPlans.length === 1 ? 'Plan' : 'Plans'}` : 'Behaviour Plans'}</span><div>
      <Button variant="secondary" size="small" icon={<RefreshCw size={16} />} disabled={loading} onClick={() => setReload(value => value + 1)}>Refresh</Button>
      <Button ref={addButton} variant="primary" size="small" icon={<Plus size={16} />} disabled={loading || !response?.canEdit || Boolean(error)} onClick={event => open(null, false, event.currentTarget)}>Add Behaviour Plan</Button>
    </div></div>
    {notice ? <p role="status" className="ipp-behaviour-notice">{notice}</p> : null}
    {error ? <div className="error-banner" role="alert">{error}</div> : null}
    {loading && !response ? <p role="status">Loading Behaviour Plans…</p> : response && !error ? <>
      {!response.canEdit ? <p className="ipp-behaviour-muted">Previous school-year plans are available to view.</p> : null}
      {!response.behaviourPlans.length ? <p className="ipp-behaviour-empty">No Behaviour Plans have been recorded for this IPP.</p> : null}
      <div className="ipp-behaviour-list">{response.behaviourPlans.map(plan => <section key={plan.id} className="ipp-behaviour-card">
        <header><h3>Behaviour Plan</h3><div>
          <Button variant="secondary" size="small" icon={<Eye size={16} />} onClick={event => open(plan, true, event.currentTarget)}>View</Button>
          {response.canEdit ? <Button variant="secondary" size="small" icon={<PencilLine size={16} />} disabled={loading || !plan.eTag} onClick={event => open(plan, false, event.currentTarget)}>Edit</Button> : null}
        </div></header>
        <dl><div><dt>Date Started</dt><dd>{dateLabel(plan.startDate)}</dd></div><div><dt>Date Finished</dt><dd>{dateLabel(plan.endDate)}</dd></div><div><dt>Crisis Management Plan</dt><dd>{planItemCount(plan.crisisManagementPlans.length)}</dd></div></dl>
      </section>)}</div>
    </> : null}
    {editor ? <BehaviourEditor plan={editor.plan} readOnly={editor.readOnly} onClose={close} onSave={save} onCrisisChange={changeCrisis} /> : null}
  </div>
}

function CrisisGrid({ plans, saved, readOnly, busy, addRef, onOpen, onMove }: {
  plans: CrisisPlan[]; saved: boolean; readOnly: boolean; busy: boolean; addRef: RefObject<HTMLButtonElement | null>;
  onOpen: (plan: CrisisPlan | null, viewOnly: boolean, trigger: HTMLButtonElement) => void;
  onMove: (index: number, delta: number) => void;
}) {
  const [expandedItems, setExpandedItems] = useState<Set<string>>(() => new Set())
  const disclosureId = useId()
  function toggleItem(id: string) {
    setExpandedItems(current => { const next = new Set(current); if (next.has(id)) next.delete(id); else next.add(id); return next })
  }
  return <section className="ipp-behaviour-crisis" aria-label="Crisis Management Plan">
    <div className="ipp-behaviour-crisis-heading"><h3>Crisis Management Plan</h3><span>{planItemCount(plans.length)}</span></div>
    {!plans.length ? <p className="ipp-behaviour-muted">No plan items have been added.</p> : plans.map((plan, index) => <section className="ipp-behaviour-crisis-card" key={plan.id}>
      <div className="ipp-behaviour-crisis-card-heading"><h4>{crisisLabel(plan)}</h4><div>
        {!readOnly ? <>
          <Button variant="secondary" size="small" aria-label={`Move ${crisisLabel(plan)} up`} title="Move up" disabled={busy || index === 0 || !plan.eTag} onClick={() => onMove(index, -1)}><ChevronUp size={16} /></Button>
          <Button variant="secondary" size="small" aria-label={`Move ${crisisLabel(plan)} down`} title="Move down" disabled={busy || index === plans.length - 1 || !plan.eTag} onClick={() => onMove(index, 1)}><ChevronDown size={16} /></Button>
        </> : null}
        <Button variant="secondary" size="small" icon={<Eye size={16} />} disabled={busy}
          aria-label={`${expandedItems.has(plan.id) ? 'Hide' : 'View'} details for ${crisisLabel(plan)}`}
          aria-expanded={expandedItems.has(plan.id)} aria-controls={`${disclosureId}-${plan.id}`} onClick={() => toggleItem(plan.id)}>
          {expandedItems.has(plan.id) ? 'Hide details' : 'View details'}
        </Button>
        {!readOnly ? <Button variant="secondary" size="small" icon={<PencilLine size={16} />} disabled={busy || !plan.eTag} onClick={event => onOpen(plan, false, event.currentTarget)}>Edit</Button> : null}
      </div></div>
      <div id={`${disclosureId}-${plan.id}`} hidden={!expandedItems.has(plan.id)} className="ipp-behaviour-table-scroll"><table><thead><tr>{crisisFields.map(([name, label]) => <th key={name} scope="col">{label}</th>)}</tr></thead>
        <tbody><tr>{[plan.behaviour, plan.trigger, plan.effectiveStrategy, plan.effectiveConsequences].map((value, index) => <td key={index}><RichTextView value={value} /></td>)}</tr></tbody>
      </table></div>
    </section>)}
    {!readOnly ? <><span title={saved ? undefined : 'Save the Behaviour Plan before adding plan items.'}><Button ref={addRef} variant="secondary" size="small" icon={<Plus size={16} />} disabled={!saved || busy} onClick={event => onOpen(null, false, event.currentTarget)}>Add Plan Item</Button></span>
      {!saved ? <p className="ipp-behaviour-crisis-save-hint">Save the Behaviour Plan before adding plan items.</p> : null}</> : null}
  </section>
}

function BehaviourEditor({ plan, readOnly, onClose, onSave, onCrisisChange }: { plan: BehaviourPlan | null; readOnly: boolean; onClose: () => void; onSave: (input: Input) => Promise<void>; onCrisisChange: (command: CrisisChange) => Promise<void> }) {
  const dialog = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  const [startDate, setStartDate] = useState(plan?.startDate?.slice(0, 10) ?? today())
  const [endDate, setEndDate] = useState(plan?.endDate?.slice(0, 10) ?? '')
  const [values, setValues] = useState<TextFields>(() => Object.fromEntries(fields.map(([name]) => [name, plan?.[name] ?? ''])) as TextFields)
  const [expanded, setExpanded] = useState<Set<Field>>(() => new Set())
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [discard, setDiscard] = useState(false)
  const [crisisEditor, setCrisisEditor] = useState<{ plan: CrisisPlan | null; readOnly: boolean } | null>(null)
  const [crisisBusy, setCrisisBusy] = useState(false)
  const crisisTrigger = useRef<HTMLButtonElement | null>(null)
  const crisisAdd = useRef<HTMLButtonElement>(null)
  const initial = useRef(JSON.stringify({ startDate, endDate, values }))
  const dirty = initial.current !== JSON.stringify({ startDate, endDate, values })
  useEffect(() => { dialog.current?.showModal() }, [])
  function close() { if (!busy && !crisisBusy && !crisisEditor) { if (!readOnly && dirty) setDiscard(true); else onClose() } }
  function openCrisis(entry: CrisisPlan | null, viewOnly: boolean, button: HTMLButtonElement) { crisisTrigger.current = button; setError(''); setCrisisEditor({ plan: entry, readOnly: viewOnly }) }
  function closeCrisis() { setCrisisEditor(null); requestAnimationFrame(() => (crisisTrigger.current?.isConnected ? crisisTrigger.current : crisisAdd.current)?.focus({ preventScroll: true })) }
  async function changeCrisis(command: CrisisChange) {
    if (busy || crisisBusy) throw new Error('Wait for the current save to finish.')
    setCrisisBusy(true); setError('')
    try { await onCrisisChange(command) } finally { setCrisisBusy(false) }
  }
  async function moveCrisis(index: number, delta: number) {
    const order = [...(plan?.crisisManagementPlans ?? [])]
    if (index + delta < 0 || index + delta >= order.length) return
    ;[order[index], order[index + delta]] = [order[index + delta], order[index]]
    try { await changeCrisis({ operation: 'order', order: order.map(row => ({ id: row.id, eTag: row.eTag })) }) }
    catch (cause) { setError(cause instanceof Error ? cause.message : 'The order could not be updated.') }
  }
  async function submit(event: FormEvent) {
    event.preventDefault(); if (busy || readOnly || discard || crisisBusy || crisisEditor) return
    const oversized = fields.find(([name]) => values[name].length > 10000)
    if (oversized) { setExpanded(current => new Set(current).add(oversized[0])); setError(`${oversized[1]} cannot exceed 10,000 characters, including formatting.`); return }
    setBusy(true); setError('')
    try { await onSave({ ...values, startDate, endDate: endDate || null, ...(plan ? { id: plan.id, eTag: plan.eTag } : {}) }) }
    catch (cause) { setError(cause instanceof Error ? cause.message : 'The Behaviour Plan could not be saved.'); setBusy(false) }
  }
  return <dialog ref={dialog} className="ipp-attendance-dialog ipp-behaviour-dialog" aria-labelledby={titleId} onCancel={event => { event.preventDefault(); close() }}>
    <form onSubmit={event => void submit(event)}>
      <header><div><span>Behaviour Plan</span><h2 id={titleId}>{readOnly ? 'View Behaviour Plan' : plan ? 'Update Behaviour Plan' : 'Add Behaviour Plan'}</h2></div><Button type="button" variant="ghost" size="small" className="ipp-button-on-dark" aria-label="Close Behaviour Plan" disabled={busy} onClick={close}><X size={16} /></Button></header>
      <div className="ipp-attendance-dialog-body ipp-behaviour-form">
        {error ? <div className="error-banner" role="alert">{error}</div> : null}
        {discard ? <section className="ipp-behaviour-discard"><p>Discard your unsaved changes?</p><Button variant="secondary" size="small" onClick={() => setDiscard(false)}>Keep editing</Button><Button variant="danger-soft" size="small" onClick={onClose}>Discard changes</Button></section> : null}
        <div className="ipp-behaviour-dates"><label><span>Date Started</span><input type="date" value={startDate} required={!readOnly} readOnly={readOnly} disabled={busy} onChange={event => setStartDate(event.target.value)} /></label>
          <label><span>Date Finished</span><input type="date" value={endDate} min={startDate || undefined} readOnly={readOnly} disabled={busy} onChange={event => setEndDate(event.target.value)} /></label></div>
        <div className="ipp-behaviour-sections">{fields.map(([name, label]) => {
          const open = expanded.has(name), regionId = `${titleId}-${name}`
          return <section key={name} className="ipp-behaviour-section">
            <h3><button type="button" aria-expanded={open} aria-controls={regionId} disabled={busy} onClick={() => setExpanded(current => { const next = new Set(current); if (next.has(name)) next.delete(name); else next.add(name); return next })}>
              {open ? <ChevronDown size={18} aria-hidden="true" /> : <ChevronRight size={18} aria-hidden="true" />}<span>{label}</span>
            </button></h3>
            <div id={regionId} hidden={!open} className="ipp-behaviour-section-body">{open ? readOnly ? <RichTextView value={values[name]} /> : <RichTextEditor label={label} value={values[name]} disabled={busy || discard} onChange={value => setValues(current => ({ ...current, [name]: value }))} /> : null}</div>
          </section>
        })}</div>
        <CrisisGrid plans={plan?.crisisManagementPlans ?? []} saved={Boolean(plan)} readOnly={readOnly} busy={busy || crisisBusy || discard} addRef={crisisAdd} onOpen={openCrisis} onMove={(index, delta) => void moveCrisis(index, delta)} />
      </div>
      <footer><Button variant="secondary" size="small" disabled={busy || crisisBusy} onClick={close}>{readOnly ? 'Close' : 'Cancel'}</Button>{!readOnly ? <Button type="submit" variant="primary" size="small" icon={<Save size={16} />} disabled={busy || discard || crisisBusy}>{busy ? 'Saving…' : 'Save Behaviour Plan'}</Button> : null}</footer>
    </form>
    {crisisEditor ? <CrisisEditor key={crisisEditor.plan?.id ?? 'new'} plan={crisisEditor.plan} readOnly={crisisEditor.readOnly} onClose={closeCrisis} onChange={changeCrisis} /> : null}
  </dialog>
}

function CrisisEditor({ plan, readOnly, onClose, onChange }: { plan: CrisisPlan | null; readOnly: boolean; onClose: () => void; onChange: (command: CrisisChange) => Promise<void> }) {
  const dialog = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  const [values, setValues] = useState<CrisisValues>(() => Object.fromEntries(crisisFields.map(([name]) => [name, plan?.[name] ?? ''])) as CrisisValues)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [discard, setDiscard] = useState(false)
  const [deleting, setDeleting] = useState(false)
  const initial = useRef(JSON.stringify(values))
  const dirty = initial.current !== JSON.stringify(values)
  useEffect(() => { dialog.current?.showModal() }, [])
  function close() {
    if (busy) return
    if (deleting) { setDeleting(false); return }
    if (!readOnly && dirty) setDiscard(true); else onClose()
  }
  async function save(event: FormEvent) {
    event.preventDefault(); event.stopPropagation()
    if (readOnly || busy || discard || deleting) return
    const oversized = crisisFields.find(([name]) => values[name].length > 4000)
    if (oversized) { setError(`${oversized[1]} cannot exceed 4,000 characters, including formatting.`); return }
    setBusy(true); setError('')
    try { await onChange({ operation: plan ? 'update' : 'create', entry: values, ...(plan ? { id: plan.id, eTag: plan.eTag } : {}) }); onClose() }
    catch (cause) { setError(cause instanceof Error ? cause.message : 'The plan item could not be saved.'); setBusy(false) }
  }
  async function remove() {
    if (!plan || readOnly || busy) return
    setBusy(true); setError('')
    try { await onChange({ operation: 'delete', id: plan.id, eTag: plan.eTag }); onClose() }
    catch (cause) { setError(cause instanceof Error ? cause.message : 'The plan item could not be deleted.'); setBusy(false) }
  }
  return <dialog ref={dialog} className="ipp-attendance-dialog ipp-crisis-dialog" aria-labelledby={titleId} onCancel={event => { event.preventDefault(); event.stopPropagation(); close() }}>
    <form onSubmit={event => void save(event)}>
      <header><div><span>Crisis Management Plan</span><h2 id={titleId}>{readOnly ? `View ${crisisLabel(plan!)}` : plan ? `Update ${crisisLabel(plan)}` : 'Add Plan Item'}</h2></div><Button variant="ghost" size="small" className="ipp-button-on-dark" aria-label="Close Plan Item" disabled={busy} onClick={close}><X size={16} /></Button></header>
      <div className="ipp-attendance-dialog-body ipp-crisis-form">
        {error ? <div className="error-banner" role="alert">{error}</div> : null}
        {discard ? <section className="ipp-behaviour-discard"><p>Discard your unsaved plan item changes?</p><Button variant="secondary" size="small" onClick={() => setDiscard(false)}>Keep editing</Button><Button variant="danger-soft" size="small" onClick={onClose}>Discard changes</Button></section> : null}
        {deleting ? <section className="ipp-crisis-delete-confirm" role="alert"><p>Delete {crisisLabel(plan!)}? Other entries keep their Added Order and names.</p><div><Button variant="secondary" size="small" disabled={busy} onClick={() => setDeleting(false)}>Keep entry</Button><Button variant="danger-soft" size="small" icon={<Trash2 size={16} />} disabled={busy} onClick={() => void remove()}>{busy ? 'Deleting…' : 'Confirm delete'}</Button></div></section> : null}
        <div className="ipp-crisis-fields">{crisisFields.map(([name, label]) => <section key={name} aria-label={label}><h3>{label}</h3>
          {readOnly ? <RichTextView value={values[name]} /> : <RichTextEditor label={label} value={values[name]} disabled={busy || discard || deleting} maxLength={4000} compact onChange={value => setValues(current => ({ ...current, [name]: value }))} />}
        </section>)}</div>
      </div>
      <footer>{plan && !readOnly ? <Button variant="danger-soft" size="small" className="ipp-crisis-delete" icon={<Trash2 size={16} />} disabled={busy || discard || deleting} onClick={() => setDeleting(true)}>Delete</Button> : null}<Button variant="secondary" size="small" disabled={busy} onClick={close}>{readOnly ? 'Close' : 'Cancel'}</Button>{!readOnly ? <Button type="submit" variant="primary" size="small" icon={<Save size={16} />} disabled={busy || discard || deleting}>{busy ? 'Saving…' : 'Save Plan Item'}</Button> : null}</footer>
    </form>
  </dialog>
}
