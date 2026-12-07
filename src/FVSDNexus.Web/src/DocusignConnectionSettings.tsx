import { useEffect, useState } from 'react'
import { CircleAlert, Link2, RefreshCw, Signature } from 'lucide-react'
import { Button } from './components/ui'

type Status = {
  configured: boolean
  connected: boolean
  environment: string
  authenticationMode: string
  designatedAccountEmail: string
  connectedEmail: string | null
  missingConfiguration: string[]
  mcpEndpoint: string
}

export function DocusignConnectionSettings() {
  const [status, setStatus] = useState<Status | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [result, setResult] = useState<string | null>(null)
  const load = async (signal?: AbortSignal) => {
    const response = await fetch('/api/integrations/docusign/status', { credentials: 'include', signal })
    const data = await response.json()
    if (!response.ok) throw new Error(data.title ?? 'The Docusign connection could not be loaded.')
    setStatus(data as Status)
  }
  useEffect(() => {
    const controller = new AbortController()
    void load(controller.signal).catch((requestError: unknown) => {
      if (!controller.signal.aborted) setError(requestError instanceof Error ? requestError.message : 'The Docusign connection could not be loaded.')
    })
    return () => controller.abort()
  }, [])

  const run = async (action: 'connect' | 'test') => {
    setBusy(true)
    setError(null)
    setResult(null)
    try {
      const response = await fetch(`/api/integrations/docusign/${action}`, {
        method: 'POST', credentials: 'include', headers: { 'X-FVSD-Nexus-Integration': '1' },
      })
      const data = await response.json()
      if (!response.ok) throw new Error(data.title ?? data.error ?? 'Docusign could not complete the request.')
      if (action === 'connect') {
        window.location.assign(data.authorizationUrl as string)
        return
      }
      setResult(`${data.message as string} ${(data.tools as unknown[]).length} tools available.`)
      await load()
    } catch (requestError) {
      setError(requestError instanceof Error ? requestError.message : 'Docusign could not complete the request.')
    } finally { setBusy(false) }
  }

  return (
    <article className="hd-security-card hd-docusign-connection">
      <header><Signature aria-hidden="true" /><div><span>Shared integration</span><h2>Docusign connection</h2></div></header>
      <p>All Nexus signature requests use one designated Docusign account. This connection stays the same when the signed-in Nexus user changes.</p>
      <dl>
        <div><dt>Connection</dt><dd>{status ? status.connected ? 'Connected' : status.configured ? 'Ready to connect' : 'Registration required' : 'Loading…'}</dd></div>
        <div><dt>Designated account</dt><dd>{status?.designatedAccountEmail || 'Not configured'}</dd></div>
        {status?.connectedEmail ? <div><dt>Connected as</dt><dd>{status.connectedEmail}</dd></div> : null}
        <div><dt>Environment</dt><dd>{status?.environment ?? '—'}</dd></div>
        <div><dt>Authentication</dt><dd>{status?.authenticationMode === 'JwtGrant' ? 'Service account (JWT)' : 'Designated account sign-in (OAuth)'}</dd></div>
      </dl>
      {status?.missingConfiguration.length ? <div className="hd-docusign-connection__setup"><strong>Complete server setup</strong><ul>{status.missingConfiguration.map((item) => <li key={item}>{item}</li>)}</ul></div> : null}
      {error ? <p className="hd-docusign-connection__error" role="alert"><CircleAlert size={16} aria-hidden="true" />{error}</p> : null}
      {result ? <p role="status">{result}</p> : null}
      <div className="hd-docusign-connection__actions">
        <Button size="small" icon={<Link2 size={16} aria-hidden="true" />} disabled={busy || !status?.configured} onClick={() => void run('connect')}>{status?.authenticationMode === 'JwtGrant' ? 'Authorize designated account' : status?.connected ? 'Reconnect designated account' : 'Connect designated account'}</Button>
        <Button size="small" variant="secondary" icon={<RefreshCw size={16} aria-hidden="true" />} disabled={busy || !status?.configured} onClick={() => void run('test')}>{busy ? 'Working…' : 'Test MCP connection'}</Button>
      </div>
    </article>
  )
}
