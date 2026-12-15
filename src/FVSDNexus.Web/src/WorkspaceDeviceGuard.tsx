import { useEffect, useId, useRef, useState } from 'react'
import { RotateCw, Tablet } from 'lucide-react'
import { requestLandscapeLock, workspaceDeviceIssue } from './design-system/deviceSupport'
import type { WorkspaceDeviceIssue } from './design-system/deviceSupport'

function readDeviceIssue() {
  return workspaceDeviceIssue({
    coarsePointer: window.matchMedia('(any-pointer: coarse)').matches,
    screenWidth: window.screen.width,
    screenHeight: window.screen.height,
    orientationType: window.screen.orientation?.type,
  })
}

export function WorkspaceDeviceGuard() {
  const [issue, setIssue] = useState<WorkspaceDeviceIssue>(readDeviceIssue)
  const dialog = useRef<HTMLDialogElement>(null)
  const returnFocus = useRef<HTMLElement | null>(null)
  const titleId = useId()
  const descriptionId = useId()
  useEffect(() => {
    const pointer = window.matchMedia('(any-pointer: coarse)')
    const update = () => setIssue(readDeviceIssue())
    const lock = () => {
      update()
      if (pointer.matches && readDeviceIssue() !== 'phone')
        void requestLandscapeLock(window.screen.orientation, Boolean(document.fullscreenElement))
    }
    pointer.addEventListener('change', update)
    window.addEventListener('resize', update)
    window.addEventListener('orientationchange', update)
    window.screen.orientation?.addEventListener('change', update)
    document.addEventListener('fullscreenchange', lock)
    lock()
    return () => {
      pointer.removeEventListener('change', update)
      window.removeEventListener('resize', update)
      window.removeEventListener('orientationchange', update)
      window.screen.orientation?.removeEventListener('change', update)
      document.removeEventListener('fullscreenchange', lock)
    }
  }, [])

  useEffect(() => {
    const element = dialog.current
    if (!element) return
    if (issue && !element.open) {
      returnFocus.current = document.activeElement instanceof HTMLElement ? document.activeElement : null
      // The native top layer also covers any already-open form dialogs. They
      // remain mounted with their drafts intact while the device is rotated.
      element.showModal()
      element.focus({ preventScroll: true })
    } else if (!issue && element.open) {
      element.close()
      if (returnFocus.current?.isConnected) returnFocus.current.focus({ preventScroll: true })
    }
  }, [issue])

  return <dialog ref={dialog} className="workspace-device-dialog" tabIndex={-1}
    aria-labelledby={titleId} aria-describedby={descriptionId} onCancel={event => event.preventDefault()}>
    <header>FVSD Nexus</header>
    <div>
      {issue === 'phone' ? <Tablet size={40} aria-hidden="true" /> : <RotateCw size={40} aria-hidden="true" />}
      <h1 id={titleId}>{issue === 'phone' ? 'Use a tablet or desktop' : 'Rotate your tablet to landscape'}</h1>
      <p id={descriptionId}>{issue === 'phone'
        ? 'Phone screens are not supported. Open Nexus on an iPad or larger tablet in landscape, or on a desktop.'
        : 'Nexus uses landscape on tablets. Turn off portrait orientation lock on your device, then rotate it.'}</p>
      {issue === 'portrait' ? <p>Keep this page open. Your current work stays in place.</p> : null}
    </div>
  </dialog>
}
