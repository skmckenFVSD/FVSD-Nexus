import { useId } from 'react'
import type { CSSProperties } from 'react'

export const progressStages = ['Not yet started', 'Little progress', 'Some progress', 'Good progress', 'Completed']
// Descriptive Terms palette: Very Poor, Poor, Average, Above Average; neutral for unstarted.
const colours = ['#CBD5E1', '#FF0000', '#ED7D31', '#92D050', '#00B050']
export function progressStage(value: number | null | undefined): number | null {
  return value != null && Number.isInteger(value) && value >= 1 && value <= 5 ? value - 1 : null
}
function stageLabel(stage: number | null) {
  if (stage === null) return 'Not recorded'
  return Number.isInteger(stage) ? progressStages[stage] : `Between ${progressStages[Math.floor(stage)].toLocaleLowerCase()} and ${progressStages[Math.ceil(stage)].toLocaleLowerCase()}`
}

export function StudentPlanProgress({ stage, label, onChange, disabled = false, emptyLabel = 'Not recorded', showEmptyMarker = false }: {
  stage: number | null; label: string; onChange?: (stage: number) => void; disabled?: boolean; emptyLabel?: string; showEmptyMarker?: boolean;
}) {
  const labelId = useId(), statusId = useId()
  const text = stage === null ? emptyLabel : stageLabel(stage)
  return <div className={`ipp-stage-progress${onChange ? ' editable' : ''}`}>
    <div className="ipp-stage-progress-caption"><span id={labelId}>{label}</span><strong id={statusId}>{text}</strong></div>
    <div className="ipp-stage-progress-scale" role={!onChange && stage !== null ? 'meter' : undefined} aria-label={!onChange ? `${label}: ${text}` : undefined} aria-valuemin={!onChange && stage !== null ? 0 : undefined} aria-valuemax={!onChange && stage !== null ? 4 : undefined} aria-valuenow={!onChange && stage !== null ? stage : undefined} aria-valuetext={!onChange && stage !== null ? text : undefined}>
      <div className="ipp-stage-progress-track" aria-hidden="true">{colours.map((colour, index) => <span key={colour} style={{ backgroundColor: colour }} className={stage !== null && Math.round(stage) === index ? 'current' : ''} />)}</div>
      {onChange ? <input type="range" min={0} max={4} step={1} value={stage ?? 0} aria-labelledby={labelId} aria-describedby={statusId} aria-valuetext={text} disabled={disabled} onChange={event => onChange(Number(event.target.value))} onKeyDown={event => { if (stage === null && (event.key === 'Home' || event.key === 'ArrowLeft' || event.key === 'ArrowDown')) { event.preventDefault(); onChange(0) } }} onPointerUp={event => { if (stage === null && event.currentTarget.value === '0') onChange(0) }} /> : stage !== null || showEmptyMarker ? <span className="ipp-stage-progress-marker" aria-hidden="true" style={{ '--progress-position': `calc(${10 + (stage ?? 0) * 20}% + ${((stage ?? 0) - 2) * 0.6}px)` } as CSSProperties} /> : null}
    </div>
    <div className="ipp-stage-progress-labels" aria-hidden="true">{progressStages.map(value => <span key={value}>{value}</span>)}</div>
  </div>
}
