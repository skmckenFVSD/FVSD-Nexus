import { useId } from 'react'
import type { ReactNode } from 'react'
import { ArrowDownToLine, ArrowUpToLine, BetweenHorizontalStart, BookOpen, Eye, EyeOff, ListChecks, Printer, PrinterX, WrapText } from 'lucide-react'
import { ComposerGlassSurface, ComposerWordDocumentIcon } from './StudentPlanComposerGlass'

export function StudentPlanComposerKey({ glass }: { glass: boolean }) {
  const titleId = useId()
  const example = (icon: ReactNode, state?: 'on' | 'off' | 'unavailable') => <span
    className={`ui-button ui-button--secondary ui-button--small ipp-compose-key-icon${state ? ` is-${state}` : ''}`}
    data-glass-host={glass ? '' : undefined} aria-hidden="true">
    {glass ? <ComposerGlassSurface still /> : null}{icon}
  </span>
  const entries = [
    { name: 'Print module', icons: <>{example(<Printer size={18} />, 'on')}{example(<PrinterX size={18} />, 'off')}</>, description: 'Include or exclude a module.' },
    { name: 'Page break', icons: <>{example(<BetweenHorizontalStart size={18} />, 'on')}{example(<BetweenHorizontalStart size={18} />, 'off')}</>, description: 'New page before the module. Optional breaks are off in Compressed; required breaks stay locked.' },
    { name: 'Module details', icons: <>{example(<Eye size={18} />, 'on')}{example(<EyeOff size={18} />, 'off')}</>, description: 'Show optional details. Progression: Initial + Current when on, Current only when off.' },
    { name: 'Objective details', icons: example(<ListChecks size={18} />, 'on'), description: 'Show Learning Strategies and Assessment Procedures.' },
    { name: 'Curriculum details', icons: example(<BookOpen size={18} />, 'on'), description: 'Show Knowledge, Understanding and Skills & Procedures.' },
    { name: 'Inline comments', icons: example(<WrapText size={18} />, 'on'), description: 'Place assigned comments after their modules; other comments stay together.' },
    { name: 'Move Writing Snapshots', icons: <>{example(<ArrowUpToLine size={18} />, 'on')}{example(<ArrowDownToLine size={18} />, 'off')}</>, description: 'Move all snapshots to final Attachments; off restores automatic placement.' },
    { name: 'Move Word samples only', icons: example(<ComposerWordDocumentIcon />, 'on'), description: 'Move only Word snapshots to final Attachments.' },
  ]
  return <section className="ipp-compose-option ipp-compose-key" aria-labelledby={titleId}>
    <h4 id={titleId}>Button Key</h4>
    <p className="ipp-compose-key-summary"><span className="is-on">Green: on</span> · <span className="is-off">Red: off</span> · Faded: unavailable</p>
    <dl>{entries.map(entry => <div key={entry.name} className="ipp-compose-key-row">
      <dt><span className="ipp-compose-key-examples" aria-hidden="true">{entry.icons}</span><span className="ipp-compose-key-label">{entry.name}</span></dt>
      <dd>{entry.description}</dd>
    </div>)}</dl>
  </section>
}
