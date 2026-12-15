import { createContext, useContext } from 'react'

export type HelpOpenOptions = { mode?: 'context' | 'guide'; trigger?: HTMLElement | null }
export const HelpContext = createContext<(topic: string, options?: HelpOpenOptions) => void>(() => {})
export const useContextHelp = () => useContext(HelpContext)

export const ContextHelpVisibilityContext = createContext<{ visible: boolean; setVisible: (visible: boolean) => void }>({
  visible: true,
  setVisible: () => {},
})
export const useContextHelpVisibility = () => useContext(ContextHelpVisibilityContext)
