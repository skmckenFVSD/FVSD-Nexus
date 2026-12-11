export type SavedComposedPlan = { id: string; fileName: string; title: string }

export async function saveComposedPlan(previewEndpoint: string, planVersion: string, pdf: Blob,
  composition: string, signal: AbortSignal, fetcher: typeof fetch = fetch): Promise<SavedComposedPlan> {
  if (!previewEndpoint.endsWith('/document-preview') || !composition || !planVersion)
    throw new Error('Refresh the composed preview before saving it.')
  const form = new FormData()
  form.append('composition', composition)
  form.append('pdf', pdf, 'composed-plan.pdf')
  const response = await fetcher(previewEndpoint.replace(/\/document-preview$/, '/documents'), {
    method: 'POST', credentials: 'include', cache: 'no-store', redirect: 'manual', signal,
    headers: { 'If-Match': planVersion }, body: form,
  })
  if (response.type === 'opaqueredirect' || response.status === 401 || response.status === 302)
    throw new Error('Sign in again before saving this plan.')
  if (!response.ok) {
    const problem = await response.json().catch(() => null)
    throw new Error(problem?.title ?? 'The plan could not be saved. Please try Save to Plan again.')
  }
  if (!response.headers.get('content-type')?.includes('application/json'))
    throw new Error('The plan could not be saved. Please try Save to Plan again.')
  return response.json() as Promise<SavedComposedPlan>
}
