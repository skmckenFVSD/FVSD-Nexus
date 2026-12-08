type GroupableModule = { id: string; name: string; sortOrder: number; moduleGrouping?: string | null; moduleGroupingOrder?: number | null }

export function groupPlanModules<T extends GroupableModule>(modules: T[]) {
  const groups = new Map<string, { name: string; order: number; modules: T[] }>()
  for (const module of modules) {
    const name = module.moduleGrouping?.trim() || 'Ungrouped'
    const group = groups.get(name) ?? { name, order: module.moduleGroupingOrder ?? Number.MAX_SAFE_INTEGER, modules: [] }
    group.order = Math.min(group.order, module.moduleGroupingOrder ?? Number.MAX_SAFE_INTEGER)
    group.modules.push(module)
    groups.set(name, group)
  }
  return [...groups.values()].sort((a, b) => a.order - b.order || a.name.localeCompare(b.name))
    .map(group => ({ ...group, modules: group.modules.sort((a, b) => a.sortOrder - b.sortOrder || a.name.localeCompare(b.name)) }))
}
