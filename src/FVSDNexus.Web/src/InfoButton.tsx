import { Info } from 'lucide-react'
import { Button } from './components/ui'
import type { ButtonProps } from './components/ui'
import './ContextHelpButton.css'

export function InfoButton({ label, ...props }: Omit<ButtonProps, 'children' | 'icon'> & { label: string }) {
  return <Button {...props} size="small" className="nexus-info-button" aria-label={label} title={label}
    aria-haspopup="dialog" icon={<Info size={16} aria-hidden="true" />} />
}
