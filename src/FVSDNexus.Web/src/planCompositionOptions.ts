type PrintModule = { id: string; name: string; compiledPageBreak?: boolean }
const landscapeModules = ['Empower Reading', 'SHES Foundations', 'FMCS Foundations', 'RLNS Foundations', 'Mathematics']

export function selectedComposerModules<T extends { selected: boolean }>(modules: T[]) {
  return modules.filter(module => module.selected === true)
}

export function detailsControl(module: PrintModule, included: boolean, overrides: Record<string, boolean>) {
  const selected = overrides[module.id] ?? true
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

export function pageBreakControl(module: PrintModule, included: boolean, compressed: boolean, overrides: Record<string, boolean>) {
  const locked = module.name === 'Signatures'
  const landscape = landscapeModules.includes(module.name)
  const selected = landscape || (!locked && (overrides[module.id] ?? module.compiledPageBreak ?? false))
  return {
    visible: included && module.name !== 'Student Details',
    disabled: locked || landscape || compressed,
    selected,
    tooltip: locked ? 'Signatures stays with Student Details on the opening page. Page break is locked off.'
      : landscape ? `${module.name} starts on a landscape page. This page break is required in Full and Compressed layouts.`
      : compressed ? 'Page breaks are disabled in Compressed layout. Switch to Full to change this option.'
      : `${selected ? 'Remove' : 'Add'} page break before ${module.name}`,
  }
}
