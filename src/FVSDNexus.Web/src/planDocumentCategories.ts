export const planDocumentCategories = [
  { value: 'all', label: 'All Documents' },
  { value: 'composed', label: 'Composed Plans' },
  { value: 'uploaded', label: 'Uploaded Documents' },
  { value: 'signed', label: 'Signed Plans' },
] as const
export type PlanDocumentFilter = typeof planDocumentCategories[number]['value']
type CategorisedDocument = { documentKind?: string | null }
export function planDocumentKind(document: CategorisedDocument) {
  return document.documentKind === 'uploaded' || document.documentKind === 'signed' ? document.documentKind : 'composed'
}
export function filterPlanDocuments<T extends CategorisedDocument>(documents: T[], filter: PlanDocumentFilter) {
  return filter === 'all' ? documents : documents.filter(document => planDocumentKind(document) === filter)
}
export function planDocumentKindLabel(document: CategorisedDocument) {
  return planDocumentCategories.find(category => category.value === planDocumentKind(document))!.label
}
