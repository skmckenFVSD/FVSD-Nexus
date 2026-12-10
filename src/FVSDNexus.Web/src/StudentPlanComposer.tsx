import { useId, useLayoutEffect, useRef, useState } from 'react'
import type { CSSProperties } from 'react'
import { BetweenHorizontalStart, Eye, EyeOff, FileText, Printer, PrinterX, SlidersHorizontal, X } from 'lucide-react'
import { Button } from './components/ui'
import { StudentPlanDocumentPreview } from './StudentPlanDocumentPreview'
import { detailsControl, pageBreakControl, selectedComposerModules } from './planCompositionOptions'
import './StudentPlanComposer.css'

type ComposerModule = { id: string; name: string; selected: boolean; moduleGrouping?: string | null; compiledPageBreak?: boolean }
type Props = {
  id: string
  studentName: string
  schoolYear: string
  modules: ComposerModule[]
  endpoint: string
  planVersion: string
  onClose: () => void
}

export function StudentPlanComposer({ id, studentName, schoolYear, modules: availableModules, endpoint, planVersion, onClose }: Props) {
  const modules = selectedComposerModules(availableModules)
  const dialogRef = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  const descriptionId = useId()
  const previewId = useId()
  const [bounds, setBounds] = useState<CSSProperties>()
  // This component is unmounted on close: every new session starts with all
  // selected modules included and Full layout. No settings are persisted.
  const [excludedIds, setExcludedIds] = useState<Set<string>>(() => new Set())
  const [compressed, setCompressed] = useState(false)
  const [pageBreakOverrides, setPageBreakOverrides] = useState<Record<string, boolean>>({})
  const [detailsOverrides, setDetailsOverrides] = useState<Record<string, boolean>>({})
  const excludedModules = modules.filter(module => module.name !== 'Student Details' && excludedIds.has(module.id))
  const includedCount = modules.length - excludedModules.length

  useLayoutEffect(() => {
    const dialog = dialogRef.current
    const frame = dialog?.closest('.ipp-workspace')
    if (!dialog || !frame) return
    const returnFocus = document.activeElement instanceof HTMLElement ? document.activeElement : null
    const measure = () => {
      const rect = frame.getBoundingClientRect()
      const inset = 8
      setBounds({ top: rect.top + inset, left: rect.left + inset, width: Math.max(0, rect.width - inset * 2), height: Math.max(0, rect.height - inset * 2) })
    }
    measure()
    const observer = new ResizeObserver(measure)
    observer.observe(frame)
    window.addEventListener('resize', measure)
    window.addEventListener('scroll', measure, true)
    dialog.showModal()
    return () => {
      observer.disconnect()
      window.removeEventListener('resize', measure)
      window.removeEventListener('scroll', measure, true)
      dialog.close()
      returnFocus?.focus({ preventScroll: true })
    }
  }, [])

  const toggleModule = (id: string) => setExcludedIds(previous => {
    const next = new Set(previous)
    if (next.has(id)) next.delete(id)
    else next.add(id)
    return next
  })

  return <dialog ref={dialogRef} id={id} className="ipp-compose-dialog ipp-no-print" style={bounds}
    aria-labelledby={titleId} aria-describedby={descriptionId}
    onCancel={event => { event.preventDefault(); onClose() }}>
    <header className="ipp-compose-heading">
      <div><span>Student Program Plan</span><h2 id={titleId}>Compose Plan</h2><p id={descriptionId}>{studentName} · {schoolYear}</p></div>
      <Button variant="ghost" size="small" className="ipp-button-on-dark" icon={<X size={18} aria-hidden="true" />} aria-label="Close Compose Plan" title="Close Compose Plan" onClick={onClose} />
    </header>
    <div className="ipp-compose-grid">
      <section className="ipp-compose-preview" aria-label="PDF preview">
        <StudentPlanDocumentPreview id={previewId} endpoint={endpoint} planVersion={planVersion}
          excludedModuleIds={excludedModules.map(module => module.id)}
          pageBreakOverrides={Object.fromEntries(modules.filter(module => module.name !== 'Student Details' && module.name !== 'Signatures'
            && !excludedIds.has(module.id) && pageBreakOverrides[module.id] !== undefined).map(module => [module.id, pageBreakOverrides[module.id]]))}
          detailsOverrides={Object.fromEntries(modules.filter(module => detailsControl(module, !excludedIds.has(module.id), detailsOverrides).visible
            && detailsOverrides[module.id] !== undefined).map(module => [module.id, detailsOverrides[module.id]]))}
          notesAfterSectionModuleIds={[]} embedded previewEnabled={includedCount > 0} compressed={compressed} builderPreview />
      </section>
      <section className="ipp-compose-panel ipp-compose-modules" aria-labelledby={`${id}-modules`}>
        <header><h3 id={`${id}-modules`}>Modules</h3><span>{includedCount} of {modules.length} included</span></header>
        <div className="ipp-compose-module-list">
          {modules.map(module => {
            const included = module.name === 'Student Details' || !excludedIds.has(module.id)
            const pageBreak = pageBreakControl(module, included, compressed, pageBreakOverrides)
            const details = detailsControl(module, included, detailsOverrides)
            return <article key={module.id} className={`ipp-compose-module${included ? '' : ' is-excluded'}`}>
              <div className="ipp-compose-module-name"><h4 title={module.name}>{module.name}</h4></div>
              <div className="ipp-compose-module-controls">
              {module.name !== 'Student Details' ? <>
                <Button variant="secondary" size="small" className={`ipp-compose-print-toggle ${included ? 'is-on' : 'is-off'}`}
                  aria-pressed={included} aria-label={`Include ${module.name} in PDF`} title={`${included ? 'Exclude' : 'Include'} ${module.name} ${included ? 'from' : 'in'} PDF`}
                  icon={included ? <Printer size={18} aria-hidden="true" /> : <PrinterX size={18} aria-hidden="true" />} onClick={() => toggleModule(module.id)} />
                {pageBreak.visible ? <span className="ipp-compose-control-tooltip" title={pageBreak.tooltip}>
                  <Button variant="secondary" size="small" className={`ipp-compose-page-break ${pageBreak.selected ? 'is-on' : 'is-off'}`}
                    disabled={pageBreak.disabled} aria-pressed={pageBreak.selected} aria-label={`Page break before ${module.name}`}
                    title={pageBreak.tooltip} icon={<BetweenHorizontalStart size={18} aria-hidden="true" />}
                    onClick={() => {
                      if (!pageBreak.disabled) setPageBreakOverrides(previous => ({ ...previous, [module.id]: !pageBreak.selected }))
                    }} />
                </span> : null}
              </> : null}
              {details.visible ?
                <Button variant="secondary" size="small" className={`ipp-compose-details-toggle ${details.selected ? 'is-on' : 'is-off'}`}
                  aria-pressed={details.selected} aria-label={details.accessibleLabel} title={details.tooltip}
                  icon={details.selected ? <Eye size={18} aria-hidden="true" /> : <EyeOff size={18} aria-hidden="true" />}
                  onClick={() => setDetailsOverrides(previous => ({ ...previous, [module.id]: !details.selected }))} />
              : null}
              </div>
            </article>
          })}
        </div>
      </section>
      <section className="ipp-compose-panel ipp-compose-options" aria-labelledby={`${id}-options`}>
        <header><h3 id={`${id}-options`}>Additional Controls</h3><SlidersHorizontal size={18} aria-hidden="true" /></header>
        <div className="ipp-compose-options-body">
          <section className="ipp-compose-option"><h4>Plan layout</h4>
            <div className="ipp-compose-layout-switch">
              <span className={!compressed ? 'is-active' : undefined}>Full</span>
              <button type="button" className="ipp-compose-switch" role="switch" aria-label="Compressed layout" aria-checked={compressed}
                onClick={() => setCompressed(value => !value)}><span /></button>
              <span className={compressed ? 'is-active' : undefined}>Compressed</span>
            </div>
          </section>
        </div>
      </section>
    </div>
    <footer className="ipp-compose-footer"><span><FileText size={16} aria-hidden="true" />{includedCount} {includedCount === 1 ? 'module' : 'modules'} included · {compressed ? 'Compressed' : 'Full'} layout</span>
      <Button variant="secondary" size="small" onClick={onClose}>Close</Button>
    </footer>
  </dialog>
}
