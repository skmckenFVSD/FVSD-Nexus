import { useEffect, useState } from 'react'
import { ClassAssignmentWorkspaceV2 } from './ClassAssignmentWorkspaceV2'
import { StudentScreenersDashboard } from './StudentScreenersDashboard'
import { StudentConnectivityDashboard } from './StudentConnectivityDashboard'
import { StudentProgramPlansDashboard } from './StudentProgramPlansDashboard'
import { AdministrationFiltersProvider } from './AdministrationFilters'
import { IppPreview } from './IppPreview'
import type { IppPreviewContext } from './IppPreview'
import type { AdministrationPage } from './administrationFilterScope'

type PageContext = { breadcrumb: string[]; filterCount: number }
type Props = {
  activePage: AdministrationPage | null; filtersOpen: boolean; setFiltersOpen: (open: boolean) => void
  effectiveRole: string; scopeKey: string; currentSchoolYear: string; studentDisplayMode: 'real' | 'obfuscated'
  planContext: IppPreviewContext | null; onOpenIpp: (context: IppPreviewContext | null) => void
  onClassContext: (context: PageContext) => void; onScreenersContext: (context: PageContext) => void; onConnectivityContext: (context: PageContext) => void; onPlansContext: (context: PageContext) => void
}

export function AdministrationWorkspace(props: Props) {
  return <AdministrationFiltersProvider><RetainedAdministrationWorkspace {...props} /></AdministrationFiltersProvider>
}

function RetainedAdministrationWorkspace({ activePage, filtersOpen, setFiltersOpen, effectiveRole, scopeKey, currentSchoolYear,
  studentDisplayMode, planContext, onOpenIpp, onClassContext, onScreenersContext, onConnectivityContext, onPlansContext }: Props) {
  const [visited, setVisited] = useState<Set<AdministrationPage>>(() => new Set(activePage ? [activePage] : []))
  useEffect(() => { if (activePage) setVisited(previous => previous.has(activePage) ? previous : new Set([...previous, activePage])) }, [activePage])
  const opened = (page: AdministrationPage) => visited.has(page) || activePage === page
  return <>
    {opened('class-assignments') ? <ClassAssignmentWorkspaceV2 hidden={activePage !== 'class-assignments' || Boolean(planContext)}
      filtersOpen={filtersOpen} setFiltersOpen={setFiltersOpen} onContextChange={onClassContext}
      studentDisplayMode={studentDisplayMode} currentSchoolYear={currentSchoolYear} onOpenIpp={onOpenIpp} /> : null}
    {opened('assessments') ? <StudentScreenersDashboard hidden={activePage !== 'assessments' || Boolean(planContext)}
      filtersOpen={filtersOpen} setFiltersOpen={setFiltersOpen} effectiveRole={effectiveRole}
      studentDisplayMode={studentDisplayMode} onContextChange={onScreenersContext} /> : null}
    {opened('individual-plans') ? <StudentProgramPlansDashboard hidden={activePage !== 'individual-plans' || Boolean(planContext)}
      filtersOpen={filtersOpen} setFiltersOpen={setFiltersOpen} effectiveRole={effectiveRole} scopeKey={scopeKey}
      currentSchoolYear={currentSchoolYear} studentDisplayMode={studentDisplayMode} onContextChange={onPlansContext} onOpenIpp={onOpenIpp} /> : null}
    {opened('student-connectivity') ? <StudentConnectivityDashboard hidden={activePage !== 'student-connectivity' || Boolean(planContext)}
      filtersOpen={filtersOpen} setFiltersOpen={setFiltersOpen} effectiveRole={effectiveRole}
      studentDisplayMode={studentDisplayMode} onContextChange={onConnectivityContext} /> : null}
    {planContext && activePage ? <IppPreview context={planContext} backLabel={activePage === 'individual-plans' ? 'Student Program Plans' : undefined}
      onBackToClassAssignment={() => onOpenIpp(null)} /> : null}
  </>
}
