import { Button } from './components/ui'

export const reportAssessmentGroups = ['TOSREC', 'TOSWRF', 'TOWRE', 'WRAT-5', 'CTOPP']
export type ScreenerReportAssessment = { id: string; name: string; group: string; reportTitle: string; curriculum: string; sortOrder: number }
export type ScreenerReportOptions = { schoolYears: string[]; assessmentTypes: ScreenerReportAssessment[] }
export type ScreenerReportFiltersValue = { periods: string[] | null;
  groups: string[] | null; assessmentTypes: string[] | null }
export type ScreenerReportStudent = { id: string; name: string; obfuscatedName?: string; grade?: string; gradeValue?: number; resultCount: number }
export type ScreenerReportResults = { schoolYear: string; teacherSectionId: string; students: ScreenerReportStudent[]; unavailableTypes: string[]; resultToken?: string }
export const defaultReportTypes = (types: ScreenerReportAssessment[]) => types.filter(type => type.group !== 'CTOPP' || type.name.endsWith('(PA)')).map(type => type.id)

export function ReportMultipleSelect({ label, options, value, onChange, disabled = false }: {
  label: string; options: { value: string; label: string }[]; value: string[] | null; onChange: (value: string[] | null) => void; disabled?: boolean
}) {
  const selected = value === null ? options.map(option => option.value) : value.filter(item => options.some(option => option.value === item))
  const all = options.length > 0 && selected.length === options.length
  return <fieldset className="report-multiple-select" disabled={disabled}><legend>{label}</legend>
    <details key={String(disabled)}><summary aria-label={`${label}: ${all ? 'All' : `${selected.length} selected`}`}
      aria-disabled={disabled} tabIndex={disabled ? -1 : 0} onClick={event => { if (disabled) event.preventDefault() }}>
      {all ? 'All' : selected.length === 1 ? options.find(option => option.value === selected[0])?.label : `${selected.length} selected`}
    </summary><div className="report-multiple-select__choices">
      <div className="report-multiple-select__actions"><Button variant="secondary" size="small" aria-pressed={all} onClick={() => onChange(null)}>All</Button>
        <Button variant="secondary" size="small" onClick={() => onChange([])}>Clear</Button></div>
      {options.map(option => <label key={option.value}><input type="checkbox" checked={selected.includes(option.value)} onChange={event =>
        onChange(event.target.checked ? [...selected, option.value] : selected.filter(item => item !== option.value))} /><span>{option.label}</span></label>)}
      {!options.length ? <p>No choices available.</p> : null}
    </div></details>
  </fieldset>
}

export function ScreenerReportFilters({ options, value, onChange, loading, disabled = false }: { options: ScreenerReportOptions | null;
  value: ScreenerReportFiltersValue; onChange: (value: ScreenerReportFiltersValue) => void; loading: boolean; disabled?: boolean }) {
  const availableGroups = reportAssessmentGroups.filter(group => options?.assessmentTypes.some(type => type.group === group))
  const groups = (value.groups ?? availableGroups).filter(group => availableGroups.includes(group))
  const types = (options?.assessmentTypes ?? []).filter(type => groups.includes(type.group))
  return <div className="screener-report-filters">
    <ReportMultipleSelect label="Period" value={value.periods} disabled={disabled || loading} onChange={periods => onChange({ ...value, periods })}
      options={['Fall', 'Winter', 'Spring'].map((label, index) => ({ label, value: String(index + 1) }))} />
    <ReportMultipleSelect label="Assessment Group" value={value.groups} disabled={disabled || loading || !options}
      onChange={groups => onChange({ ...value, groups, assessmentTypes: defaultReportTypes((options?.assessmentTypes ?? []).filter(type => groups === null || groups.includes(type.group))) })} options={availableGroups.map(group => ({ value: group, label: group }))} />
    <ReportMultipleSelect label="Assessment Type" value={value.assessmentTypes} disabled={disabled || loading || !options || !types.length}
      onChange={assessmentTypes => onChange({ ...value, assessmentTypes })} options={types.map(type => ({ value: type.id, label: `${type.group} · ${type.name}` }))} />
  </div>
}
