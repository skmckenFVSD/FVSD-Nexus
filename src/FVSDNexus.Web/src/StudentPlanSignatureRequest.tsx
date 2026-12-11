import { useEffect, useRef, useState } from 'react'
import { CircleAlert, RefreshCw, Signature, X } from 'lucide-react'
import { Button, Notice } from './components/ui'
import './StudentPlanSignatureRequest.css'

type Review = {
  reviewId: string; fileName: string; senderEmail: string; emailSubject: string; emailBody: string
  canSend: boolean; sendUnavailableReason: string | null
  recipients: { name: string; email: string; role: string; recipientType: string; signingOrder: number
    allowComments: boolean; emailBody: string; inPersonHost: string | null }[]
}

async function errorMessage(response: Response) {
  try { const result = await response.json() as { title?: string; error?: string }; return result.title ?? result.error ?? 'The signature request could not be completed.' }
  catch { return 'The signature request could not be completed.' }
}

export function StudentPlanSignatureRequest({ reviewUrl, sendUrl, onClose, onSent }: {
  reviewUrl: string; sendUrl: string; onClose: () => void; onSent: (response: unknown) => void
}) {
  const dialog = useRef<HTMLDialogElement>(null)
  const [review, setReview] = useState<Review | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const [sending, setSending] = useState(false)
  const [confirmed, setConfirmed] = useState(false)
  const [sent, setSent] = useState(false)
  const [reload, setReload] = useState(0)
  useEffect(() => { dialog.current?.showModal() }, [])
  useEffect(() => {
    const controller = new AbortController()
    setLoading(true); setError(null); setReview(null); setConfirmed(false)
    void fetch(reviewUrl, { method: 'POST', credentials: 'include', signal: controller.signal,
      headers: { 'X-FVSD-Nexus-Integration': '1' } }).then(async response => {
      if (!response.ok) throw new Error(await errorMessage(response))
      const next = await response.json() as Review
      if (!controller.signal.aborted) setReview(next)
    }).catch(cause => { if (!controller.signal.aborted) setError(cause instanceof Error ? cause.message : 'The request could not be reviewed.') })
      .finally(() => { if (!controller.signal.aborted) setLoading(false) })
    return () => controller.abort()
  }, [reviewUrl, reload])
  const close = () => { if (!sending) { dialog.current?.close(); onClose() } }
  const send = async () => {
    if (!review?.canSend || !confirmed || sending || sent) return
    setSending(true); setError(null)
    try {
      const response = await fetch(sendUrl, { method: 'POST', credentials: 'include',
        headers: { 'Content-Type': 'application/json', 'X-FVSD-Nexus-Integration': '1' },
        body: JSON.stringify({ reviewId: review.reviewId, confirmDocument: confirmed }) })
      if (!response.ok) throw new Error(await errorMessage(response))
      onSent(await response.json()); setSent(true)
    } catch (cause) { setError(cause instanceof Error ? cause.message : 'The request could not be sent. Retry this review to recover its envelope.') }
    finally { setSending(false) }
  }
  return <dialog ref={dialog} className="ipp-attendance-dialog ipp-signature-request-dialog"
    aria-labelledby="ipp-signature-request-title" onCancel={event => { event.preventDefault(); close() }}>
    <form onSubmit={event => { event.preventDefault(); void send() }}>
      <header><div><span>DocuSign</span><h2 id="ipp-signature-request-title">Review signature request</h2></div>
        <Button type="button" variant="ghost" size="small" className="ipp-button-on-dark" disabled={sending}
          icon={<X size={16} />} aria-label="Close signature review" onClick={close} /></header>
      <div className="ipp-attendance-dialog-body ipp-signature-request-body" aria-busy={loading || sending}>
        {loading ? <p role="status"><RefreshCw size={16} className="spin" /> Preparing the selected PDF and recipients…</p> : null}
        {error ? <div className="error-banner" role="alert"><CircleAlert size={18} /><span>{error}</span></div> : null}
        {sent ? <Notice tone="success" role="status">The signature request was sent and the IPP tracking dates were saved.</Notice> : null}
        {review ? <>
          <dl className="ipp-signature-review-summary"><div><dt>Selected PDF</dt><dd>{review.fileName}</dd></div>
            <div><dt>Sender</dt><dd>{review.senderEmail}</dd></div><div><dt>Email subject</dt><dd>{review.emailSubject}</dd></div></dl>
          <details><summary>Envelope message</summary><p className="ipp-signature-email-body">{review.emailBody}</p></details>
          <h3>Recipients and signing order</h3>
          <div className="ipp-signature-review-recipients">{review.recipients.map((recipient, index) => <article key={index}>
            <header><strong>{recipient.signingOrder}. {recipient.name}</strong><span>{recipient.role}</span></header>
            <p>{recipient.recipientType}{recipient.inPersonHost ? ` · Host: ${recipient.inPersonHost}` : ` · ${recipient.email}`}</p>
            <p>{recipient.allowComments ? 'Optional comments included' : 'No comments requested'}</p>
            <details><summary>Recipient message</summary><p className="ipp-signature-email-body">{recipient.emailBody}</p></details>
          </article>)}</div>
          {review.sendUnavailableReason ? <div className="error-banner" role="alert">{review.sendUnavailableReason}</div> : null}
          {!sent ? <label className="ipp-signature-review-confirm"><input type="checkbox" checked={confirmed}
            disabled={sending || !review.canSend} onChange={event => setConfirmed(event.target.checked)} />
            I have checked that the PDF names and signature areas match these recipients.</label> : null}
        </> : null}
      </div>
      <footer>{!loading && !review ? <Button type="button" variant="secondary" onClick={() => setReload(value => value + 1)}>Retry review</Button> : null}
        <Button type="button" variant="secondary" disabled={sending} onClick={close}>{sent ? 'Close' : 'Cancel'}</Button>
        {!sent ? <Button type="submit" variant="primary" disabled={loading || sending || !review?.canSend || !confirmed}
          icon={<Signature size={16} />}>{sending ? 'Sending…' : 'Send Signatures'}</Button> : null}</footer>
    </form>
  </dialog>
}
