import { pageBreakControl } from './planCompositionOptions'

type Module = { id: string; name: string; compiledPageBreak?: boolean }
export type ComposerCardState = {
  excludedIds: Set<string>
  pageBreakOverrides: Record<string, boolean>
  detailsOverrides: Record<string, boolean>
  writingSnapshotsAtEnd: boolean
  writingWordSnapshotsAtEnd: boolean
  goalObjectiveDetails: boolean
  goalCurriculumDetails: boolean
  commentsInline: boolean
}
type ModulePreferences = {
  print: boolean; pageBreak: boolean; details: boolean
  objectiveDetails: boolean; curriculumDetails: boolean; inline: boolean
  snapshotsAtEnd: boolean; wordSnapshotsAtEnd: boolean
}
export type ComposerPreferences = { version: 1; modules: Record<string, ModulePreferences> }
const guid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
const fields = ['print', 'pageBreak', 'details', 'objectiveDetails', 'curriculumDetails', 'inline', 'snapshotsAtEnd', 'wordSnapshotsAtEnd'] as const

export function captureComposerPreferences(modules: Module[], state: ComposerCardState): ComposerPreferences {
  return { version: 1, modules: Object.fromEntries(modules.filter(module => module.name !== 'Student Details').map(module => [module.id.toLowerCase(), {
    print: !state.excludedIds.has(module.id),
    // Save the Full-layout choice even while compression/Inline suppresses it.
    pageBreak: pageBreakControl(module, true, false, state.pageBreakOverrides).selected,
    details: state.detailsOverrides[module.id] ?? true,
    objectiveDetails: module.name === 'Goals and Objectives' && state.goalObjectiveDetails,
    curriculumDetails: module.name === 'Goals and Objectives' && state.goalCurriculumDetails,
    inline: module.name === 'Teacher Comment and Next Steps' && state.commentsInline,
    snapshotsAtEnd: module.name === 'Writing Snapshot' && state.writingSnapshotsAtEnd,
    wordSnapshotsAtEnd: module.name === 'Writing Snapshot' && !state.writingSnapshotsAtEnd && state.writingWordSnapshotsAtEnd,
  }])) }
}

export function readComposerPreferences(value: unknown): ComposerPreferences {
  const invalid = () => new Error('The saved module preferences could not be read or use an unsupported version. Your current choices have been left unchanged.')
  if (!value || typeof value !== 'object' || !('version' in value) || value.version !== 1
    || !('modules' in value) || !value.modules || typeof value.modules !== 'object' || Array.isArray(value.modules)) throw invalid()
  const entries = Object.entries(value.modules)
  if (entries.length > 100) throw invalid()
  const modules: Record<string, ModulePreferences> = {}
  for (const [id, item] of entries) {
    if (!guid.test(id) || id === '00000000-0000-0000-0000-000000000000' || !item || typeof item !== 'object'
      || !fields.every(field => typeof item[field] === 'boolean') || (item.snapshotsAtEnd && item.wordSnapshotsAtEnd)
      || modules[id.toLowerCase()]) throw invalid()
    modules[id.toLowerCase()] = Object.fromEntries(fields.map(field => [field, item[field]])) as ModulePreferences
  }
  return { version: 1, modules }
}

export function recallComposerPreferences(modules: Module[], preferences: ComposerPreferences): ComposerCardState {
  const state: ComposerCardState = {
    excludedIds: new Set(), pageBreakOverrides: {}, detailsOverrides: {},
    writingSnapshotsAtEnd: false, writingWordSnapshotsAtEnd: false,
    goalObjectiveDetails: false, goalCurriculumDetails: false, commentsInline: false,
  }
  for (const module of modules) {
    const saved = preferences.modules[module.id.toLowerCase()]
    if (!saved || module.name === 'Student Details') continue
    if (!saved.print) state.excludedIds.add(module.id)
    // Re-apply present-day mandatory page rules, never a stored override for them.
    state.pageBreakOverrides[module.id] = pageBreakControl(module, true, false, { [module.id]: saved.pageBreak }).selected
    state.detailsOverrides[module.id] = saved.details
    if (module.name === 'Goals and Objectives') {
      state.goalObjectiveDetails = saved.objectiveDetails
      state.goalCurriculumDetails = saved.curriculumDetails
    }
    if (module.name === 'Teacher Comment and Next Steps') state.commentsInline = saved.inline
    if (module.name === 'Writing Snapshot') {
      state.writingSnapshotsAtEnd = saved.snapshotsAtEnd
      state.writingWordSnapshotsAtEnd = saved.wordSnapshotsAtEnd
    }
  }
  return state
}
