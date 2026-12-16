export type AdministrationPage = 'class-assignments' | 'assessments' | 'student-connectivity' | 'individual-plans'
export type AdministrationScope = { schoolId: string; sectionGroup: string; courseNumber: string; teacherId: string }
export const emptyAdministrationScope: AdministrationScope = { schoolId: '', sectionGroup: '', courseNumber: '', teacherId: '' }

// Connectivity shares School only. Preserve the destination's own filters at the
// same school; a changed school clears its dependent selections.
export function receivedAdministrationScope(current: AdministrationScope, incoming: AdministrationScope, schoolOnly: boolean): AdministrationScope {
  return schoolOnly ? incoming.schoolId === current.schoolId ? { ...current } : { ...emptyAdministrationScope, schoolId: incoming.schoolId } : { ...incoming }
}

export function updateAdministrationScope(current: AdministrationScope, patch: Partial<AdministrationScope>): AdministrationScope {
  let next = { ...current }
  if (patch.schoolId !== undefined && patch.schoolId !== current.schoolId) next = { ...emptyAdministrationScope }
  else if (patch.sectionGroup !== undefined && patch.sectionGroup !== current.sectionGroup) next = { ...next, courseNumber: '', teacherId: '' }
  else if (patch.courseNumber !== undefined && patch.courseNumber !== current.courseNumber) next.teacherId = ''
  return { ...next, ...patch }
}

export function compatibleAdministrationScope(scope: AdministrationScope, schools: readonly { id: string }[], defaultSchoolId: string | null,
  schoolLocked: boolean, allowedGroups?: readonly string[]): AdministrationScope {
  const schoolId = schoolLocked ? defaultSchoolId ?? '' : schools.some(school => school.id === scope.schoolId) ? scope.schoolId : ''
  if (schoolId !== scope.schoolId || !schoolId) return { ...emptyAdministrationScope, schoolId }
  const group = scope.sectionGroup.trim().toLowerCase() === 'mathematics' ? 'Numeracy' : scope.sectionGroup
  const sectionGroup = !allowedGroups || allowedGroups.includes(group) ? group : ''
  return { ...scope, schoolId, sectionGroup, courseNumber: sectionGroup === group ? scope.courseNumber : '' }
}
