import { useRef, useState } from 'react'
import { Copy, ExternalLink, Sparkles } from 'lucide-react'
import { Button } from './components/ui'
import { buildGoalWritingPrompt, copyAndOpenGoalReview, schoolCopilotUrl } from './goalCopilotPrompt'
import type { GoalWritingDraft } from './goalCopilotPrompt'

export function GoalWritingReview({ draft, disabled }: { draft: GoalWritingDraft; disabled: boolean }) {
  return <WritingReview prompt={buildGoalWritingPrompt(draft)} disabled={disabled}
    canReview={Boolean(draft.description.trim() || draft.responsibilities.trim())}
    label="Goal writing support" description="Get supportive alternatives for both statements using the selected Learning Outcomes."
    saveInstruction="Review the suggestions and paste your chosen wording into this form, then save the goal." />
}

export function WritingReview({ prompt, disabled, canReview, label, description, saveInstruction }: {
  prompt: string; disabled: boolean; canReview: boolean; label: string; description: string; saveInstruction: string
}) {
  const [copying, setCopying] = useState<'copy' | 'open' | null>(null)
  const [previewOpen, setPreviewOpen] = useState(false)
  const promptField = useRef<HTMLTextAreaElement>(null)
  const [attempt, setAttempt] = useState<{ prompt: string; result: 'opened' | 'copied' | 'manual' } | null>(null)
  const current = attempt?.prompt === prompt ? attempt.result : null

  async function review(openCopilot: boolean) {
    setCopying(openCopilot ? 'open' : 'copy')
    try {
      const result = await copyAndOpenGoalReview(prompt, { clipboard: navigator.clipboard, openTab: () => openCopilot ? window.open('about:blank', '_blank') : null })
      setAttempt({ prompt, result })
      if (result === 'manual') {
        setPreviewOpen(true)
        requestAnimationFrame(() => { promptField.current?.focus(); promptField.current?.select() })
      }
    } finally { setCopying(null) }
  }

  const cannotCopy = disabled || Boolean(copying) || !canReview

  return <section className="ipp-goal-writing-review" aria-label={label}>
    <div className="ipp-goal-writing-review-heading">
      <div><strong>Writing support</strong><p>{description}</p></div>
      <Button variant="secondary" size="small" icon={<Sparkles size={16} />} busy={copying === 'open'} disabled={cannotCopy} onClick={() => void review(true)}>Copy prompt and open Copilot</Button>
    </div>
    <ol className="ipp-goal-writing-review-steps">
      <li>Select <strong>Copy prompt and open Copilot</strong>.</li>
      <li>In Copilot, click the message box, press <strong>Ctrl + V</strong> and select <strong>Send</strong>.</li>
      <li>{saveInstruction}</li>
    </ol>
    <p>Opening Chat does not fill the message box automatically. Use your school account.</p>
    {attempt ? <p role="status" className="ipp-goal-writing-review-status">{!current ? 'The draft has changed. Select Copy prompt to copy the latest version.' : current === 'manual' ? 'Clipboard access was blocked. The entire prompt below is selected for you: press Ctrl + C, open Copilot, then press Ctrl + V in its message box and select Send.' : current === 'copied' ? 'Prompt copied. Open Copilot, click its message box, press Ctrl + V and select Send.' : 'Prompt copied and Copilot opened. Click its message box, press Ctrl + V and select Send.'}</p> : null}
    <div className="ipp-goal-writing-review-tools">
      <Button variant="secondary" size="small" icon={<Copy size={16} />} busy={copying === 'copy'} disabled={cannotCopy} onClick={() => void review(false)}>Copy prompt</Button>
      <a href={schoolCopilotUrl} target="_blank" rel="noopener noreferrer" aria-label="Open school Copilot Chat (opens in a new tab)">Open school Copilot Chat <ExternalLink size={14} aria-hidden="true" /></a>
    </div>
    <details open={previewOpen} onToggle={event => setPreviewOpen(event.currentTarget.open)}>
      <summary>View prompt</summary>
      <textarea ref={promptField} aria-label="Copilot review prompt" readOnly rows={8} value={prompt} spellCheck={false} onFocus={event => event.currentTarget.select()} />
    </details>
  </section>
}
