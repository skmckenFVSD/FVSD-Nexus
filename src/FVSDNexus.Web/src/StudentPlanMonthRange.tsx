import { useId } from 'react'
import type { CSSProperties } from 'react'
import { movePlanMonthBoundary, schoolYearMonths } from './planMonthRange'
import type { PlanMonthRange } from './planMonthRange'

export function StudentPlanMonthRange({ schoolYear, value, onChange, disabled = false }: {
  schoolYear: string
  value: PlanMonthRange
  onChange: (value: PlanMonthRange) => void
  disabled?: boolean
}) {
  const labelId = useId()
  const helpId = useId()
  const months = schoolYearMonths(schoolYear)
  const start = months?.[value.startMonth]
  const end = months?.[value.endMonth]
  const label = (month: typeof start) => month ? `${month.name} ${month.year}` : 'School year unavailable'
  const rangeStyle = { '--month-start': `${value.startMonth / 9 * 100}%`, '--month-end': `${value.endMonth / 9 * 100}%` } as CSSProperties
  return <section className="ipp-compose-option ipp-compose-month-filter" role="group" aria-labelledby={labelId} aria-describedby={helpId}>
    <h4 id={labelId}>Filter Between Months</h4>
    <output className="ipp-compose-month-selection" aria-live="polite">{start && end ? `${start.shortName} ${start.year} – ${end.shortName} ${end.year}` : 'School year unavailable'}</output>
    <div className="ipp-compose-month-slider" style={rangeStyle}>
      <div className="ipp-compose-month-track" aria-hidden="true"><span /></div>
      <div className="ipp-compose-month-ticks" aria-hidden="true">{(months ?? []).map((month, index) => <span key={month.name} title={`${month.name} ${month.year}`} style={{ left: `${index / 9 * 100}%` }}><i /><small>{month.shortName}</small></span>)}</div>
      <input className={`ipp-compose-month-start${value.startMonth > 7 ? ' is-front' : ''}`} type="range" min={0} max={9} step={1} value={value.startMonth}
        aria-label="From month" aria-valuetext={label(start)} aria-valuemax={value.endMonth} aria-describedby={helpId} disabled={!months || disabled}
        onChange={event => onChange(movePlanMonthBoundary(value, 'start', Number(event.target.value)))} />
      <input className="ipp-compose-month-end" type="range" min={0} max={9} step={1} value={value.endMonth}
        aria-label="Through month" aria-valuetext={label(end)} aria-valuemin={value.startMonth} aria-describedby={helpId} disabled={!months || disabled}
        onChange={event => onChange(movePlanMonthBoundary(value, 'end', Number(event.target.value)))} />
    </div>
    <p id={helpId}>Filters ORF, Word Study, Writing Snapshot, Strengths and Teacher Comments. Word Study includes overlapping and ongoing records.</p>
  </section>
}
