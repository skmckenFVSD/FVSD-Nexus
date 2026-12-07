import { useEffect, useId, useState } from 'react'
import { AlertTriangle, ChevronDown, ChevronUp, Download, FileDown, Printer, RefreshCw, Upload } from 'lucide-react'
import { Dialog } from './components/ui'
import { groupEmpowerGoals, overviewColour, type EmpowerOverview } from './empowerClassOverviewModel'

type Props = {
  open: boolean; onClose: () => void;
  schoolId: string; teacherId: string; teacherName: string; sectionGroup: string; schoolYear: string;
  studentDisplayMode: 'real' | 'obfuscated'
}
function achievedDate(value?: string) {
  if (!value) return '—'
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? '—' : date.toLocaleDateString('en-CA', { year: 'numeric', month: 'short', day: 'numeric', timeZone: 'UTC' })
}
export function EmpowerClassOverview({ open, onClose, schoolId, teacherId, teacherName, sectionGroup, schoolYear, studentDisplayMode }: Props) {
  const [data, setData] = useState<EmpowerOverview | null>(null)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const [refresh, setRefresh] = useState(0)
  const [ippSection, setIppSection] = useState('Empower Reading')
  const [showGoalDescriptions, setShowGoalDescriptions] = useState(false)
  const gridId = useId()
  useEffect(() => {
    if (!open || !teacherId) return
    const controller = new AbortController()
    setData(null)
    setLoading(true)
    setError('')
    const query = new URLSearchParams({ teacherId, schoolYear, ippSection })
    if (schoolId) query.set('schoolId', schoolId)
    if (sectionGroup) query.set('sectionGroup', sectionGroup)
    const load = async () => {
      const response = await fetch(`/api/program-plans/class-overview?${query}`, { credentials: 'include', cache: 'no-store', signal: controller.signal })
      if (!response.ok) {
        const problem = await response.json().catch(() => null)
        throw new Error(problem?.title ?? problem?.error ?? `${ippSection} overview could not be loaded (${response.status}).`)
      }
      if (!response.headers.get('content-type')?.includes('application/json')) throw new Error('The class overview could not be loaded. Refresh the page or try again later.')
      const result = await response.json() as EmpowerOverview
      if (!controller.signal.aborted) setData(result)
    }
    load().catch((reason: Error) => { if (!controller.signal.aborted) setError(reason.message) })
      .finally(() => { if (!controller.signal.aborted) setLoading(false) })
    return () => controller.abort()
  }, [open, schoolId, teacherId, sectionGroup, schoolYear, refresh, ippSection])
  const groups = groupEmpowerGoals(data?.goals ?? [], ippSection)
  const divisions = [...new Set(groups.map((group) => group.division))].map((division) => ({
    name: division, groups: groups.filter((group) => group.division === division),
  }))
  const students = (data?.students ?? []).map((row) => ({ ...row,
    displayName: studentDisplayMode === 'obfuscated' ? row.student.obfuscatedName || 'Student' : row.student.name,
    resultsByGoal: new Map(row.results.map((result) => [result.goalId, result])),
  })).sort((a, b) => a.displayName.localeCompare(b.displayName, 'en', { numeric: true }))

  return <Dialog open={open} onClose={onClose} title={<><small>Student Program Plans</small><span>Class overview</span></>}
    description={`${teacherName} · ${schoolYear}${sectionGroup ? ` · ${sectionGroup}` : ''} · ${ippSection}`}
    className="hd-empower-overview"
    headerActions={<>
      <button type="button" className="hd-empower-overview__button" disabled title="PDF export will be connected to the PDF compiler"><FileDown aria-hidden="true" /> Export</button>
      <button type="button" className="hd-empower-overview__button" disabled={!data || loading || Boolean(error)} onClick={() => window.print()}><Printer aria-hidden="true" /> Print</button>
      <button type="button" className="hd-empower-overview__button" disabled title="Excel template export is planned"><Download aria-hidden="true" /> Export template</button>
      <button type="button" className="hd-empower-overview__button" disabled title="Importing results from an exported Excel template is planned"><Upload aria-hidden="true" /> Import results</button>
    </>}>
    <div className="hd-class-grid__filters">
      <label><span>IPP section</span><select value={ippSection} onChange={(event) => { setData(null); setIppSection(event.target.value) }}><option>Empower Reading</option><option>Mathematics</option></select><small>Goals assigned to students in the selected class</small></label>
      <div className="hd-class-grid__view-actions">
        <button type="button" className="hd-empower-overview__button" aria-expanded={showGoalDescriptions} aria-controls={gridId} disabled={!data || loading || Boolean(error)} onClick={() => setShowGoalDescriptions((value) => !value)}>{showGoalDescriptions ? <ChevronUp aria-hidden="true" /> : <ChevronDown aria-hidden="true" />}{showGoalDescriptions ? 'Hide goal descriptions' : 'Show goal descriptions'}</button>
        <button type="button" className="hd-empower-overview__button" disabled={loading} onClick={() => setRefresh((value) => value + 1)}><RefreshCw aria-hidden="true" /> Refresh</button>
      </div>
    </div>
    {loading ? <div className="hd-live-workspace-state" role="status"><RefreshCw aria-hidden="true" />Loading {ippSection} master goals and class results…</div> : null}
    {error ? <div className="hd-live-workspace-state is-error" role="alert"><AlertTriangle aria-hidden="true" /><span>{error}</span></div> : null}
    {data && !loading && !error ? <>
      <div className="hd-empower-overview__key" aria-label={`${ippSection} rating levels`}>
        {data.levels.map((level) => <div key={level.id} style={{ backgroundColor: overviewColour(level.fillHex, '#edf2f8'), color: overviewColour(level.fontHex, '#071940') }}><strong>{level.name}</strong><span>{level.description}</span></div>)}
      </div>
      <p className="hd-empower-overview__summary">{students.length} {students.length === 1 ? 'student' : 'students'} · {data.goals.length} assigned {data.goals.length === 1 ? 'goal' : 'goals'} · Current level and date achieved. All students in the selected class scope are included. — indicates no recorded result.</p>
      <div id={gridId} className="hd-empower-overview__scroll" tabIndex={0} role="region" aria-label={`${ippSection} class results by ${ippSection === 'Mathematics' ? 'subsection and grade' : 'division and level'}`}>
        {divisions.map((division, divisionIndex) => <section className="hd-empower-overview__division" key={division.name} aria-labelledby={`empower-class-division-${divisionIndex}`}>
          <h3 id={`empower-class-division-${divisionIndex}`}>{division.name}</h3>
          {division.groups.map((group, levelIndex) => <section className="hd-empower-overview__group" key={group.key} aria-labelledby={`empower-class-level-${divisionIndex}-${levelIndex}`}>
          <h4 id={`empower-class-level-${divisionIndex}-${levelIndex}`}>{group.foundationLevel} <small>{group.goals.length} {group.goals.length === 1 ? 'goal' : 'goals'}</small></h4>
          <table>
            <colgroup><col className="hd-empower-overview__student-column" />{group.goals.map((goal) => <col key={goal.goalId} />)}</colgroup>
            <caption className="hd-empower-overview__caption">{group.division} · {group.foundationLevel}: current {ippSection} results</caption>
            <thead><tr><th scope="col" className="hd-empower-overview__student">Student</th>{group.goals.map((goal) => <th scope="col" key={goal.goalId}><strong>{goal.name}</strong><p className="hd-class-grid__goal-description" hidden={!showGoalDescriptions}>{goal.description || 'No description recorded.'}</p></th>)}</tr></thead>
            <tbody>{students.map((row) => <tr key={row.student.id}>
              <th scope="row" className="hd-empower-overview__student"><strong>{row.displayName}</strong><small>{row.student.grade || 'Grade not recorded'}{!row.planId ? ' · No plan for this year' : ''}</small></th>
              {group.goals.map((goal) => {
                const result = row.resultsByGoal.get(goal.goalId)
                const level = data.levels.find((item) => item.id === result?.currentLevelId)
                return <td key={goal.goalId}>
                  <span className="hd-empower-overview__rating" style={{ backgroundColor: overviewColour(result?.currentLevelFillHex || level?.fillHex, '#f1f5f9'), color: overviewColour(result?.currentLevelFontHex || level?.fontHex, '#071940') }}>{result?.currentLevelName || level?.name || '—'}</span>
                  <small>{achievedDate(result?.currentDate)}</small>
                </td>
              })}
            </tr>)}{!students.length ? <tr><td colSpan={group.goals.length + 1}>No students in the selected class scope.</td></tr> : null}</tbody>
          </table>
          </section>)}
        </section>)}
        {!groups.length ? <p>No {ippSection} goals are assigned to students in the selected class for this school year.</p> : null}
      </div>
    </> : null}
  </Dialog>
}
