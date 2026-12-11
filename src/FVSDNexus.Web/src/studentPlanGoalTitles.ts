export function goalRecordTitle(title: string | null | undefined, kind: 'Goal' | 'Objective', index: number) {
  return title?.trim() || `${kind} ${index + 1}`
}
