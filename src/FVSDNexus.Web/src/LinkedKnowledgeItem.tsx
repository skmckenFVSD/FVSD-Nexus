import { createElement, useMemo } from 'react'
import type { ReactNode } from 'react'
import { GraduationCap, Lightbulb, Wrench } from 'lucide-react'
import type { CurriculumItem } from './StudentPlanCurriculumPicker'

const allowed = new Set(['p', 'div', 'span', 'strong', 'b', 'em', 'i', 'u', 's', 'ul', 'ol', 'li', 'br', 'blockquote', 'table', 'thead', 'tbody', 'tr', 'th', 'td'])
const discarded = new Set(['script', 'style', 'template', 'iframe', 'object', 'embed', 'svg', 'math', 'form', 'input', 'button', 'img', 'video', 'audio', 'link', 'meta'])

function RichText({ value }: { value?: string | null }) {
  const content = useMemo(() => {
    if (!value?.trim()) return null
    const document = new DOMParser().parseFromString(value, 'text/html')
    function render(node: Node, key: string): ReactNode {
      if (node.nodeType === Node.TEXT_NODE) return node.textContent
      if (node.nodeType !== Node.ELEMENT_NODE) return null
      const tag = (node as Element).tagName.toLowerCase()
      if (discarded.has(tag)) return null
      const children = Array.from(node.childNodes).map((child, index) => render(child, `${key}-${index}`))
      // Reconstruct formatting elements; source attributes, styles and embedded content are never copied.
      if (!allowed.has(tag)) return children
      return tag === 'br' ? createElement('br', { key }) : createElement(tag, { key }, ...children)
    }
    return Array.from(document.body.childNodes).map((node, index) => render(node, String(index)))
  }, [value])
  return <div className="ipp-curriculum-rich-text">{content ?? <p className="ipp-knowledge-empty">Not recorded</p>}</div>
}

export function LinkedKnowledgeItem({ item }: { item: CurriculumItem }) {
  return <div className="ipp-linked-knowledge-grid">
    <section><h5><GraduationCap size={18} aria-hidden="true" />Knowledge</h5><RichText value={item.knowledge} /></section>
    <section><h5><Lightbulb size={18} aria-hidden="true" />Understanding</h5><RichText value={item.understanding} /></section>
    <section><h5><Wrench size={18} aria-hidden="true" />Skills and procedures</h5><RichText value={item.skillsAndProcedures} /></section>
  </div>
}
