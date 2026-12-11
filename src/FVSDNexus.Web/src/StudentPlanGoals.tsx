import { useEffect, useId, useRef, useState } from 'react'
import type { DragEvent, FormEvent } from 'react'
import { ChevronDown, ChevronUp, CircleAlert, Eye, GripVertical, PencilLine, Plus, RefreshCw, Save, Target, Trash2, X } from 'lucide-react'
import { Button } from './components/ui'
import './StudentPlanGoals.css'
import { StudentPlanCurriculumPicker, curriculumTitle, curriculumText, learningOutcomeTitle } from './StudentPlanCurriculumPicker'
import type { CurriculumItem } from './StudentPlanCurriculumPicker'
import { StudentPlanKnowledgePicker } from './StudentPlanKnowledgePicker'
import { StudentPlanProgress, progressStage } from './StudentPlanProgress'
import { LinkedKnowledgeItem } from './LinkedKnowledgeItem'
import { GoalWritingReview } from './GoalWritingReview'
import { goalRecordTitle } from './studentPlanGoalTitles'

type Choice = { value: number; label: string }
type Objective = { id: string; name: string; title: string | null; addedOrder: number; sortOrder: number; description: string; learningStrategies: string; assessmentProcedures: number[]; progress: number | null; lastAssessmentDate: string | null; eTag: string; knowledgeUnderstandingAndSkills: string | null; assignedKnowledge: CurriculumItem[] }
type Goal = { id: string; name: string; title: string | null; addedOrder: number; sortOrder: number; description: string; responsibilities: string; goalDate: string | null; eTag: string; sectionId: string | null; sectionName: string | null; learningOutcomes: string | null; assignedLearningOutcomes: CurriculumItem[]; progressRollup: { medianStage: number | null; includedObjectives: number; excludedObjectives: number }; objectives: Objective[] }
type GoalsResponse = { planId: string; planETag: string; goals: Goal[]; progressOptions: Choice[]; assessmentOptions: Choice[]; objectiveOrderingAvailable: boolean; sectionOptions: { id: string; name: string; curriculumId: string | null; curriculumName: string | null }[]; curriculumGrades: Choice[]; goalTitleMaxLength: number; objectiveTitleMaxLength: number }
type Editor = { kind: 'goal'; goal: Goal | null } | { kind: 'objective'; goal: Goal; objective: Objective | null }
type Change = { operation: string; goalId?: string; objectiveId?: string; eTag?: string; goal?: unknown; objective?: unknown; order?: { id: string; eTag: string }[] }

const dateInput = (value?: string | null) => value?.slice(0, 10) ?? ''
function dateLabel(value?: string | null) {
  if (!value) return 'Not recorded'
  const date = new Date(`${value.slice(0, 10)}T12:00:00`)
  return Number.isNaN(date.getTime()) ? 'Not recorded' : new Intl.DateTimeFormat('en-CA', { year: 'numeric', month: 'short', day: 'numeric' }).format(date)
}
function code(prefix: string, order: number) { return order > 0 ? `${prefix}${String(order).padStart(2, '0')}` : prefix }

export function StudentPlanGoals({ baseUrl, studentGrade }: { baseUrl: string; studentGrade?: string | null }) {
  const [response, setResponse] = useState<GoalsResponse | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [editor, setEditor] = useState<Editor | null>(null)
  const [removing, setRemoving] = useState<Editor | null>(null)
  const [notice, setNotice] = useState('')
  const [reload, setReload] = useState(0)
  const [goalDetails, setGoalDetails] = useState<Set<string>>(() => new Set())
  const [objectiveDetails, setObjectiveDetails] = useState<Set<string>>(() => new Set())
  const [objectiveGroups, setObjectiveGroups] = useState<Set<string>>(() => new Set())
  const disclosurePrefix = useId()
  function toggle(setter: (update: (current: Set<string>) => Set<string>) => void, id: string) {
    setter(current => { const next = new Set(current); if (next.has(id)) next.delete(id); else next.add(id); return next })
  }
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
      if (command.operation === 'create-objective' && command.goalId) setObjectiveGroups(current => new Set(current).add(command.goalId!))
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
    {response?.goals.map((goal, goalIndex) => <section className="ipp-goal-card" key={goal.id} aria-label={goalRecordTitle(goal.title, 'Goal', goalIndex)} onDragOver={event => allowDrop(event, null)} onDrop={event => void drop(event, null, response.goals, goal.id)}>
      <header className="ipp-goal-card-header">
        <div><Button variant="ghost" size="small" className="ipp-goal-drag" draggable={!disabled} aria-label={`Drag goal ${goalIndex + 1} to reorder; arrow buttons are also available`} disabled={disabled} onDragStart={event => startDrag(event, goal.id, null)} onDragEnd={() => { dragRef.current = null }}><GripVertical size={16} /></Button><span className="ipp-goal-code">{code('G', goal.addedOrder)}</span><h3>{goalRecordTitle(goal.title, 'Goal', goalIndex)}</h3><span className="ipp-goal-date">Goal date: {dateLabel(goal.goalDate)}</span></div>
        <div className="ipp-goals-actions">
          <Button variant="secondary" size="small" aria-label={`Move goal ${goalIndex + 1} up`} disabled={disabled || goalIndex === 0} onClick={() => void move(null, response.goals, goalIndex, -1)}><ChevronUp size={16} /></Button>
          <Button variant="secondary" size="small" aria-label={`Move goal ${goalIndex + 1} down`} disabled={disabled || goalIndex === response.goals.length - 1} onClick={() => void move(null, response.goals, goalIndex, 1)}><ChevronDown size={16} /></Button>
          <Button variant="secondary" size="small" icon={<Eye size={16} />} aria-label={`${goalDetails.has(goal.id) ? 'Hide' : 'View'} details for goal ${goalIndex + 1}`} aria-expanded={goalDetails.has(goal.id)} aria-controls={`${disclosurePrefix}-goal-${goal.id}`} onClick={() => toggle(setGoalDetails, goal.id)}>{goalDetails.has(goal.id) ? 'Hide details' : 'View details'}</Button>
          <Button variant="secondary" size="small" icon={<PencilLine size={16} />} aria-label={`Edit goal ${goalIndex + 1}`} disabled={disabled} onClick={event => edit({ kind: 'goal', goal }, event.currentTarget)}>Edit</Button>
          <Button variant="danger-soft" size="small" aria-label={`Remove goal ${goalIndex + 1}`} disabled={disabled} onClick={event => remove({ kind: 'goal', goal }, event.currentTarget)}><Trash2 size={16} /></Button>
        </div>
      </header>
      <div className="ipp-goal-summary">
        <h4>Long-term goal</h4><p className={goalDetails.has(goal.id) ? '' : 'ipp-summary-clamped'}>{goal.description || 'Not recorded'}</p>
        <div className="ipp-goal-summary-meta">{goal.sectionName ? <span><strong>Section:</strong> {goal.sectionName}</span> : null}<span>{goal.assignedLearningOutcomes?.length ?? 0} Learning Outcome{goal.assignedLearningOutcomes?.length === 1 ? '' : 's'}</span></div>
        <div className="ipp-goal-progress-rollup"><StudentPlanProgress stage={goal.progressRollup?.medianStage ?? null} label="Goal progress" emptyLabel="Not yet started" showEmptyMarker /><p>{goal.objectives.filter(objective => objective.progress === 5).length} of {goal.objectives.length} objectives completed</p></div>
      </div>
      <div id={`${disclosurePrefix}-goal-${goal.id}`} className="ipp-collapsible-region ipp-goal-secondary-details" hidden={!goalDetails.has(goal.id)}>
        <div className="ipp-goal-responsibilities"><h4>Parent or Guardian responsibilities or actions</h4><p>{goal.responsibilities || 'Not recorded'}</p></div>
      {goal.assignedLearningOutcomes?.length ? <section className="ipp-goal-assigned-outcomes"><h4>Learning Outcomes</h4><ul>{goal.assignedLearningOutcomes.map(item => <li key={item.id}>{learningOutcomeTitle(item)}{curriculumText(item.description) !== curriculumTitle(item) ? <p>{curriculumText(item.description)}</p> : null}{!item.active ? <span>Unavailable in the current curriculum catalogue</span> : null}</li>)}</ul></section> : null}
      </div>
      <div className="ipp-objectives-heading"><Button variant="ghost" size="small" className="ipp-objectives-toggle" icon={objectiveGroups.has(goal.id) ? <ChevronUp size={16} /> : <ChevronDown size={16} />} aria-label={`${objectiveGroups.has(goal.id) ? 'Collapse' : 'Expand'} objectives for goal ${goalIndex + 1}`} aria-expanded={objectiveGroups.has(goal.id)} aria-controls={`${disclosurePrefix}-objectives-${goal.id}`} disabled={!goal.objectives.length} onClick={() => {
        if (objectiveGroups.has(goal.id)) setObjectiveDetails(current => {
          const next = new Set(current)
          goal.objectives.forEach(objective => next.delete(objective.id))
          return next
        })
        toggle(setObjectiveGroups, goal.id)
      }}>{objectiveGroups.has(goal.id) ? 'Hide' : 'Show'} objectives ({goal.objectives.length})</Button><Button variant="secondary" size="small" icon={<Plus size={16} />} aria-label={`Add objective to goal ${goalIndex + 1}`} disabled={disabled || !response.objectiveOrderingAvailable} onClick={event => edit({ kind: 'objective', goal, objective: null }, event.currentTarget)}>Add objective</Button></div>
      <div id={`${disclosurePrefix}-objectives-${goal.id}`} className="ipp-collapsible-region ipp-objectives-region" hidden={!objectiveGroups.has(goal.id)}>
      {goal.objectives.length === 0 ? <p className="ipp-objectives-empty">No objectives added to this goal.</p> : <div className="ipp-objectives-list">
        {goal.objectives.map((objective, index) => <section className="ipp-objective-card" key={objective.id} aria-label={`${goalRecordTitle(goal.title, 'Goal', goalIndex)}, ${goalRecordTitle(objective.title, 'Objective', index)}`} onDragOver={event => allowDrop(event, goal.id)} onDrop={event => void drop(event, goal, goal.objectives, objective.id)}>
          <header><div><Button variant="ghost" size="small" className="ipp-goal-drag" draggable={!disabled && response.objectiveOrderingAvailable} aria-label={`Drag objective ${index + 1} within goal ${goalIndex + 1}; arrow buttons are also available`} disabled={disabled || !response.objectiveOrderingAvailable} onDragStart={event => startDrag(event, objective.id, goal.id)} onDragEnd={() => { dragRef.current = null }}><GripVertical size={16} /></Button><span className="ipp-goal-code">{code('O', objective.addedOrder)}</span><h5>{goalRecordTitle(objective.title, 'Objective', index)}</h5></div><div className="ipp-goals-actions">
            <Button variant="secondary" size="small" aria-label={`Move objective ${index + 1} up in goal ${goalIndex + 1}`} disabled={disabled || !response.objectiveOrderingAvailable || index === 0} onClick={() => void move(goal, goal.objectives, index, -1)}><ChevronUp size={16} /></Button>
            <Button variant="secondary" size="small" aria-label={`Move objective ${index + 1} down in goal ${goalIndex + 1}`} disabled={disabled || !response.objectiveOrderingAvailable || index === goal.objectives.length - 1} onClick={() => void move(goal, goal.objectives, index, 1)}><ChevronDown size={16} /></Button>
            <Button variant="secondary" size="small" icon={<Eye size={16} />} aria-label={`${objectiveDetails.has(objective.id) ? 'Hide' : 'View'} details for objective ${index + 1} in goal ${goalIndex + 1}`} aria-expanded={objectiveDetails.has(objective.id)} aria-controls={`${disclosurePrefix}-objective-${objective.id}`} onClick={() => toggle(setObjectiveDetails, objective.id)}>{objectiveDetails.has(objective.id) ? 'Hide details' : 'View details'}</Button>
            <Button variant="secondary" size="small" icon={<PencilLine size={16} />} aria-label={`Edit objective ${index + 1} in goal ${goalIndex + 1}`} disabled={disabled} onClick={event => edit({ kind: 'objective', goal, objective }, event.currentTarget)}>Edit</Button>
            <Button variant="danger-soft" size="small" aria-label={`Remove objective ${index + 1} from goal ${goalIndex + 1}`} disabled={disabled} onClick={event => remove({ kind: 'objective', goal, objective }, event.currentTarget)}><Trash2 size={16} /></Button>
          </div></header>
          <p className={`ipp-objective-description${objectiveDetails.has(objective.id) ? '' : ' ipp-summary-clamped'}`}>{objective.description || 'Not recorded'}</p>
          <div className="ipp-objective-meta"><div className="ipp-objective-progress-summary"><StudentPlanProgress stage={progressStage(objective.progress)} label="Progress" /></div><div><h6>Last assessment date</h6><span>{dateLabel(objective.lastAssessmentDate)}</span></div></div>
          <div id={`${disclosurePrefix}-objective-${objective.id}`} className="ipp-collapsible-region ipp-objective-secondary-details" hidden={!objectiveDetails.has(objective.id)}>
          <div className="ipp-objective-support"><div><h6>Learning strategies</h6><p>{objective.learningStrategies || 'Not recorded'}</p></div><div><h6>Assessment procedures</h6>{objective.assessmentProcedures.length ? <ul>{objective.assessmentProcedures.map(value => <li key={value}>{response.assessmentOptions.find(option => option.value === value)?.label ?? `Procedure ${value}`}</li>)}</ul> : <p>Not recorded</p>}</div></div>
          {objective.assignedKnowledge?.length ? <section className="ipp-objective-assigned-knowledge"><h6>Knowledge, understanding and skills</h6>{objective.assignedKnowledge.map(item => <article className="ipp-linked-knowledge-item" key={item.id}><h6>{curriculumTitle(item)}</h6>{!item.active ? <p className="ipp-knowledge-unavailable">This assigned item is no longer available. Choose a replacement in the objective form.</p> : null}<LinkedKnowledgeItem item={item} /></article>)}</section> : null}
          </div>
        </section>)}
      </div>}
      </div>
    </section>)}
    {editor && response ? <GoalEditor key={editor.kind === 'goal' ? editor.goal?.id ?? 'new-goal' : editor.objective?.id ?? `new-objective-${editor.goal.id}`} editor={editor} response={response} baseUrl={baseUrl} studentGrade={studentGrade} busy={busy} onClose={close} onSave={change} /> : null}
    {removing ? <GoalRemoval editor={removing} busy={busy} onClose={close} onRemove={change} /> : null}
  </div>
}

async function requestError(response: Response) {
  try { const problem = await response.json() as { title?: string }; return problem.title ?? `Request failed (${response.status}).` }
  catch { return `Request failed (${response.status}).` }
}

function GoalEditor({ editor, response, baseUrl, studentGrade, busy, onClose, onSave }: { editor: Editor; response: GoalsResponse; baseUrl: string; studentGrade?: string | null; busy: boolean; onClose: () => void; onSave: (command: Change) => Promise<void> }) {
  const dialog = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  const objective = editor.kind === 'objective' ? editor.objective : null
  const existing = editor.kind === 'goal' ? editor.goal : objective
  const isGoal = editor.kind === 'goal'
  const [sectionId, setSectionId] = useState(editor.kind === 'goal' ? editor.goal?.sectionId ?? '' : '')
  const selectedSection = response.sectionOptions?.find(option => option.id === sectionId)
  const [pickerOpen, setPickerOpen] = useState(false)
  const pickerButton = useRef<HTMLButtonElement>(null)
  const [outcomes, setOutcomes] = useState<CurriculumItem[]>(editor.kind === 'goal' ? editor.goal?.assignedLearningOutcomes ?? [] : [])
  const [outcomesChanged, setOutcomesChanged] = useState(false)
  const [knowledge, setKnowledge] = useState<CurriculumItem[]>(objective?.assignedKnowledge ?? [])
  const [knowledgeChanged, setKnowledgeChanged] = useState(false)
  const closePicker = () => { setPickerOpen(false); requestAnimationFrame(() => pickerButton.current?.focus()) }
  const [title, setTitle] = useState(existing?.title ?? '')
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
      await onSave(isGoal ? { operation: existing ? 'update-goal' : 'create-goal', goalId: editor.goal?.id, eTag: existing?.eTag, goal: { title, description, responsibilities: support, goalDate: date || null, sectionId: sectionId || null, updateSection: true, ...(outcomesChanged ? { learningOutcomeIds: outcomes.map(item => item.id) } : {}) } }
        : { operation: existing ? 'update-objective' : 'create-objective', goalId: editor.goal.id, objectiveId: objective?.id, eTag: objective?.eTag, objective: { title, description, learningStrategies: support, lastAssessmentDate: date || null, progress: progress ? Number(progress) : null, assessmentProcedures: procedures, ...(knowledgeChanged ? { knowledgeIds: knowledge.map(item => item.id) } : {}) } })
      onClose()
    } catch (cause) { setError(cause instanceof Error ? cause.message : 'The record could not be saved.') }
  }
  return <dialog ref={dialog} className={`ipp-attendance-dialog ipp-goal-dialog${pickerOpen ? ' curriculum-open' : ''}`} aria-labelledby={titleId} onCancel={event => { event.preventDefault(); if (pickerOpen) closePicker(); else close() }}>
    <form onSubmit={event => void submit(event)}>
      <header><div><span>Goals and Objectives{!isGoal ? ` · ${code('G', editor.goal.addedOrder)}` : ''}</span><h2 id={titleId}>{existing ? 'Update' : 'Add'} {isGoal ? 'goal' : 'objective'}</h2></div><Button variant="ghost" size="small" type="button" className="ipp-button-on-dark" aria-label="Close form" disabled={busy} onClick={close}><X size={16} /></Button></header>
      <div className="ipp-attendance-dialog-body ipp-goal-edit-layout"><div className="ipp-goal-form">
        {error ? <div className="error-banner" role="alert">{error}</div> : null}
        {!isGoal ? <p className="ipp-goal-form-parent"><strong>{editor.goal.title?.trim() || 'Long-term goal'}</strong>{editor.goal.description}</p> : null}
        <label><span>{isGoal ? 'Goal title' : 'Objective title'}</span><input type="text" maxLength={(isGoal ? response.goalTitleMaxLength : response.objectiveTitleMaxLength) || 100} value={title} onChange={event => setTitle(event.target.value)} disabled={busy} /></label>
        <label><span>{isGoal ? 'Long-term goal' : 'Short-term objective'}</span><textarea rows={5} maxLength={2000} required value={description} onChange={event => setDescription(event.target.value)} disabled={busy} /></label>
        {!isGoal ? <section className="ipp-goal-outcome-selection"><div className="ipp-goals-toolbar"><strong>Knowledge, understanding and skills</strong><Button ref={pickerButton} variant="secondary" size="small" type="button" disabled={busy} aria-expanded={pickerOpen} onClick={() => setPickerOpen(true)}>Choose knowledge, understanding and skills</Button></div>{knowledge.length ? <ul>{knowledge.map(item => <li key={item.id}>{curriculumTitle(item)}{!item.active ? ' (unavailable)' : ''}</li>)}</ul> : <p>No knowledge, understanding or skills assigned.</p>}</section> : null}
        <label><span>{isGoal ? 'Parent or Guardian responsibilities or actions' : 'Learning strategies'}</span><textarea rows={4} maxLength={2000} value={support} onChange={event => setSupport(event.target.value)} disabled={busy} /></label>
        {isGoal ? <label><span>Section</span><select value={sectionId} onChange={event => setSectionId(event.target.value)} disabled={busy}><option value="">Not assigned</option>{sectionId && !response.sectionOptions?.some(option => option.id === sectionId) ? <option value={sectionId}>{editor.goal?.sectionName || 'Previously assigned section'}</option> : null}{(response.sectionOptions ?? []).map(option => <option key={option.id} value={option.id}>{option.name}</option>)}</select></label> : null}
        {isGoal ? <section className="ipp-goal-outcome-selection"><div className="ipp-goals-toolbar"><strong>Learning Outcomes</strong><Button ref={pickerButton} variant="secondary" size="small" type="button" disabled={busy} aria-expanded={pickerOpen} onClick={() => setPickerOpen(true)}>Choose learning outcomes</Button></div>{outcomes.length ? <ul>{outcomes.map(item => <li key={item.id}>{learningOutcomeTitle(item)}{!item.active ? ' (unavailable)' : ''}</li>)}</ul> : <p>No learning outcomes assigned.</p>}</section> : null}
        {isGoal ? <GoalWritingReview disabled={busy || pickerOpen} draft={{ description, responsibilities: support, section: selectedSection?.name || (sectionId ? editor.goal?.sectionName : null), goalDate: date, outcomes: outcomes.map(item => `${learningOutcomeTitle(item)}${!item.active ? ' (unavailable in the current catalogue)' : ''}`) }} /> : null}
        <div className="ipp-goal-form-row"><label><span>{isGoal ? 'Goal date' : 'Last assessment date'}</span><input type="date" value={date} onChange={event => setDate(event.target.value)} disabled={busy} /></label>
          {!isGoal ? <div className="ipp-objective-progress-field"><StudentPlanProgress stage={progressStage(progress ? Number(progress) : null)} label="Objective progress" disabled={busy} onChange={stage => setProgress(String(stage + 1))} /></div> : null}</div>
        {!isGoal ? <fieldset className="ipp-goal-assessments" disabled={busy}><legend>Assessment procedures</legend>{response.assessmentOptions.map(option => <label key={option.value}><input type="checkbox" checked={procedures.includes(option.value)} onChange={event => setProcedures(current => event.target.checked ? [...current, option.value] : current.filter(value => value !== option.value))} /><span>{option.label}</span></label>)}</fieldset> : null}
      </div>{pickerOpen && !isGoal ? <StudentPlanKnowledgePicker baseUrl={baseUrl} goalOutcomes={editor.goal.assignedLearningOutcomes ?? []} selected={knowledge} onToggle={item => { setKnowledgeChanged(true); setKnowledge(current => current.some(row => row.id === item.id) ? current.filter(row => row.id !== item.id) : [...current, item]) }} onClose={closePicker} /> : pickerOpen ? <StudentPlanCurriculumPicker key={sectionId} lockedCurriculumId={selectedSection?.curriculumId} lockedCurriculumName={selectedSection?.curriculumName} baseUrl={baseUrl} studentGrade={studentGrade} gradeOptions={response.curriculumGrades ?? []} selected={outcomes} onToggle={item => { setOutcomesChanged(true); setOutcomes(current => current.some(row => row.id === item.id) ? current.filter(row => row.id !== item.id) : [...current, item]) }} onClose={closePicker} /> : null}</div>
      <footer><Button variant="secondary" size="small" type="button" disabled={busy} onClick={close}>Cancel</Button><Button variant="primary" size="small" type="submit" icon={<Save size={16} />} disabled={busy || pickerOpen}>{busy ? 'Saving…' : `Save ${isGoal ? 'goal' : 'objective'}`}</Button></footer>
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
