import { useEffect, useId, useState } from 'react'
import { BookOpen, ChevronDown, RefreshCw, X } from 'lucide-react'
import { Button } from './components/ui'
import { LinkedKnowledgeItem } from './LinkedKnowledgeItem'

export type CurriculumItem = { id: string; name: string; title: string; description: string; sortOrder: number; curriculumId: string | null; curriculumName: string | null; grade: number | null; gradeLabel: string | null; knowledge?: string | null; understanding?: string | null; skillsAndProcedures?: string | null; active: boolean; organizingIdeaTitle?: string | null; learningOutcomeId?: string | null }
export function curriculumText(value: string) {
  return new DOMParser().parseFromString(value.replace(/<\/(p|li|div)>|<br\s*\/?>/gi, '\n'), 'text/html').body.textContent?.trim() ?? ''
}
export function curriculumTitle(item: CurriculumItem) { return curriculumText(item.title || item.description || item.name) }

export function learningOutcomeTitle(item: CurriculumItem) {
  const grade = item.gradeLabel || (item.grade === 0 ? 'Kindergarten' : item.grade != null ? `Grade ${item.grade}` : '')
  return `${grade ? `${grade}: ` : ''}${curriculumTitle(item)}`
}

export function useCurriculumItems(baseUrl: string, level: string, parentId?: string, questionFilters?: string) {
  const [items, setItems] = useState<CurriculumItem[]>([])
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const [retry, setRetry] = useState(0)
  const [loadedKey, setLoadedKey] = useState('')
  const enabled = level === 'ideas' || Boolean(parentId || questionFilters)
  const requestKey = `${baseUrl}|${level}|${parentId ?? ''}|${questionFilters ?? ''}`
  useEffect(() => {
    setItems([]); setError('')
    if (!enabled) { setLoading(false); return }
    const controller = new AbortController(); setLoading(true)
    fetch(`${baseUrl}/goals/curriculum/${level}${questionFilters ? `?${questionFilters}` : parentId ? `?parentId=${encodeURIComponent(parentId)}` : ''}`, { credentials: 'include', signal: controller.signal })
      .then(async response => { if (!response.ok) { const problem = await response.json() as { title?: string }; throw new Error(problem.title || 'Curriculum could not be loaded.') } return response.json() as Promise<CurriculumItem[]> })
      .then(data => { if (!controller.signal.aborted) setItems(data) })
      .catch(cause => { if (!controller.signal.aborted) setError(cause instanceof Error ? cause.message : 'Curriculum could not be loaded.') })
      .finally(() => { if (!controller.signal.aborted) { setLoadedKey(requestKey); setLoading(false) } })
    return () => controller.abort()
  }, [baseUrl, level, parentId, questionFilters, retry, enabled, requestKey])
  return { items: enabled && loadedKey === requestKey ? items : [], loading: enabled && (loading || loadedKey !== requestKey), error: enabled && loadedKey === requestKey ? error : '', retry: () => setRetry(value => value + 1) }
}

export function StudentPlanCurriculumPicker({ baseUrl, studentGrade, gradeOptions, selected, onToggle, onClose, lockedCurriculumId, lockedCurriculumName }: { baseUrl: string; lockedCurriculumId?: string | null; lockedCurriculumName?: string | null; studentGrade?: string | null; gradeOptions: { value: number; label: string }[]; selected: CurriculumItem[]; onToggle: (item: CurriculumItem) => void; onClose: () => void }) {
  const [chosenCurriculum, setCurriculum] = useState('')
  const curriculum = lockedCurriculumId || chosenCurriculum
  const [grade, setGrade] = useState(() => {
    const value = studentGrade?.trim() ?? ''
    if (/^(K|KG|Kindergarten)$/i.test(value)) return '0'
    const match = value.match(/^(?:Grade\s*)?(\d{1,2})$/i)
    return match ? String(Number(match[1])) : String(gradeOptions.find(option => option.label.toLocaleLowerCase() === value.toLocaleLowerCase())?.value ?? '')
  })
  const [questionId, setQuestionId] = useState(''), [inspectId, setInspectId] = useState('')
  const [outcomesOpen, setOutcomesOpen] = useState(false)
  const outcomeDropdownId = useId()
  const ideas = useCurriculumItems(baseUrl, 'ideas')
  const questionFilters = curriculum && grade !== '' ? `curriculumId=${encodeURIComponent(curriculum)}&grade=${encodeURIComponent(grade)}` : undefined
  const questions = useCurriculumItems(baseUrl, 'questions', undefined, questionFilters)
  const outcomes = useCurriculumItems(baseUrl, 'outcomes', questionId), knowledge = useCurriculumItems(baseUrl, 'knowledge', inspectId)
  const curricula = [...new Map(ideas.items.filter(item => item.curriculumId).map(item => [item.curriculumId!, item.curriculumName || 'Curriculum'])).entries()].sort((a, b) => a[1].localeCompare(b[1]))
  const reset = () => { setQuestionId(''); setInspectId(''); setOutcomesOpen(false) }
  const inspected = outcomes.items.find(item => item.id === inspectId)
  return <aside className="ipp-curriculum-rail" aria-label="Choose learning outcomes" onKeyDown={event => { if (event.key === 'Enter' && event.target instanceof HTMLInputElement) event.preventDefault() }}>
    <header><div><strong>Choose learning outcomes</strong><span>{selected.length} selected · changes save with the goal</span></div><Button variant="ghost" size="small" aria-label="Close curriculum picker" onClick={onClose}><X size={16} /></Button></header>
    <div className="ipp-curriculum-rail-scroll">

      <div className="ipp-curriculum-filters">
        <label><span>Curriculum</span><select value={curriculum} disabled={Boolean(lockedCurriculumId) || ideas.loading || !curricula.length} onChange={event => { setCurriculum(event.target.value); reset() }}><option value="">Choose curriculum</option>{lockedCurriculumId && !curricula.some(([id]) => id === lockedCurriculumId) ? <option value={lockedCurriculumId}>{lockedCurriculumName || 'Section curriculum'}</option> : null}{curricula.map(([id, name]) => <option key={id} value={id}>{name}</option>)}</select>{lockedCurriculumId ? <small>Curriculum is set by the selected section.</small> : null}</label>
        <label><span>Grade</span><select value={grade} disabled={!curriculum} onChange={event => { setGrade(event.target.value); reset() }}><option value="">Choose grade</option>{gradeOptions.map(option => <option key={option.value} value={option.value}>{option.label}</option>)}</select></label>
      </div>
      <label><span>Guiding question</span><select value={questionId} disabled={!questionFilters || questions.loading} onChange={event => { setQuestionId(event.target.value); setInspectId(''); setOutcomesOpen(false) }}><option value="">{questionFilters ? 'Choose a guiding question' : 'Choose curriculum and grade first'}</option>{[...new Set(questions.items.map(item => item.organizingIdeaTitle || 'Guiding questions'))].map(title => <optgroup label={title} key={title}>{questions.items.filter(item => (item.organizingIdeaTitle || 'Guiding questions') === title).map(item => <option key={item.id} value={item.id}>{curriculumTitle(item)}</option>)}</optgroup>)}</select></label>

      {[ideas, questions, outcomes, knowledge].some(source => source.loading) ? <p role="status"><RefreshCw className="spin" size={16} /> Loading curriculum…</p> : null}
      {[ideas, questions, outcomes, knowledge].filter(source => source.error).map((source, index) => <div className="error-banner" role="alert" key={index}><span>{source.error}</span><Button variant="secondary" size="small" onClick={source.retry}>Try again</Button></div>)}
      {questionFilters && !questions.loading && !questions.error && !questions.items.length ? <p>No guiding questions are available for this curriculum and grade. You can choose any other grade.</p> : null}

      <section className="ipp-curriculum-outcome-dropdown">
        <span id={`${outcomeDropdownId}-label`}>Learning outcomes</span>
        <Button variant="secondary" size="small" className="ipp-curriculum-outcome-trigger" disabled={!questionId || outcomes.loading || Boolean(outcomes.error)} aria-labelledby={`${outcomeDropdownId}-label ${outcomeDropdownId}-value`} aria-expanded={outcomesOpen} aria-controls={outcomeDropdownId} onClick={() => setOutcomesOpen(value => !value)}><span id={`${outcomeDropdownId}-value`}>{!questionId ? 'Choose a guiding question first' : outcomes.loading ? 'Loading learning outcomes…' : `${outcomes.items.filter(item => selected.some(row => row.id === item.id)).length} selected · choose learning outcomes`}</span><ChevronDown size={16} aria-hidden="true" /></Button>
        {outcomesOpen && questionId && !outcomes.loading ? <div id={outcomeDropdownId} className="ipp-curriculum-outcome-options" role="group" aria-labelledby={`${outcomeDropdownId}-label`}>
          {!outcomes.items.length ? <p>No learning outcomes are available for this guiding question.</p> : null}
          {outcomes.items.map(item => <div key={item.id} className={`ipp-curriculum-outcome${selected.some(row => row.id === item.id) ? ' selected' : ''}`}><label><input type="checkbox" checked={selected.some(row => row.id === item.id)} onChange={() => onToggle(item)} /><span>{curriculumTitle(item)}</span></label>{item.description && curriculumText(item.description) !== curriculumTitle(item) ? <p>{curriculumText(item.description)}</p> : null}<Button variant="secondary" size="small" icon={<BookOpen size={16} />} aria-expanded={inspectId === item.id} onClick={() => { setInspectId(value => value === item.id ? '' : item.id); setOutcomesOpen(false) }}>View knowledge and skills</Button></div>)}
        </div> : null}
      </section>
      {selected.length ? <section className="ipp-curriculum-selected"><h3>Selected learning outcomes</h3>{selected.map(item => <div key={item.id}><span>{curriculumTitle(item)}{!item.active ? ' (unavailable)' : ''}</span><Button variant="ghost" size="small" aria-label={`Unselect ${curriculumTitle(item)}`} onClick={() => onToggle(item)}><X size={16} /></Button></div>)}</section> : null}
      {inspected ? <section className="ipp-curriculum-knowledge"><h3>Knowledge and skills</h3><p>{curriculumTitle(inspected)}</p>{knowledge.items.map(item => <article className="ipp-linked-knowledge-item" key={item.id}><h4>{curriculumTitle(item)}</h4><LinkedKnowledgeItem item={item} /></article>)}{!knowledge.loading && !knowledge.error && !knowledge.items.length ? <p>No knowledge or skills are available for this learning outcome.</p> : null}</section> : null}
    </div>
    <footer><Button variant="secondary" size="small" onClick={onClose}>Done</Button></footer>
  </aside>
}
