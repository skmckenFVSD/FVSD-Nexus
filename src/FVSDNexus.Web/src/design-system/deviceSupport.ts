export type WorkspaceDeviceIssue = 'phone' | 'portrait' | null
export type WorkspaceDeviceMetrics = {
  coarsePointer: boolean
  screenWidth: number
  screenHeight: number
  orientationType?: string
}

// Use device screen geometry, not the visual viewport: opening the keyboard or
// zooming a page must not turn a supported tablet into an unsupported phone.
export function workspaceDeviceIssue(device: WorkspaceDeviceMetrics): WorkspaceDeviceIssue {
  if (!device.coarsePointer || device.screenWidth <= 0 || device.screenHeight <= 0) return null
  if (Math.max(device.screenWidth, device.screenHeight) < 1024) return 'phone'
  const portrait = device.orientationType?.startsWith('portrait')
    ?? device.screenHeight > device.screenWidth
  return portrait ? 'portrait' : null
}

type LandscapeOrientation = { lock?: (orientation: 'landscape') => Promise<void> }
export async function requestLandscapeLock(orientation: LandscapeOrientation | undefined, fullscreen: boolean): Promise<boolean> {
  if (!fullscreen || typeof orientation?.lock !== 'function') return false
  try { await orientation.lock('landscape'); return true } catch { return false }
}

// CSS pixel sizes for the review matrix, not claims of full device emulation.
export const tabletReviewViewports = [
  { name: 'Compact tablet', width: 1024, height: 768 },
  { name: 'Shallow tablet', width: 1133, height: 744 },
  { name: 'Medium tablet', width: 1194, height: 834 },
  { name: 'Large tablet', width: 1366, height: 1024 },
  { name: 'Browser chrome stress', width: 1024, height: 640 },
] as const

export const workspaceReviewViewports = [
  { id: 'chromebook', name: 'Chromebook baseline', width: 1024, height: 768, input: 'Mouse and keyboard' },
  ...tabletReviewViewports.map((viewport, index) => ({ ...viewport, id: `tablet-${index}`, input: 'Tablet layout; touch must be checked separately' })),
] as const
