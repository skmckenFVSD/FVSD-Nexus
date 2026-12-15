export type HelpSide = 'left' | 'right'
type AnchorBounds = { left: number; right: number; top: number }
type BodyBounds = { top: number; bottom: number; left?: number; right?: number }

// Keep help on the opposite edge from its source. Placement stays fixed while
// the user scrolls or changes screens; resize keeps it inside the viewport.
export function contextHelpPlacement(viewport: { width: number; height: number }, anchor?: AnchorBounds, railWidth?: number, side?: HelpSide, body?: BodyBounds) {
  const edge = 16
  const bodyLeft = Math.max(edge, body?.left ?? edge)
  const bodyRight = Math.min(body?.right ?? viewport.width - edge, viewport.width - edge)
  const width = Math.min(railWidth || Math.min(352, Math.max(288, viewport.width * .24)), Math.max(0, bodyRight - bodyLeft))
  const resolvedSide = side ?? (anchor && (anchor.left + anchor.right) / 2 > viewport.width / 2 ? 'left' : 'right')
  const top = Math.max(edge, Math.min(body?.top ?? edge, viewport.height - edge * 2))
  const bottom = Math.max(top, Math.min(body?.bottom ?? viewport.height - edge, viewport.height - edge))
  return { side: resolvedSide, width, left: resolvedSide === 'left' ? bodyLeft : bodyRight - width,
    top, height: bottom - top }
}
