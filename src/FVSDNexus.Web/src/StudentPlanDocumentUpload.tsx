import { useId, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { Upload } from 'lucide-react'
import { Button, Dialog, Field, Notice } from './components/ui'
import { helpTopics } from './helpTopics'
import './StudentPlanDocumentUpload.css'

export type PlanDocument = { id: string; title: string; description?: string | null; fileName: string; mimeType: string; fileSize?: number | null; modifiedOn?: string | null; documentKind?: string | null }

export function StudentPlanDocumentUpload({ endpoint, onSaved, onClose }: {
  endpoint: string; onSaved: (document: PlanDocument) => void; onClose: () => void
}) {
  const formId = useId()
  const titleInput = useRef<HTMLInputElement>(null)
  const uploadId = useRef(crypto.randomUUID())
  const [file, setFile] = useState<File | null>(null)
  const [title, setTitle] = useState('')
  const [description, setDescription] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const changed = () => { uploadId.current = crypto.randomUUID(); setError('') }
  const close = () => {
    if (!busy && (!(file || title || description) || window.confirm('Discard this document upload?'))) onClose()
  }
  async function save(event: FormEvent) {
    event.preventDefault()
    if (busy || !file) return
    if (!title.trim()) { setError('Title is required.'); titleInput.current?.focus(); return }
    if (!file.size || file.size > 20 * 1024 * 1024) { setError('Choose a non-empty document up to 20 MB.'); return }
    setBusy(true); setError('')
    try {
      const data = new FormData()
      data.set('id', uploadId.current); data.set('title', title); data.set('description', description); data.set('file', file)
      const result = await fetch(endpoint, { method: 'POST', credentials: 'include', headers: { 'X-Nexus-Document-Upload': 'true' }, body: data })
      if (!result.ok) {
        const problem = await result.json().catch(() => ({})) as { title?: string }
        throw new Error(problem.title || 'The document could not be uploaded. Please try again.')
      }
      onSaved(await result.json() as PlanDocument)
    } catch (cause) { setError(cause instanceof Error ? cause.message : 'The document could not be uploaded.') }
    finally { setBusy(false) }
  }
  return <Dialog open title="Upload document" description="Document Management" className="ipp-document-upload-dialog" helpTopic={helpTopics.documents}
    initialFocusRef={titleInput} onClose={close} footer={<>
      <Button variant="secondary" disabled={busy} onClick={close}>Cancel</Button>
      <Button variant="primary" type="submit" form={formId} disabled={busy || !file || !title.trim()} icon={<Upload size={16} />}>{busy ? 'Uploading…' : 'Upload document'}</Button>
    </>}>
    <form id={formId} onSubmit={event => void save(event)} className="ipp-document-upload-form" aria-busy={busy}>
      <p>Attach a document to this student’s IPP. It will appear alongside the composed plans.</p>
      {error ? <Notice tone="danger">{error}</Notice> : null}
      <Field id={`${formId}-title`} label="Title" required>
        <input ref={titleInput} id={`${formId}-title`} required value={title} maxLength={500} disabled={busy} onChange={event => { changed(); setTitle(event.target.value) }} />
      </Field>
      <Field id={`${formId}-description`} label="Description">
        <textarea id={`${formId}-description`} rows={4} maxLength={10000} value={description} disabled={busy}
          onChange={event => { changed(); setDescription(event.target.value) }} />
      </Field>
      <Field id={`${formId}-file`} label="Attach file" required description="PDF, Word, Excel, PowerPoint, text, OpenDocument or image. Up to 20 MB; Dataverse attachment limits also apply.">
        <input id={`${formId}-file`} type="file" required disabled={busy}
          accept=".pdf,.doc,.docx,.xls,.xlsx,.ppt,.pptx,.txt,.csv,.rtf,.png,.jpg,.jpeg,.gif,.tif,.tiff,.odt,.ods,.odp"
          aria-describedby={`${formId}-file-description`} onChange={event => {
            changed(); const selected = event.target.files?.[0] ?? null; setFile(selected)
            setTitle(current => current.trim() ? current : selected?.name.replace(/\.[^.]+$/, '') ?? '')
          }} />
      </Field>
    </form>
  </Dialog>
}
