import { useState } from 'react'
import { RefreshCw, X } from 'lucide-react'
import { Button } from './components/ui'
import { curriculumTitle, useCurriculumItems } from './StudentPlanCurriculumPicker'
import type { CurriculumItem } from './StudentPlanCurriculumPicker'
import { LinkedKnowledgeItem } from './LinkedKnowledgeItem'

export function StudentPlanKnowledgePicker({ baseUrl, goalOutcomes, selected, onToggle, onClose }: {
  baseUrl: string; goalOutcomes: CurriculumItem[]; selected: CurriculumItem[];
  onToggle: (item: CurriculumItem) => void; onClose: () => void;
}) {
  const [outcomeId, setOutcomeId] = useState('')
  const knowledge = useCurriculumItems(baseUrl, 'knowledge', outcomeId)
  return <aside className="ipp-curriculum-rail ipp-knowledge-picker" aria-label="Choose knowledge, understanding and skills">
    <header><div><strong>Knowledge, understanding and skills</strong><span>{selected.length} selected · changes save with the objective</span></div><Button variant="ghost" size="small" aria-label="Close knowledge, understanding and skills picker" onClick={onClose}><X size={16} /></Button></header>
    <div className="ipp-curriculum-rail-scroll">
      <label><span>Learning outcome</span><select value={outcomeId} disabled={!goalOutcomes.some(item => item.active)} onChange={event => setOutcomeId(event.target.value)}><option value="">Choose a learning outcome</option>{goalOutcomes.map(item => <option key={item.id} value={item.id} disabled={!item.active}>{curriculumTitle(item)}{!item.active ? ' (unavailable)' : ''}</option>)}</select></label>
      {!goalOutcomes.length ? <p>Assign learning outcomes to the goal first. You can then select the knowledge, understanding and skills that support this objective.</p> : null}
      {selected.length ? <section className="ipp-curriculum-selected"><h3>Selected knowledge, understanding and skills</h3>{selected.map(item => <div key={item.id}><span>{curriculumTitle(item)}{!item.active ? ' (unavailable)' : item.learningOutcomeId && !goalOutcomes.some(outcome => outcome.id === item.learningOutcomeId) ? ' (learning outcome no longer assigned to this goal)' : ''}</span><Button variant="ghost" size="small" aria-label={`Unselect ${curriculumTitle(item)}`} onClick={() => onToggle(item)}><X size={16} /></Button></div>)}</section> : null}
      {knowledge.loading ? <p role="status"><RefreshCw className="spin" size={16} /> Loading knowledge, understanding and skills…</p> : null}
      {knowledge.error ? <div className="error-banner" role="alert"><span>{knowledge.error}</span><Button variant="secondary" size="small" onClick={knowledge.retry}>Try again</Button></div> : null}
      {outcomeId && !knowledge.loading && !knowledge.error && !knowledge.items.length ? <p>No knowledge, understanding or skills are available for this learning outcome.</p> : null}
      {knowledge.items.map(item => <article key={item.id} className={`ipp-linked-knowledge-item${selected.some(row => row.id === item.id) ? ' selected' : ''}`}><label className="ipp-linked-knowledge-choice"><input type="checkbox" checked={selected.some(row => row.id === item.id)} onChange={() => onToggle(item)} /><span>{curriculumTitle(item)}</span></label><LinkedKnowledgeItem item={item} /></article>)}
    </div>
    <footer><Button variant="secondary" size="small" onClick={onClose}>Done</Button></footer>
  </aside>
}
