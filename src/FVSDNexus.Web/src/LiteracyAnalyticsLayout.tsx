import { useEffect, useState } from 'react'
import { BarChart3, BookOpenText, CheckCircle2, ChevronRight, RotateCcw, School, Target, UsersRound, X } from 'lucide-react'
import { Button } from './components/ui'

type Props = {
  currentSchoolYear: string
  filtersOpen: boolean
  setFiltersOpen: (open: boolean) => void
  onContextChange: (context: { breadcrumb: string[]; filterCount: number }) => void
}

export function LiteracyAnalyticsLayout({ currentSchoolYear, filtersOpen, setFiltersOpen, onContextChange }: Props) {
  const [year, setYear] = useState(currentSchoolYear)
  const [period, setPeriod] = useState('All periods')
  const [grade, setGrade] = useState('All grades')
  const [assessment, setAssessment] = useState('TOSREC')
  const [selectedGrade, setSelectedGrade] = useState<string | null>(null)
  const startYear = Number(currentSchoolYear.slice(0, 4))
  const years = [currentSchoolYear, ...[1, 2].map(offset => `${startYear - offset} / ${startYear - offset + 1}`)]
  const grades = ['Kindergarten', ...Array.from({ length: 12 }, (_, index) => `Grade ${index + 1}`)]
  const visiblePeriods = period === 'All periods' ? ['Fall', 'Winter', 'Spring'] : [period]
  const previewGrades = grade === 'All grades' ? ['Grade 1', 'Grade 2', 'Grade 3'] : [grade]

  useEffect(() => {
    setSelectedGrade(null)
  }, [year, period, grade, assessment])
  useEffect(() => {
    onContextChange({
      breadcrumb: [assessment, year, period === 'All periods' ? '' : period, grade === 'All grades' ? '' : grade].filter(Boolean),
      filterCount: 2 + Number(period !== 'All periods') + Number(grade !== 'All grades'),
    })
  }, [assessment, year, period, grade, onContextChange])

  return <div className="hd-class-assignment hd-literacy-layout" data-filters={filtersOpen ? 'open' : 'closed'}>
    <aside className="hd-filter-rail" id="literacy-analytics-filter-rail" aria-label="Literacy analytics filters">
      <header className="hd-filter-rail__header">
        <div><span>Literacy analytics</span><h2>Filters</h2></div>
        <button type="button" aria-label="Close filters" onClick={() => setFiltersOpen(false)}><X aria-hidden="true" /></button>
      </header>
      <form className="hd-filter-rail__body" onSubmit={event => event.preventDefault()}>
        <label><span>School year</span><select value={year} onChange={event => setYear(event.target.value)}>{years.map(value => <option key={value}>{value}</option>)}</select></label>
        <label><span>Period</span><select value={period} onChange={event => setPeriod(event.target.value)}><option>All periods</option><option>Fall</option><option>Winter</option><option>Spring</option></select></label>
        <label><span>School</span><select disabled aria-describedby="literacy-school-help"><option>All permitted schools</option></select><small id="literacy-school-help">School choices will be added with live data.</small></label>
        <label><span>Grade</span><select value={grade} onChange={event => setGrade(event.target.value)}><option>All grades</option>{grades.map(value => <option key={value}>{value}</option>)}</select></label>
        <div className="hd-filter-rail__history">
          <span className="hd-filter-rail__history-title">Assessment focus</span>
          <label><span>Assessment group</span><select value={assessment} onChange={event => setAssessment(event.target.value)}><option>TOSREC</option><option>TOWRE</option><option>CTOPP</option></select></label>
        </div>
      </form>
      <footer className="hd-filter-rail__footer"><Button variant="danger-soft" size="small" icon={<RotateCcw size={16} aria-hidden="true" />} onClick={() => { setYear(currentSchoolYear); setPeriod('All periods'); setGrade('All grades'); setAssessment('TOSREC'); setSelectedGrade(null) }}>Reset filters</Button></footer>
    </aside>

    <section className="hd-literacy-dashboard" aria-labelledby="literacy-heading">
      <header className="hd-screeners-dashboard__heading">
        <div><span>Analytics</span><h1 id="literacy-heading">Literacy</h1><p>See the division picture, compare schools and grades, and focus on a cohort.</p></div>
        <div className="hd-literacy-heading-context"><span className="hd-literacy-preview-badge">Layout preview</span><strong><BookOpenText size={16} aria-hidden="true" />{assessment}</strong></div>
      </header>
      <div className="hd-literacy-dashboard__body">
        <p className="hd-literacy-preview-note" role="status">Reviewing the page layout. Values and school names are placeholders; live analytics is not connected on this page yet.</p>
        <section className="hd-screeners-summary" aria-label="Literacy summary layout">
          {([
            ['Median score', 'Selected assessment and period', BarChart3],
            ['Participation', 'Submitted assessments', UsersRound],
            ['School coverage', 'Schools represented', School],
            ['Cohorts to review', 'Groups needing closer review', Target],
          ] as const).map(([label, detail, Icon]) => <article key={label}><span>{label}</span><strong aria-label="Not connected">—</strong><small>{detail}</small><Icon aria-hidden="true" /></article>)}
        </section>

        <div className="hd-literacy-evidence">
          <section className="hd-literacy-panel hd-literacy-comparison" aria-labelledby="literacy-comparison-heading">
            <header><div><span>Compare</span><h2 id="literacy-comparison-heading">Schools and grades</h2><p>Select a grade row to review the chart layout for that cohort.</p></div><small>Median score</small></header>
            <div className="hd-literacy-comparison__scroll" role="region" tabIndex={0} aria-label="School and grade comparison layout">
              <table>
                <caption className="visually-hidden">Layout placeholders for {assessment} school and grade comparisons in {year}. No assessment values are displayed.</caption>
                <thead><tr><th rowSpan={2} scope="col">School / grade</th>{visiblePeriods.map(value => <th colSpan={2} scope="colgroup" key={value}>{value}</th>)}</tr><tr>{visiblePeriods.flatMap(value => ['Foundation', 'Curriculum'].map(cohort => <th scope="col" key={`${value}-${cohort}`}>{cohort}</th>))}</tr></thead>
                <tbody>
                  <tr className="hd-literacy-school-group"><th colSpan={1 + visiblePeriods.length * 2} scope="rowgroup"><School size={16} aria-hidden="true" />School grouping <small>Layout placeholder</small></th></tr>
                  {previewGrades.map(value => <tr key={value} className={selectedGrade === value ? 'is-selected' : undefined}>
                    <th scope="row"><button type="button" aria-pressed={selectedGrade === value} onClick={() => setSelectedGrade(current => current === value ? null : value)}><span><strong>{value}</strong><small>{year}</small></span><ChevronRight size={16} aria-hidden="true" /></button></th>
                    {visiblePeriods.flatMap(value => ['Foundation', 'Curriculum'].map(cohort => <td key={`${value}-${cohort}`}><span aria-label={`${value}, ${cohort}: not connected`}>—</span></td>))}
                  </tr>)}
                </tbody>
              </table>
            </div>
          </section>

          <section className="hd-literacy-panel hd-literacy-chart" aria-labelledby="literacy-chart-heading">
            <header><div><span>{selectedGrade ? 'Selected cohort' : 'Overview'}</span><h2 id="literacy-chart-heading">Performance by period</h2><p>{selectedGrade ? `${selectedGrade} · ${year}` : `All selected grades · ${year}`}</p></div>{selectedGrade ? <Button variant="ghost" size="small" onClick={() => setSelectedGrade(null)}>Clear focus</Button> : null}</header>
            <div className="hd-literacy-chart__body">
              <div className="hd-literacy-chart__legend"><span>Foundation</span><span>Curriculum</span></div>
              <div className="hd-literacy-chart__placeholder" aria-label="Chart layout placeholder; no data">
                {visiblePeriods.map(value => <div key={value}><div className="hd-literacy-chart__empty-bars" aria-hidden="true"><i /><i /></div><strong>{value}</strong></div>)}
              </div>
              <p>Chart values and descriptive-term colours will appear here after the layout is approved.</p>
            </div>
          </section>
        </div>

        <section className="hd-literacy-next-step"><CheckCircle2 size={20} aria-hidden="true" /><div><strong>From overview to detail</strong><p>Use the filters to narrow the scope, compare the grade rows, then review a cohort in the chart alongside.</p></div></section>
      </div>
    </section>
  </div>
}
