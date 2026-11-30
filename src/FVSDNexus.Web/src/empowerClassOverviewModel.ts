export type EmpowerRating = { id: string; name: string; description: string; fillHex: string; fontHex: string; sortOrder: number }
export type EmpowerGoal = {
  goalId: string; name: string; alias: string; description: string; foundationLevel: string; division: string;
  subsection?: string; sortOrder: number; currentLevelId?: string; currentLevelName?: string;
  currentLevelFillHex?: string; currentLevelFontHex?: string; currentDate?: string; progressId?: string; eTag?: string
}
export type EmpowerOverview = {
  schoolYear: string; levels: EmpowerRating[]; goals: EmpowerGoal[];
  students: Array<{ student: { id: string; name: string; obfuscatedName?: string; grade?: string }; planId?: string; teacherSectionId: string; canEdit: boolean; results: EmpowerGoal[] }>
}

export function groupEmpowerGoals(goals: EmpowerGoal[], ippSection = 'Empower Reading') {
  const groups = new Map<string, { key: string; division: string; foundationLevel: string; goals: EmpowerGoal[] }>()
  for (const goal of new Map(goals.map((goal) => [goal.goalId, goal])).values()) {
    const key = JSON.stringify([goal.division, goal.foundationLevel])
    const group = groups.get(key) ?? { key, division: goal.division, foundationLevel: goal.foundationLevel, goals: [] }
    group.goals.push(goal)
    groups.set(key, group)
  }
  const compare = (a: string, b: string) => a.localeCompare(b, 'en', { numeric: true, sensitivity: 'base' })
  const gradeOrder = (label: string) => /pre[-\s]?k/i.test(label) ? -1 : /kindergarten|^k$/i.test(label) ? 0 : Number(label.match(/\d+/)?.[0] ?? 100)
  return [...groups.values()].sort((a, b) => compare(a.division, b.division)
    || (ippSection === 'Mathematics' ? gradeOrder(a.foundationLevel) - gradeOrder(b.foundationLevel) : 0)
    || compare(a.foundationLevel, b.foundationLevel))
    .map((group) => ({ ...group, goals: group.goals.sort((a, b) => compare(a.subsection ?? '', b.subsection ?? '') || a.sortOrder - b.sortOrder || compare(a.name, b.name)) }))
}

export function overviewColour(value: string | undefined, fallback: string) {
  const hex = value?.replace(/^#/, '') ?? ''
  return /^[0-9a-f]{6}$/i.test(hex) ? `#${hex}` : fallback
}
