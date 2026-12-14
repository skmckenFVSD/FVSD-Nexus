type PrintModule = { id: string; name: string; compiledPageBreak?: boolean }
const commentsModule = 'Teacher Comment and Next Steps'
const landscapeModules = ['Empower Reading', 'SHES Foundations', 'FMCS Foundations', 'RLNS Foundations', 'Mathematics']

export function selectedComposerModules<T extends { selected: boolean }>(modules: T[]) {
  return modules.filter(module => module.selected === true)
}

export function writingSnapshotPlacementControl(module: PrintModule, included: boolean, atEnd: boolean) {
  return {
    visible: included && module.name === 'Writing Snapshot',
    selected: atEnd,
    accessibleLabel: 'Move Writing Snapshots to Attachments at the end of the plan',
    tooltip: atEnd ? 'Return renderable Writing Snapshots to their section. Missing or unreadable samples stay in Attachments.'
      : 'Move all Writing Snapshots to Attachments after Teacher Comments and Notes. Missing or unreadable samples move there automatically.',
  }
}

export function writingSnapshotWordPlacementControl(module: PrintModule, included: boolean, wordOnly: boolean) {
  return {
    visible: included && module.name === 'Writing Snapshot',
    selected: wordOnly,
    accessibleLabel: 'Move only Word document snapshots to Attachments at the end of the plan',
    tooltip: wordOnly ? 'Restore automatic sample placement.'
      : 'Move only Word document snapshots to the final Attachments list. Keep other snapshots in their section.',
  }
}

export function detailsControl(module: PrintModule, included: boolean, overrides: Record<string, boolean>) {
  const selected = overrides[module.id] ?? true
  if (module.name === 'Reflection and Transition') return {
    visible: included, selected,
    accessibleLabel: 'Include blank Reflection and Transition fields with placeholders',
    tooltip: selected ? 'Hide blank Reflection and Transition fields.'
      : 'Show all Reflection and Transition fields, including placeholders for blank fields.',
  }
  if (module.name === 'Behaviour Plan') return {
    visible: included, selected,
    accessibleLabel: 'Include blank Behaviour Plan fields with placeholders',
    tooltip: selected ? 'Hide blank Behaviour Plan fields. Crisis Management Plan items and their placeholders stay included.'
      : 'Show all Behaviour Plan fields, including placeholders for blank fields. Crisis Management Plan items stay included.',
  }
  if (module.name === commentsModule) return {
    visible: included, selected,
    accessibleLabel: 'Include Additional Observations for Comments and Next Steps',
    tooltip: `${selected ? 'Hide' : 'Show'} Additional Observations in inline and collected comments. Comments, author and date stay visible.`,
  }
  if (module.name === 'Strengths') return {
    visible: included, selected,
    accessibleLabel: 'Include Areas for Improvement for Strengths',
    tooltip: `${selected ? 'Hide' : 'Show'} Areas for Improvement. Identified Strengths, author and Evidence Date stay visible.`,
  }
  if (module.name === 'Goals and Objectives') return {
    visible: included, selected,
    accessibleLabel: 'Include Goal Details for Goals and Objectives',
    tooltip: `${selected ? 'Hide' : 'Show'} Parent or Guardian responsibilities and Learning Outcomes. Goals, dates, progress and objectives stay visible.`,
  }
  if (landscapeModules.includes(module.name)) {
    return {
      visible: included, selected,
      accessibleLabel: `Include Initial ratings for ${module.name}`,
      tooltip: selected ? `Show Current only in ${module.name}. Goal names and descriptions stay visible.`
        : `Show Initial and Current ratings and dates in ${module.name}.`,
    }
  }
  const content = module.name === 'Student Conditions and Coding' ? 'Goals'
    : module.name === 'Intervention Focus' ? 'Additional Information' : null
  return {
    // Extend as further section builders gain a summary/details variant.
    visible: included && content !== null,
    selected,
    accessibleLabel: `Include ${content ?? 'details'} for ${module.name}`,
    tooltip: `${selected ? 'Hide' : 'Show'} ${content ?? 'details'} in ${module.name}. ${module.name === 'Student Conditions and Coding'
      ? 'Coding, Conditions and Accommodations stay visible.' : 'Intervention fields and supporting context stay visible.'}`,
  }
}

export function goalSupplementControl(module: PrintModule, included: boolean, kind: 'objective' | 'curriculum', selected: boolean) {
  const content = kind === 'objective' ? 'Learning Strategies and Assessment Procedures' : 'Knowledge, Understanding and Skills & Procedures'
  return {
    visible: included && module.name === 'Goals and Objectives', selected,
    accessibleLabel: `Include ${kind === 'objective' ? 'Objective' : 'Curriculum'} Details for Goals and Objectives`,
    tooltip: `${selected ? 'Hide' : 'Show'} ${content}.`,
  }
}

export function commentsInlineControl(module: PrintModule, included: boolean, selected: boolean) {
  return {
    visible: included && module.name === commentsModule, selected,
    accessibleLabel: 'Place section-assigned Comments inline after their sections',
    tooltip: selected ? 'Return assigned comments to the Comments and Next Steps block.'
      : 'Place assigned comments directly after their printed sections. General Comments and comments for unprinted sections stay on a separate page in the Comments block.',
  }
}

export function pageBreakControl(module: PrintModule, included: boolean, compressed: boolean, overrides: Record<string, boolean>, commentsInline = false, behaviourIncluded = true) {
  const locked = module.name === 'Signatures'
  const behaviour = module.name === 'Behaviour Plan'
  const reflectionRequiresBreak = module.name === 'Reflection and Transition' && !behaviourIncluded
  const comments = module.name === commentsModule
  const inline = module.name === commentsModule && commentsInline
  const landscape = landscapeModules.includes(module.name)
  const selected = !inline && (landscape || behaviour || reflectionRequiresBreak || comments || (!locked && (overrides[module.id] ?? module.compiledPageBreak ?? false)))
  return {
    visible: included && module.name !== 'Student Details' && !behaviour && !comments,
    disabled: locked || landscape || behaviour || reflectionRequiresBreak || comments || compressed || inline,
    selected,
    tooltip: reflectionRequiresBreak ? 'Reflection and Transition must start on a new page in Full and Compressed layouts when Behaviour Plan is not included.'
      : behaviour ? 'Behaviour Plan always starts on a new page in Full and Compressed layouts.'
      : inline ? 'Page breaks are suppressed for assigned inline comments. The remaining Comments block starts on a separate page.'
      : comments ? 'The Comments block always starts on a new page in Full and Compressed layouts.'
      : locked ? 'Signatures stays with Student Details on the opening page. Page break is locked off.'
      : landscape ? `${module.name} starts on a landscape page. This page break is required in Full and Compressed layouts.`
      : compressed ? 'Page breaks are disabled in Compressed layout. Switch to Full to change this option.'
      : `${selected ? 'Remove' : 'Add'} page break before ${module.name}`,
  }
}
