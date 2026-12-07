import { useEffect, useId, useRef, useState } from 'react'
import type { DragEvent, FormEvent } from 'react'
import { ChevronDown, ChevronUp, CircleAlert, GripVertical, PencilLine, Plus, RefreshCw, Save, Target, Trash2, X } from 'lucide-react'
import { Button } from './components/ui'
import './StudentPlanGoals.css'

type Choice = { value: number; label: string }
type Objective = { id: string; name: string; addedOrder: number; sortOrder: number; description: string; learningStrategies: string; assessmentProcedures: number[]; progress: number | null; lastAssessmentDate: string | null; eTag: string }
type Goal = { id: string; name: string; addedOrder: number; sortOrder: number; description: string; responsibilities: string; goalDate: string | null; eTag: string; objectives: Objective[] }
type GoalsResponse = { planId: string; planETag: string; goals: Goal[]; progressOptions: Choice[]; assessmentOptions: Choice[]; objectiveOrderingAvailable: boolean }
type Editor = { kind: 'goal'; goal: Goal | null } | { kind: 'objective'; goal: Goal; objective: Objective | null }
type Change = { operation: string; goalId?: string; objectiveId?: string; eTag?: string; goal?: unknown; objective?: unknown; order?: { id: string; eTag: string }[] }

const dateInput = (value?: string | null) => value?.slice(0, 10) ?? ''
function dateLabel(value?: string | null) {
  if (!value) return 'Not recorded'
  const date = new Date(`${value.slice(0, 10)}T12:00:00`)
  return Number.isNaN(date.getTime()) ? 'Not recorded' : new Intl.DateTimeFormat('en-CA', { year: 'numeric', month: 'short', day: 'numeric' }).format(date)
}
function code(prefix: string, order: number) { return order > 0 ? `${prefix}${String(order).padStart(2, '0')}` : prefix }

export function StudentPlanGoals({ baseUrl }: { baseUrl: string }) {
  const [response, setResponse] = useState<GoalsResponse | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [editor, setEditor] = useState<Editor | null>(null)
  const [removing, setRemoving] = useState<Editor | null>(null)
  const [notice, setNotice] = useState('')
  const [reload, setReload] = useState(0)
  const dragRef = useRef<{ id: string; goalId: string | null } | null>(null)
  const addRef = useRef<HTMLButtonElement>(null)
  const lastTrigger = useRef<HTMLButtonElement | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    setLoading(true); setError(null)
    fetch(`${baseUrl}/goals`, { credentials: 'include', signal: controller.signal })
      .then(async result => { if (!result.ok) throw new Error(await requestError(result)); setResponse(await result.json() as GoalsResponse) })
      .catch(cause => { if (!controller.signal.aborted) setError(cause instanceof Error ? cause.message : 'Goals and objectives could not be loaded.') })
      .finally(() => { if (!controller.signal.aborted) setLoading(false) })
    return () => controller.abort()
  }, [baseUrl, reload])

  async function change(command: Change) {
    if (!response || busy) throw new Error('Wait for this section to finish loading or saving.')
    setBusy(true); setError(null); setNotice('')
    try {
      const result = await fetch(`${baseUrl}/goals/changes`, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ ...command, planETag: response.planETag }) })
      if (!result.ok) throw new Error(await requestError(result))
      setResponse(await result.json() as GoalsResponse)
      setNotice('Goals and objectives updated.')
    } finally { setBusy(false) }
  }
  function close() {
    setEditor(null); setRemoving(null)
    requestAnimationFrame(() => (lastTrigger.current?.isConnected ? lastTrigger.current : addRef.current)?.focus({ preventScroll: true }))
  }
  function edit(next: Editor, trigger: HTMLButtonElement) { lastTrigger.current = trigger; setEditor(next) }
  function remove(next: Editor, trigger: HTMLButtonElement) { lastTrigger.current = trigger; setRemoving(next) }
  async function move(goal: Goal | null, rows: (Goal | Objective)[], index: number, delta: number) {
    const next = [...rows]; [next[index], next[index + delta]] = [next[index + delta], next[index]]
    try { await change({ operation: goal ? 'order-objectives' : 'order-goals', goalId: goal?.id, order: next.map(row => ({ id: row.id, eTag: row.eTag })) }) }
    catch (cause) { setError(cause instanceof Error ? cause.message : 'The order could not be updated.') }
  }
  function startDrag(event: DragEvent, id: string, goalId: string | null) {
    event.stopPropagation()
    event.dataTransfer.effectAllowed = 'move'
    event.dataTransfer.setData('text/plain', id)
    dragRef.current = { id, goalId }
  }
  async function drop(event: DragEvent, goal: Goal | null, rows: (Goal | Objective)[], targetId: string) {
    event.stopPropagation()
    const drag = dragRef.current
    if (busy || loading || !drag || drag.goalId !== (goal?.id ?? null)) return
    event.preventDefault(); dragRef.current = null
    const from = rows.findIndex(row => row.id === drag.id), to = rows.findIndex(row => row.id === targetId)
    if (from < 0 || to < 0 || from === to) return
    const next = [...rows]; const [record] = next.splice(from, 1); next.splice(to, 0, record)
    try { await change({ operation: goal ? 'order-objectives' : 'order-goals', goalId: goal?.id, order: next.map(row => ({ id: row.id, eTag: row.eTag })) }) }
    catch (cause) { setError(cause instanceof Error ? cause.message : 'The order could not be updated.') }
  }
  function allowDrop(event: DragEvent, goalId: string | null) {
    if (dragRef.current?.goalId !== goalId || busy || loading) return
    event.preventDefault(); event.stopPropagation(); event.dataTransfer.dropEffect = 'move'
  }
  const disabled = busy || loading || !response
  return <div className="ipp-module-document-body ipp-goals-document" aria-busy={loading || busy}>
    <div className="ipp-goals-toolbar">
      <span>{response ? `${response.goals.length} ${response.goals.length === 1 ? 'goal' : 'goals'} · ${response.goals.reduce((sum, goal) => sum + goal.objectives.length, 0)} objectives` : 'Goals and objectives'}</span>
      <div className="ipp-goals-actions">
        <Button variant="secondary" size="small" icon={<RefreshCw size={16} />} disabled={busy || loading} onClick={() => setReload(value => value + 1)}>Refresh</Button>
        <Button ref={addRef} variant="primary" size="small" icon={<Plus size={16} />} disabled={disabled} onClick={event => edit({ kind: 'goal', goal: null }, event.currentTarget)}>Add goal</Button>
      </div>
    </div>
    {loading ? <div className="ipp-module-loading"><RefreshCw className="spin" size={18} />Loading goals and objectives…</div> : null}
    {error ? <div className="error-banner" role="alert"><CircleAlert size={18} /><span>{error}</span><Button variant="secondary" size="small" disabled={busy || loading} onClick={() => setReload(value => value + 1)}>Reload section</Button></div> : null}
    {notice ? <p className="ipp-goals-notice" role="status">{notice}</p> : null}
    {response && !response.objectiveOrderingAvailable ? <p className="ipp-goals-schema-note" role="status">Objective Added order and Sort order columns are awaiting publication. Goals can be managed now; adding and reordering objectives will become available when those columns are ready.</p> : null}
    {!loading && response?.goals.length === 0 ? <div className="ipp-module-content-placeholder"><Target size={24} /><div><strong>No goals added yet</strong><span>Add a long-term goal, then add the short-term objectives that support it.</span></div></div> : null}
    {response?.goals.map((goal, goalIndex) => <section className="ipp-goal-card" key={goal.id} aria-label={`Goal ${goalIndex + 1}`} onDragOver={event => allowDrop(event, null)} onDrop={event => void drop(event, null, response.goals, goal.id)}>
      <header className="ipp-goal-card-header">
        <div><Button variant="ghost" size="small" className="ipp-goal-drag" draggable={!disabled} aria-label={`Drag goal ${goalIndex + 1} to reorder; arrow buttons are also available`} disabled={disabled} onDragStart={event => startDrag(event, goal.id, null)} onDragEnd={() => { dragRef.current = null }}><GripVertical size={16} /></Button><span className="ipp-goal-code">{code('G', goal.addedOrder)}</span><h3>Goal {goalIndex + 1}</h3><span className="ipp-goal-date">Goal date: {dateLabel(goal.goalDate)}</span></div>
        <div className="ipp-goals-actions">
          <Button variant="secondary" size="small" aria-label={`Move goal ${goalIndex + 1} up`} disabled={disabled || goalIndex === 0} onClick={() => void move(null, response.goals, goalIndex, -1)}><ChevronUp size={16} /></Button>
          <Button variant="secondary" size="small" aria-label={`Move goal ${goalIndex + 1} down`} disabled={disabled || goalIndex === response.goals.length - 1} onClick={() => void move(null, response.goals, goalIndex, 1)}><ChevronDown size={16} /></Button>
          <Button variant="secondary" size="small" icon={<PencilLine size={16} />} aria-label={`Edit goal ${goalIndex + 1}`} disabled={disabled} onClick={event => edit({ kind: 'goal', goal }, event.currentTarget)}>Edit</Button>
          <Button variant="danger-soft" size="small" aria-label={`Remove goal ${goalIndex + 1}`} disabled={disabled} onClick={event => remove({ kind: 'goal', goal }, event.currentTarget)}><Trash2 size={16} /></Button>
        </div>
      </header>
      <div className="ipp-goal-details">
        <div><h4>Long-term goal</h4><p>{goal.description || 'Not recorded'}</p></div>
        <div><h4>Parent or guardian responsibilities or actions</h4><p>{goal.responsibilities || 'Not recorded'}</p></div>
      </div>
      <div className="ipp-objectives-heading"><h4>Objectives <span>({goal.objectives.length})</span></h4><Button variant="secondary" size="small" icon={<Plus size={16} />} aria-label={`Add objective to goal ${goalIndex + 1}`} disabled={disabled || !response.objectiveOrderingAvailable} onClick={event => edit({ kind: 'objective', goal, objective: null }, event.currentTarget)}>Add objective</Button></div>
      {goal.objectives.length === 0 ? <p className="ipp-objectives-empty">No objectives added to this goal.</p> : <div className="ipp-objectives-list">
        {goal.objectives.map((objective, index) => <section className="ipp-objective-card" key={objective.id} aria-label={`Goal ${goalIndex + 1}, objective ${index + 1}`} onDragOver={event => allowDrop(event, goal.id)} onDrop={event => void drop(event, goal, goal.objectives, objective.id)}>
          <header><div><Button variant="ghost" size="small" className="ipp-goal-drag" draggable={!disabled && response.objectiveOrderingAvailable} aria-label={`Drag objective ${index + 1} within goal ${goalIndex + 1}; arrow buttons are also available`} disabled={disabled || !response.objectiveOrderingAvailable} onDragStart={event => startDrag(event, objective.id, goal.id)} onDragEnd={() => { dragRef.current = null }}><GripVertical size={16} /></Button><span className="ipp-goal-code">{code('O', objective.addedOrder)}</span><h5>Objective {index + 1}</h5></div><div className="ipp-goals-actions">
            <Button variant="secondary" size="small" aria-label={`Move objective ${index + 1} up in goal ${goalIndex + 1}`} disabled={disabled || !response.objectiveOrderingAvailable || index === 0} onClick={() => void move(goal, goal.objectives, index, -1)}><ChevronUp size={16} /></Button>
            <Button variant="secondary" size="small" aria-label={`Move objective ${index + 1} down in goal ${goalIndex + 1}`} disabled={disabled || !response.objectiveOrderingAvailable || index === goal.objectives.length - 1} onClick={() => void move(goal, goal.objectives, index, 1)}><ChevronDown size={16} /></Button>
            <Button variant="secondary" size="small" icon={<PencilLine size={16} />} aria-label={`Edit objective ${index + 1} in goal ${goalIndex + 1}`} disabled={disabled} onClick={event => edit({ kind: 'objective', goal, objective }, event.currentTarget)}>Edit</Button>
            <Button variant="danger-soft" size="small" aria-label={`Remove objective ${index + 1} from goal ${goalIndex + 1}`} disabled={disabled} onClick={event => remove({ kind: 'objective', goal, objective }, event.currentTarget)}><Trash2 size={16} /></Button>
          </div></header>
          <p className="ipp-objective-description">{objective.description || 'Not recorded'}</p>
          <div className="ipp-objective-meta"><div><h6>Progress</h6><span className="ipp-objective-progress">{response.progressOptions.find(option => option.value === objective.progress)?.label ?? 'Not recorded'}</span></div><div><h6>Last assessment date</h6><span>{dateLabel(objective.lastAssessmentDate)}</span></div></div>
          <div className="ipp-objective-support"><div><h6>Learning strategies</h6><p>{objective.learningStrategies || 'Not recorded'}</p></div><div><h6>Assessment procedures</h6>{objective.assessmentProcedures.length ? <ul>{objective.assessmentProcedures.map(value => <li key={value}>{response.assessmentOptions.find(option => option.value === value)?.label ?? `Procedure ${value}`}</li>)}</ul> : <p>Not recorded</p>}</div></div>
        </section>)}
      </div>}
    </section>)}
    {editor && response ? <GoalEditor key={editor.kind === 'goal' ? editor.goal?.id ?? 'new-goal' : editor.objective?.id ?? `new-objective-${editor.goal.id}`} editor={editor} response={response} busy={busy} onClose={close} onSave={change} /> : null}
    {removing ? <GoalRemoval editor={removing} busy={busy} onClose={close} onRemove={change} /> : null}
  </div>
}

async function requestError(response: Response) {
  try { const problem = await response.json() as { title?: string }; return problem.title ?? `Request failed (${response.status}).` }
  catch { return `Request failed (${response.status}).` }
}

function GoalEditor({ editor, response, busy, onClose, onSave }: { editor: Editor; response: GoalsResponse; busy: boolean; onClose: () => void; onSave: (command: Change) => Promise<void> }) {
  const dialog = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  const objective = editor.kind === 'objective' ? editor.objective : null
  const existing = editor.kind === 'goal' ? editor.goal : objective
  const isGoal = editor.kind === 'goal'
  const [description, setDescription] = useState(existing?.description ?? '')
  const [support, setSupport] = useState(isGoal ? editor.goal?.responsibilities ?? '' : objective?.learningStrategies ?? '')
  const [date, setDate] = useState(dateInput(isGoal ? editor.goal?.goalDate : objective?.lastAssessmentDate))
  const [progress, setProgress] = useState(objective?.progress?.toString() ?? '')
  const [procedures, setProcedures] = useState(objective?.assessmentProcedures ?? [])
  const [error, setError] = useState('')
  useEffect(() => { dialog.current?.showModal() }, [])
  const close = () => { if (!busy) onClose() }
  async function submit(event: FormEvent) {
    event.preventDefault(); setError('')
    try {
      await onSave(isGoal ? { operation: existing ? 'update-goal' : 'create-goal', goalId: editor.goal?.id, eTag: existing?.eTag, goal: { description, responsibilities: support, goalDate: date || null } }
        : { operation: existing ? 'update-objective' : 'create-objective', goalId: editor.goal.id, objectiveId: objective?.id, eTag: objective?.eTag, objective: { description, learningStrategies: support, lastAssessmentDate: date || null, progress: progress ? Number(progress) : null, assessmentProcedures: procedures } })
      onClose()
    } catch (cause) { setError(cause instanceof Error ? cause.message : 'The record could not be saved.') }
  }
  return <dialog ref={dialog} className="ipp-attendance-dialog ipp-goal-dialog" aria-labelledby={titleId} onCancel={event => { event.preventDefault(); close() }}>
    <form onSubmit={event => void submit(event)}>
      <header><div><span>Goals and Objectives{!isGoal ? ` · ${code('G', editor.goal.addedOrder)}` : ''}</span><h2 id={titleId}>{existing ? 'Update' : 'Add'} {isGoal ? 'goal' : 'objective'}</h2></div><Button variant="ghost" size="small" type="button" className="ipp-button-on-dark" aria-label="Close form" disabled={busy} onClick={close}><X size={16} /></Button></header>
      <div className="ipp-attendance-dialog-body ipp-goal-form">
        {error ? <div className="error-banner" role="alert">{error}</div> : null}
        {!isGoal ? <p className="ipp-goal-form-parent"><strong>Long-term goal</strong>{editor.goal.description}</p> : null}
        <label><span>{isGoal ? 'Long-term goal' : 'Short-term objective'}</span><textarea rows={5} maxLength={2000} required value={description} onChange={event => setDescription(event.target.value)} disabled={busy} /></label>
        <label><span>{isGoal ? 'Parent or guardian responsibilities or actions' : 'Learning strategies'}</span><textarea rows={4} maxLength={2000} value={support} onChange={event => setSupport(event.target.value)} disabled={busy} /></label>
        <div className="ipp-goal-form-row"><label><span>{isGoal ? 'Goal date' : 'Last assessment date'}</span><input type="date" value={date} onChange={event => setDate(event.target.value)} disabled={busy} /></label>
          {!isGoal ? <label><span>Objective progress</span><select value={progress} onChange={event => setProgress(event.target.value)} disabled={busy}><option value="">Not recorded</option>{response.progressOptions.map(option => <option key={option.value} value={option.value}>{option.label}</option>)}</select></label> : null}</div>
        {!isGoal ? <fieldset className="ipp-goal-assessments" disabled={busy}><legend>Assessment procedures</legend>{response.assessmentOptions.map(option => <label key={option.value}><input type="checkbox" checked={procedures.includes(option.value)} onChange={event => setProcedures(current => event.target.checked ? [...current, option.value] : current.filter(value => value !== option.value))} /><span>{option.label}</span></label>)}</fieldset> : null}
      </div>
      <footer><Button variant="secondary" size="small" type="button" disabled={busy} onClick={close}>Cancel</Button><Button variant="primary" size="small" type="submit" icon={<Save size={16} />} disabled={busy}>{busy ? 'Saving…' : `Save ${isGoal ? 'goal' : 'objective'}`}</Button></footer>
    </form>
  </dialog>
}

function GoalRemoval({ editor, busy, onClose, onRemove }: { editor: Editor; busy: boolean; onClose: () => void; onRemove: (command: Change) => Promise<void> }) {
  const dialog = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  const [error, setError] = useState('')
  const isGoal = editor.kind === 'goal'
  useEffect(() => { dialog.current?.showModal() }, [])
  async function submit(event: FormEvent) {
    event.preventDefault(); setError('')
    try {
      await onRemove(isGoal ? { operation: 'remove-goal', goalId: editor.goal!.id, eTag: editor.goal!.eTag }
        : { operation: 'remove-objective', goalId: editor.goal.id, objectiveId: editor.objective!.id, eTag: editor.objective!.eTag })
      onClose()
    } catch (cause) { setError(cause instanceof Error ? cause.message : 'The record could not be removed.') }
  }
  return <dialog ref={dialog} className="ipp-attendance-dialog ipp-goal-dialog" aria-labelledby={titleId} onCancel={event => { event.preventDefault(); if (!busy) onClose() }}><form onSubmit={event => void submit(event)}>
    <header><div><span>Goals and Objectives</span><h2 id={titleId}>Remove {isGoal ? 'goal' : 'objective'}?</h2></div><Button variant="ghost" size="small" type="button" className="ipp-button-on-dark" aria-label="Close removal dialog" disabled={busy} onClick={onClose}><X size={16} /></Button></header>
    <div className="ipp-attendance-dialog-body ipp-goal-form">{error ? <div className="error-banner" role="alert">{error}</div> : null}<p>{isGoal ? `This goal and its ${editor.goal!.objectives.length} objectives will be removed from the active plan.` : 'This objective will be removed from the active plan.'} The remaining records keep their existing names and Added order.</p><p className="ipp-goal-form-parent">{isGoal ? editor.goal!.description : editor.objective!.description}</p></div>
    <footer><Button variant="secondary" size="small" type="button" disabled={busy} onClick={onClose}>Cancel</Button><Button variant="danger-soft" size="small" type="submit" icon={<Trash2 size={16} />} disabled={busy}>{busy ? 'Removing…' : `Remove ${isGoal ? 'goal' : 'objective'}`}</Button></footer>
  </form></dialog>
}
