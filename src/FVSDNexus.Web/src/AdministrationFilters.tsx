import { createContext, useCallback, useContext, useEffect, useRef, useState } from 'react'
import type { ReactNode } from 'react'
import { emptyAdministrationScope, updateAdministrationScope } from './administrationFilterScope'
import type { AdministrationPage, AdministrationScope } from './administrationFilterScope'

type SharedScope = { version: number; source: AdministrationPage | null; scope: AdministrationScope }
const initial: SharedScope = { version: 0, source: null, scope: emptyAdministrationScope }
const AdministrationFilters = createContext({ value: initial, publish: (_page: AdministrationPage, _patch: Partial<AdministrationScope>) => {} })

export function AdministrationFiltersProvider({ children }: { children: ReactNode }) {
  const [value, setValue] = useState(initial)
  const publish = useCallback((source: AdministrationPage, patch: Partial<AdministrationScope>) => {
    setValue(previous => ({ version: previous.version + 1, source, scope: updateAdministrationScope(previous.scope, patch) }))
  }, [])
  return <AdministrationFilters.Provider value={{ value, publish }}>{children}</AdministrationFilters.Provider>
}

export function useAdministrationFilters(page: AdministrationPage, active: boolean, ready: boolean, apply: (scope: AdministrationScope, schoolOnly: boolean) => void) {
  const { value, publish } = useContext(AdministrationFilters)
  const appliedVersion = useRef(0)
  useEffect(() => {
    if (!active || !ready || appliedVersion.current === value.version) return
    appliedVersion.current = value.version
    if (value.source !== page) apply(value.scope, value.source === 'student-connectivity')
  }, [active, ready, value, page, apply])
  return useCallback((patch: Partial<AdministrationScope>) => publish(page, page === 'student-connectivity' ? { schoolId: patch.schoolId } : patch), [page, publish])
}
