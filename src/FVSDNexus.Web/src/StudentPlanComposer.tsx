import { useEffect, useId, useLayoutEffect, useRef, useState } from 'react'
import type { CSSProperties } from 'react'
import { ArrowDownToLine, ArrowUpToLine, BetweenHorizontalStart, BookOpen, Eye, EyeOff, FileText, FolderOpen, ListChecks, Printer, PrinterX, Save, SlidersHorizontal, WrapText, X } from 'lucide-react'
import { ContextHelpButton } from './ContextHelpButton'
import { helpTopics } from './helpTopics'
import { ComposerButton, ComposerGlassSurface, ComposerWordDocumentIcon } from './StudentPlanComposerGlass'
import { StudentPlanComposerKey } from './StudentPlanComposerKey'
import { StudentPlanDocumentPreview } from './StudentPlanDocumentPreview'
import type { PlanComposerNotice } from './StudentPlanDocumentPreview'
import { Notice } from './components/ui'
import { StudentPlanMonthRange } from './StudentPlanMonthRange'
import { fullPlanMonthRange, schoolYearMonths } from './planMonthRange'
import type { PlanMonthRange } from './planMonthRange'
import { captureComposerPreferences, readComposerPreferences, recallComposerPreferences } from './planComposerPreferences'
import { commentsInlineControl, detailsControl, goalSupplementControl, pageBreakControl, selectedComposerModules, writingSnapshotPlacementControl, writingSnapshotWordPlacementControl } from './planCompositionOptions'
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
  const [appearance, setAppearance] = useState<'standard' | 'hybrid'>('standard')
  const hybrid = import.meta.env.DEV && appearance === 'hybrid'
  const glassControls = hybrid
  // This component is unmounted on close: every new session starts with all
  // selected modules included and Full layout. Saved choices apply only on Recall.
  const [excludedIds, setExcludedIds] = useState<Set<string>>(() => new Set())
  const [compressed, setCompressed] = useState(false)
  const [pageBreakOverrides, setPageBreakOverrides] = useState<Record<string, boolean>>({})
  const [detailsOverrides, setDetailsOverrides] = useState<Record<string, boolean>>({})
  const [writingSnapshotsAtEnd, setWritingSnapshotsAtEnd] = useState(false)
  const [writingWordSnapshotsAtEnd, setWritingWordSnapshotsAtEnd] = useState(false)
  const [goalObjectiveDetails, setGoalObjectiveDetails] = useState(false)
  const [goalCurriculumDetails, setGoalCurriculumDetails] = useState(false)
  const [commentsInline, setCommentsInline] = useState(false)
  const [savingPlan, setSavingPlan] = useState(false)
  const [monthRange, setMonthRange] = useState<PlanMonthRange>(() => ({ ...fullPlanMonthRange }))
  const [previewMonthRange, setPreviewMonthRange] = useState<PlanMonthRange>(() => ({ ...fullPlanMonthRange }))
  const excludedModules = modules.filter(module => module.name !== 'Student Details' && excludedIds.has(module.id))
  const includedCount = modules.length - excludedModules.length
  const behaviourIncluded = modules.some(module => module.name === 'Behaviour Plan' && !excludedIds.has(module.id))
  const [preferencesBusy, setPreferencesBusy] = useState<'save' | 'recall' | null>(null)
  const [notification, setNotification] = useState<PlanComposerNotice | null>(null)
  const preferencesRequest = useRef<AbortController | null>(null)
  useEffect(() => () => preferencesRequest.current?.abort(), [])
  useEffect(() => {
    if (!notification) return
    const timer = window.setTimeout(() => setNotification(null), 5000)
    return () => window.clearTimeout(timer)
  }, [notification])

  const handlePreferences = async (action: 'save' | 'recall') => {
    if (preferencesRequest.current) return
    const controller = new AbortController()
    preferencesRequest.current = controller
    setPreferencesBusy(action)
    setNotification(null)
    try {
      const captured = action === 'save' ? captureComposerPreferences(modules, {
        excludedIds, pageBreakOverrides, detailsOverrides, writingSnapshotsAtEnd, writingWordSnapshotsAtEnd,
        goalObjectiveDetails, goalCurriculumDetails, commentsInline,
      }) : undefined
      const response = await fetch('/api/me/plan-composer-preferences', {
        method: action === 'save' ? 'PUT' : 'GET', credentials: 'include', cache: 'no-store', redirect: 'manual', signal: controller.signal,
        ...(captured ? { headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(captured) } : {}),
      })
      if (controller.signal.aborted) return
      // Never follow an expired-session challenge into an interactive sign-in
      // from this background action or disturb the current composition draft.
      if (response.type === 'opaqueredirect' || response.status === 401 || response.status === 302)
        throw new Error('Your session has expired. Sign in again before saving or recalling preferences.')
      if (!response.ok) {
        const problem = await response.json().catch(() => null)
        throw new Error(problem?.title ?? 'Preferences could not be reached. Please try again.')
      }
      if (action === 'save') {
        setNotification({ tone: 'success', message: 'Module preferences saved to your account.' })
      } else {
        if (!response.headers.get('content-type')?.includes('application/json'))
          throw new Error('Preferences could not be reached. Please try again.')
        const result = await response.json()
        if (!result.preferences) {
          setNotification({ tone: 'info', message: 'You have no saved module preferences yet. Choose your options, then select Save Preferences.' })
          return
        }
        const saved = readComposerPreferences(result.preferences)
        const restored = recallComposerPreferences(modules, saved)
        if (controller.signal.aborted) return
        setExcludedIds(restored.excludedIds)
        setPageBreakOverrides(restored.pageBreakOverrides)
        setDetailsOverrides(restored.detailsOverrides)
        setWritingSnapshotsAtEnd(restored.writingSnapshotsAtEnd)
        setWritingWordSnapshotsAtEnd(restored.writingWordSnapshotsAtEnd)
        setGoalObjectiveDetails(restored.goalObjectiveDetails)
        setGoalCurriculumDetails(restored.goalCurriculumDetails)
        setCommentsInline(restored.commentsInline)
        const count = modules.filter(module => module.name !== 'Student Details' && saved.modules[module.id.toLowerCase()]).length
        setNotification({ tone: count ? 'success' : 'info', message: count ? `Preferences recalled for ${count} matching ${count === 1 ? 'module' : 'modules'}. Other modules use their defaults.`
          : 'No saved preferences match this plan’s modules. Module defaults applied.' })
      }
    } catch (error) {
      if (controller.signal.aborted) return
      setNotification({ tone: 'danger', message: error instanceof Error ? error.message : 'Preferences could not be reached. Please try again.' })
    } finally {
      if (!controller.signal.aborted) setPreferencesBusy(null)
      preferencesRequest.current = null
    }
  }

  useEffect(() => {
    // Keep dragging responsive without rebuilding a PDF for every pointer event.
    const timer = window.setTimeout(() => setPreviewMonthRange(monthRange), 250)
    return () => window.clearTimeout(timer)
  }, [monthRange])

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

  return <dialog ref={dialogRef} id={id} className={`ipp-compose-dialog ipp-no-print${hybrid ? ' ipp-compose-dialog--hybrid' : ''}`} style={bounds}
    data-help-topic={helpTopics.compose}
    aria-labelledby={titleId} aria-describedby={descriptionId}
    onCancel={event => { event.preventDefault(); onClose() }}>
    <header className="ipp-compose-heading">
      <div><span>Student Program Plan</span><h2 id={titleId}>Compose Plan</h2><p id={descriptionId}>{studentName} · {schoolYear}</p></div>
      <div className="ipp-compose-heading-actions">
        <ContextHelpButton topic={helpTopics.compose} label="Help with Compose Plan" iconOnly />
        {import.meta.env.DEV ? <div className="ipp-compose-appearance" role="group" aria-label="Dialog appearance comparison">
          <button type="button" aria-pressed={!hybrid} onClick={() => setAppearance('standard')}>Standard</button>
          <button type="button" aria-pressed={hybrid} onClick={() => setAppearance('hybrid')}>Hybrid</button>
        </div> : null}
        <ComposerButton glass={glassControls} variant="ghost" size="small" className="ipp-button-on-dark" icon={<X size={18} aria-hidden="true" />} aria-label="Close Compose Plan" title="Close Compose Plan" onClick={onClose} />
      </div>
    {notification ? <div className="ipp-compose-notification">
      <Notice tone={notification.tone} action={<ComposerButton glass={glassControls} variant="ghost" size="small"
        aria-label="Dismiss notification" title="Dismiss notification" icon={<X size={18} aria-hidden="true" />}
        onClick={() => setNotification(null)} />}>{notification.message}</Notice>
    </div> : null}
    </header>
    <div className="ipp-compose-grid">
      <section className="ipp-compose-preview" aria-label="PDF preview">
        <StudentPlanDocumentPreview id={previewId} endpoint={endpoint} planVersion={planVersion}
          saveEnabled={!preferencesBusy && monthRange.startMonth === previewMonthRange.startMonth && monthRange.endMonth === previewMonthRange.endMonth}
          onSavingChange={setSavingPlan}
          onNotify={setNotification}
          excludedModuleIds={excludedModules.map(module => module.id)}
          pageBreakOverrides={Object.fromEntries(modules.filter(module => module.name !== 'Student Details' && module.name !== 'Signatures'
            && !excludedIds.has(module.id) && pageBreakOverrides[module.id] !== undefined).map(module => [module.id, pageBreakOverrides[module.id]]))}
          detailsOverrides={Object.fromEntries(modules.filter(module => detailsControl(module, !excludedIds.has(module.id), detailsOverrides).visible
            && detailsOverrides[module.id] !== undefined).map(module => [module.id, detailsOverrides[module.id]]))}
          writingSnapshotsAtEnd={writingSnapshotsAtEnd && modules.some(module => module.name === 'Writing Snapshot' && !excludedIds.has(module.id))}
          writingWordSnapshotsAtEnd={writingWordSnapshotsAtEnd && modules.some(module => module.name === 'Writing Snapshot' && !excludedIds.has(module.id))}
          goalObjectiveDetails={goalObjectiveDetails && modules.some(module => module.name === 'Goals and Objectives' && !excludedIds.has(module.id))}
          goalCurriculumDetails={goalCurriculumDetails && modules.some(module => module.name === 'Goals and Objectives' && !excludedIds.has(module.id))}
          commentsInline={commentsInline && modules.some(module => module.name === 'Teacher Comment and Next Steps' && !excludedIds.has(module.id))}
          monthFilter={schoolYearMonths(schoolYear) ? previewMonthRange : null}
          notesAfterSectionModuleIds={[]} embedded previewEnabled={includedCount > 0} compressed={compressed} builderPreview glassControls={glassControls} />
      </section>
      <section className="ipp-compose-panel ipp-compose-modules" aria-labelledby={`${id}-modules`}>
        <header><h3 id={`${id}-modules`}>Modules</h3><span>{includedCount} of {modules.length} included</span></header>
        <div className="ipp-compose-module-list">
          {modules.map(module => {
            const included = module.name === 'Student Details' || !excludedIds.has(module.id)
            const pageBreak = pageBreakControl(module, included, compressed, pageBreakOverrides, commentsInline, behaviourIncluded)
            const details = detailsControl(module, included, detailsOverrides)
            const inline = commentsInlineControl(module, included, commentsInline)
            const placement = writingSnapshotPlacementControl(module, included, writingSnapshotsAtEnd)
            const wordPlacement = writingSnapshotWordPlacementControl(module, included, writingWordSnapshotsAtEnd)
            const objectiveDetails = goalSupplementControl(module, included, 'objective', goalObjectiveDetails)
            const curriculumDetails = goalSupplementControl(module, included, 'curriculum', goalCurriculumDetails)
            return <article key={module.id} className={`ipp-compose-module${included ? '' : ' is-excluded'}${wordPlacement.visible || inline.visible ? ' ipp-compose-module--writing' : ''}${objectiveDetails.visible ? ' ipp-compose-module--goals' : ''}`}>
              <div className="ipp-compose-module-name"><h4 title={module.name}>{module.name}</h4></div>
              <fieldset className="ipp-compose-module-controls" disabled={preferencesBusy !== null || savingPlan} aria-label={`Options for ${module.name}`}>
              {module.name !== 'Student Details' ? <>
                <ComposerButton glass={glassControls} variant="secondary" size="small" className={`ipp-compose-print-toggle ${included ? 'is-on' : 'is-off'}`}
                  aria-pressed={included} aria-label={`Include ${module.name} in PDF`} title={`${included ? 'Exclude' : 'Include'} ${module.name} ${included ? 'from' : 'in'} PDF`}
                  icon={included ? <Printer size={18} aria-hidden="true" /> : <PrinterX size={18} aria-hidden="true" />} onClick={() => toggleModule(module.id)} />
                {pageBreak.visible ? <span className="ipp-compose-control-tooltip" title={pageBreak.tooltip}>
                  <ComposerButton glass={glassControls} variant="secondary" size="small" className={`ipp-compose-page-break ${pageBreak.selected ? 'is-on' : 'is-off'}`}
                    disabled={pageBreak.disabled} aria-pressed={pageBreak.selected} aria-label={`Page break before ${module.name}`}
                    title={pageBreak.tooltip} icon={<BetweenHorizontalStart size={18} aria-hidden="true" />}
                    onClick={() => {
                      if (!pageBreak.disabled) setPageBreakOverrides(previous => ({ ...previous, [module.id]: !pageBreak.selected }))
                    }} />
                </span> : null}
              </> : null}
              {details.visible ?
                <ComposerButton glass={glassControls} variant="secondary" size="small" className={`ipp-compose-details-toggle ${details.selected ? 'is-on' : 'is-off'}`}
                  aria-pressed={details.selected} aria-label={details.accessibleLabel} title={details.tooltip}
                  icon={details.selected ? <Eye size={18} aria-hidden="true" /> : <EyeOff size={18} aria-hidden="true" />}
                  onClick={() => setDetailsOverrides(previous => ({ ...previous, [module.id]: !details.selected }))} />
              : null}
              {objectiveDetails.visible ? <ComposerButton glass={glassControls} variant="secondary" size="small"
                className={`ipp-compose-details-toggle ${objectiveDetails.selected ? 'is-on' : 'is-off'}`}
                aria-pressed={objectiveDetails.selected} aria-label={objectiveDetails.accessibleLabel} title={objectiveDetails.tooltip}
                icon={<ListChecks size={18} aria-hidden="true" />} onClick={() => setGoalObjectiveDetails(value => !value)} /> : null}
              {curriculumDetails.visible ? <ComposerButton glass={glassControls} variant="secondary" size="small"
                className={`ipp-compose-details-toggle ${curriculumDetails.selected ? 'is-on' : 'is-off'}`}
                aria-pressed={curriculumDetails.selected} aria-label={curriculumDetails.accessibleLabel} title={curriculumDetails.tooltip}
                icon={<BookOpen size={18} aria-hidden="true" />} onClick={() => setGoalCurriculumDetails(value => !value)} /> : null}
              {inline.visible ? <ComposerButton glass={glassControls} variant="secondary" size="small"
                className={`ipp-compose-placement-toggle ${inline.selected ? 'is-on' : 'is-off'}`}
                aria-pressed={inline.selected} aria-label={inline.accessibleLabel} title={inline.tooltip}
                icon={<WrapText size={18} aria-hidden="true" />} onClick={() => setCommentsInline(value => !value)} /> : null}
              {placement.visible ? <ComposerButton glass={glassControls} variant="secondary" size="small"
                className={`ipp-compose-placement-toggle ${placement.selected ? 'is-on' : 'is-off'}`}
                aria-pressed={placement.selected} aria-label={placement.accessibleLabel} title={placement.tooltip}
                icon={placement.selected ? <ArrowUpToLine size={18} aria-hidden="true" /> : <ArrowDownToLine size={18} aria-hidden="true" />}
                onClick={() => { setWritingSnapshotsAtEnd(value => !value); setWritingWordSnapshotsAtEnd(false) }} /> : null}
              {wordPlacement.visible ? <ComposerButton glass={glassControls} variant="secondary" size="small"
                className={`ipp-compose-placement-toggle ${wordPlacement.selected ? 'is-on' : 'is-off'}`}
                aria-pressed={wordPlacement.selected} aria-label={wordPlacement.accessibleLabel} title={wordPlacement.tooltip}
                icon={<ComposerWordDocumentIcon />}
                onClick={() => { setWritingWordSnapshotsAtEnd(value => !value); setWritingSnapshotsAtEnd(false) }} /> : null}
              </fieldset>
            </article>
          })}
        </div>
      </section>
      <section className="ipp-compose-panel ipp-compose-options" aria-labelledby={`${id}-options`}>
        <header><h3 id={`${id}-options`}>Additional Controls</h3><SlidersHorizontal size={18} aria-hidden="true" /></header>
        <div className="ipp-compose-options-body">
          <section className="ipp-compose-option">
            <h4>Plan layout</h4>
            <div className="ipp-compose-layout-switch">
              <span className={!compressed ? 'is-active' : undefined}>Full</span>
              <button type="button" className="ipp-compose-switch" role="switch" aria-label="Compressed layout" aria-checked={compressed}
                disabled={savingPlan}
                data-glass-host={glassControls ? '' : undefined} onClick={() => setCompressed(value => !value)}>
                {glassControls ? <ComposerGlassSurface still /> : null}<span />
              </button>
              <span className={compressed ? 'is-active' : undefined}>Compressed</span>
            </div>
          </section>
          <StudentPlanMonthRange schoolYear={schoolYear} value={monthRange} onChange={setMonthRange} disabled={savingPlan} />
          <StudentPlanComposerKey glass={glassControls} />
        </div>
        <footer className="ipp-compose-panel-footer">
          <ComposerButton glass={glassControls} variant="secondary" size="small" disabled={preferencesBusy !== null || savingPlan}
            onClick={() => void handlePreferences('recall')} title="Recall your saved module-card choices for this plan."
            icon={<FolderOpen size={16} aria-hidden="true" />}>{preferencesBusy === 'recall' ? 'Recalling…' : 'Recall Preferences'}</ComposerButton>
          <ComposerButton glass={glassControls} variant="secondary" size="small" disabled={preferencesBusy !== null || savingPlan}
            onClick={() => void handlePreferences('save')} title="Save the current module-card choices to your account for use on other students."
            icon={<Save size={16} aria-hidden="true" />}>{preferencesBusy === 'save' ? 'Saving…' : 'Save Preferences'}</ComposerButton>
        </footer>
      </section>
    </div>
    <footer className="ipp-compose-footer">
      <span><FileText size={16} aria-hidden="true" />{includedCount} {includedCount === 1 ? 'module' : 'modules'} included · {compressed ? 'Compressed' : 'Full'} layout</span>
      <ComposerButton glass={glassControls} variant="secondary" size="small" onClick={onClose}>Close</ComposerButton>
    </footer>
  </dialog>
}
