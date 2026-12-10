type GroupableModule = { id: string; name: string; sortOrder: number; sortOrderKey?: string | null; moduleGrouping?: string | null; moduleGroupingOrder?: number | null }

function orderParts(module: GroupableModule) {
  const key = module.sortOrderKey?.trim() || (module.sortOrder === 2147483647 ? '' : String(module.sortOrder))
  return /^[0-9]+(?:-[0-9]+)*$/.test(key) ? key.split('-').map(part => BigInt(part)) : null
}

function compareModules(a: GroupableModule, b: GroupableModule) {
  const left = orderParts(a)
  const right = orderParts(b)
  if (left && right) {
    for (let i = 0; i < Math.min(left.length, right.length); i++) {
      if (left[i] !== right[i]) return left[i] < right[i] ? -1 : 1
    }
    if (left.length !== right.length) return left.length - right.length
  } else if (left || right) {
    return left ? -1 : 1
  }
  return a.name.localeCompare(b.name)
}

export function groupPlanModules<T extends GroupableModule>(modules: T[]) {
  const groups = new Map<string, { name: string; modules: T[] }>()
  for (const module of modules) {
    const name = module.moduleGrouping?.trim() || 'Ungrouped'
    const group = groups.get(name) ?? { name, modules: [] }
    group.modules.push(module)
    groups.set(name, group)
  }
  // A group's first section establishes its position. Choice values and labels
  // identify the group but never override the configured section Sort Order.
  return [...groups.values()]
    .map(group => ({ ...group, modules: group.modules.sort(compareModules) }))
    .sort((a, b) => compareModules(a.modules[0], b.modules[0]))
}
