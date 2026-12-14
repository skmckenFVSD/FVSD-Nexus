import { useEffect, useId, useMemo, useRef } from 'react'
import { Bold, Italic, Underline, List, ListOrdered, Undo2, Redo2 } from 'lucide-react'
import { Button } from './ui'
import './RichTextEditor.css'

const allowed = new Set(['p', 'div', 'span', 'b', 'strong', 'i', 'em', 'u', 's', 'br', 'ul', 'ol', 'li', 'blockquote', 'h2', 'h3', 'h4', 'table', 'thead', 'tbody', 'tr', 'th', 'td'])
const discarded = new Set(['script', 'style', 'template', 'iframe', 'object', 'embed', 'svg', 'math', 'form', 'input', 'button', 'img', 'video', 'audio', 'link', 'meta'])

// Rebuild supported formatting from inert markup. Never copy source attributes,
// URLs, handlers or embedded content into the live editor or read-only view.
export function safeRichText(value: string): string {
  const doc = new DOMParser().parseFromString('', 'text/html')
  if (!/<[a-z!][^>]*>/i.test(value)) {
    value.split(/\r?\n/).forEach((line, index) => {
      if (index) doc.body.append(doc.createElement('br'))
      doc.body.append(doc.createTextNode(line))
    })
    return doc.body.innerHTML
  }
  const source = new DOMParser().parseFromString(value, 'text/html')
  function copy(node: Node, parent: Node) {
    if (node.nodeType === Node.TEXT_NODE) { parent.appendChild(doc.createTextNode(node.textContent ?? '')); return }
    if (node.nodeType !== Node.ELEMENT_NODE) return
    const element = node as HTMLElement, tag = element.tagName.toLowerCase()
    if (discarded.has(tag)) return
    let target = parent
    if (allowed.has(tag)) { target = parent.appendChild(doc.createElement(tag)) }
    // Dataverse rich text frequently uses styled spans for these basic formats.
    if (tag === 'span') {
      const weight = element.style.fontWeight
      if (weight === 'bold' || Number(weight) >= 600) target = target.appendChild(doc.createElement('strong'))
      if (element.style.fontStyle === 'italic') target = target.appendChild(doc.createElement('em'))
      if (element.style.textDecoration.includes('underline') || element.style.textDecorationLine.includes('underline')) target = target.appendChild(doc.createElement('u'))
    }
    Array.from(node.childNodes).forEach(child => copy(child, target))
  }
  Array.from(source.body.childNodes).forEach(node => copy(node, doc.body))
  return doc.body.innerHTML
}

export function RichTextView({ value }: { value: string }) {
  const html = useMemo(() => safeRichText(value), [value])
  return html ? <div className="nexus-rich-content" dangerouslySetInnerHTML={{ __html: html }} /> : <p className="nexus-rich-empty">Not recorded</p>
}

export function RichTextEditor({ value, onChange, label, disabled = false, maxLength = 10000, compact = false }: {
  value: string; onChange: (value: string) => void; label: string; disabled?: boolean; maxLength?: number; compact?: boolean
}) {
  const editor = useRef<HTMLDivElement>(null)
  const selection = useRef<Range | null>(null)
  const initial = useRef(value)
  const hintId = useId()
  useEffect(() => { if (editor.current) editor.current.innerHTML = safeRichText(initial.current) }, [])
  function remember() {
    const current = window.getSelection()
    if (current?.rangeCount && editor.current?.contains(current.anchorNode)) selection.current = current.getRangeAt(0).cloneRange()
  }
  function changed() { if (editor.current) onChange(safeRichText(editor.current.innerHTML)); remember() }
  function command(action: string, argument?: string) {
    if (disabled || !editor.current) return
    editor.current.focus()
    const current = window.getSelection()
    if (selection.current && editor.current.contains(selection.current.commonAncestorContainer)) {
      current?.removeAllRanges(); current?.addRange(selection.current)
    }
    document.execCommand(action, false, argument)
    changed()
  }
  const tools = [
    { label: 'Bold', command: 'bold', icon: <Bold size={15} /> },
    { label: 'Italic', command: 'italic', icon: <Italic size={15} /> },
    { label: 'Underline', command: 'underline', icon: <Underline size={15} /> },
    { label: 'Bulleted list', command: 'insertUnorderedList', icon: <List size={15} /> },
    { label: 'Numbered list', command: 'insertOrderedList', icon: <ListOrdered size={15} /> },
    { label: 'Undo', command: 'undo', icon: <Undo2 size={15} /> },
    { label: 'Redo', command: 'redo', icon: <Redo2 size={15} /> },
  ]
  return <div className={`nexus-rich-editor${compact ? ' nexus-rich-editor--compact' : ''}`}>
    <div className="nexus-rich-toolbar" role="group" aria-label={`${label} formatting`}>
      {tools.map(tool => <Button key={tool.command} type="button" variant="ghost" size="small" title={tool.label} aria-label={tool.label} disabled={disabled}
        onMouseDown={event => event.preventDefault()} onClick={() => command(tool.command)}>{tool.icon}</Button>)}
    </div>
    <div ref={editor} className="nexus-rich-content nexus-rich-input" role="textbox" aria-label={label} aria-multiline="true" aria-describedby={hintId} aria-disabled={disabled}
      contentEditable={!disabled} suppressContentEditableWarning onInput={changed} onKeyUp={remember} onMouseUp={remember} onBlur={remember}
      onPaste={event => { event.preventDefault(); command('insertHTML', safeRichText(event.clipboardData.getData('text/html') || event.clipboardData.getData('text/plain'))) }}
      onDrop={event => event.preventDefault()} />
    <span id={hintId} className="nexus-rich-hint">Up to {maxLength.toLocaleString('en-CA')} characters, including formatting.</span>
  </div>
}
