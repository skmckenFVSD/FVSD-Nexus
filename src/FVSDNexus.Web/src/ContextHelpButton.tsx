import { Check, CircleHelp, X } from 'lucide-react'
import { Button } from './components/ui/Button'
import { useContextHelp, useContextHelpVisibility } from './helpContext'
import './ContextHelpButton.css'

export function ContextHelpButton({ topic, label = 'Help', iconOnly = false, alwaysVisible = false }: { topic: string; label?: string; iconOnly?: boolean; alwaysVisible?: boolean }) {
  const open = useContextHelp()
  const { visible } = useContextHelpVisibility()
  if (!visible && !alwaysVisible) return null
  return <Button size="small" data-context-help="" className={`nexus-context-help-button${iconOnly ? ' nexus-context-help-button--icon' : ''}`}
    icon={<CircleHelp size={18} aria-hidden="true" />} aria-label={label} aria-haspopup={alwaysVisible ? 'dialog' : undefined} title={label}
    onClick={event => open(topic, { mode: alwaysVisible ? 'guide' : 'context', trigger: event.currentTarget })}>{iconOnly ? null : label}</Button>
}

export function ContextHelpVisibilityToggle() {
  const { visible, setVisible } = useContextHelpVisibility()
  return <button type="button" role="switch" aria-checked={visible} aria-label="Show contextual help"
    title={visible ? 'Hide contextual help icons' : 'Show contextual help icons'} className="nexus-context-help-toggle"
    onClick={() => setVisible(!visible)}>
    <span className="nexus-context-help-toggle__track" aria-hidden="true">
      <span className="nexus-context-help-toggle__label">Context help<span className="nexus-context-help-toggle__state">{visible ? 'On' : 'Off'}</span></span>
      <span className="nexus-context-help-toggle__thumb">{visible ? <Check size={16} /> : <X size={16} />}</span>
    </span>
  </button>
}
