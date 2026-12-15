import { useEffect, useId, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { Eye, PencilLine, Plus, RefreshCw, Save, Signature, Trash2, UsersRound } from 'lucide-react'
import { Button, Dialog, Field, Notice } from './components/ui'
import { helpTopics } from './helpTopics'
import './StudentPlanExternalTeamMembers.css'

type TeamUser = { id: string; fullName: string; emailAddress: string; userPrincipalName: string }
type Member = { id: string; planId: string; name: string; externalUserId: string | null; fullName: string; emailAddress: string; userPrincipalName: string; role: number | null; roleLabel: string; eTag: string | null }
type TeamResponse = { planId: string; schoolYear: string; canEdit: boolean; members: Member[]; users: TeamUser[]; roles: { value: number; label: string }[] }
type Entry = { externalUserId: string | null; fullName: string; emailAddress: string; role: number | null }
function sentenceCaseRole(value: string) {
  const text = value.trim().toLowerCase()
  return text.charAt(0).toUpperCase() + text.slice(1)
}
async function requestError(result: Response) {
  const problem = await result.json().catch(() => ({})) as { title?: string }
  return problem.title || `The external team request failed (${result.status}).`
}

export function StudentPlanExternalTeamMembers({ baseUrl, onAddSignatory }: {
  baseUrl: string; onAddSignatory: (contact: { fullName: string; emailAddress: string }) => Promise<void>
}) {
  const [team, setTeam] = useState<TeamResponse | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [reload, setReload] = useState(0)
  const [managerOpen, setManagerOpen] = useState(false)
  const [editor, setEditor] = useState<{ member: Member | null; readOnly: boolean } | null>(null)
  const [remove, setRemove] = useState<Member | null>(null)
  const [removing, setRemoving] = useState(false)
  const [removeError, setRemoveError] = useState('')
  const [notice, setNotice] = useState('')
  const id = useId()
  const manageButton = useRef<HTMLButtonElement>(null)
  useEffect(() => {
    const controller = new AbortController()
    setLoading(true); setError('')
    fetch(`${baseUrl}/external-team`, { credentials: 'include', signal: controller.signal }).then(async result => {
      if (!result.ok) throw new Error(await requestError(result))
      const data = await result.json() as TeamResponse
      if (!controller.signal.aborted) setTeam(data)
    }).catch(cause => { if (!controller.signal.aborted) setError(cause instanceof Error ? cause.message : 'External team members could not be loaded.') })
      .finally(() => { if (!controller.signal.aborted) setLoading(false) })
    return () => controller.abort()
  }, [baseUrl, reload])
  useEffect(() => {
    if (!notice) return
    const timer = window.setTimeout(() => setNotice(''), 5000)
    return () => window.clearTimeout(timer)
  }, [notice])
  async function change(operation: 'create' | 'update' | 'remove', member: Member | null, entry?: Entry) {
    const result = await fetch(`${baseUrl}/external-team/changes`, { method: 'POST', credentials: 'include',
      headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ operation, id: member?.id, eTag: member?.eTag, entry }) })
    if (!result.ok) throw new Error(await requestError(result))
    setTeam(await result.json() as TeamResponse)
    setNotice(operation === 'create' ? 'External team member added.' : operation === 'remove' ? 'External team member removed.' : 'External team member updated.')
  }
  function cards(manage: boolean) {
    return <div className="ipp-external-team-list">{team?.members.map(member => <article className="ipp-external-team-card" key={member.id}>
      <header><div><strong>{member.fullName}</strong><span className="ipp-external-team-role">{sentenceCaseRole(member.roleLabel)}</span></div>
        <div className="ipp-external-team-actions">{manage && team.canEdit ? <>
          <Button variant="secondary" size="small" icon={<PencilLine size={15} />} disabled={loading || !member.eTag} onClick={() => setEditor({ member, readOnly: false })}>Edit</Button>
          <Button variant="danger" size="small" aria-label={`Remove ${member.fullName}`} icon={<Trash2 size={15} />} disabled={loading || !member.eTag}
            onClick={() => { setRemoveError(''); setRemove(member) }} />
        </> : <Button variant="secondary" size="small" icon={<Eye size={15} />} onClick={() => setEditor({ member, readOnly: true })}>View</Button>}</div>
      </header>
      <div><span>{member.emailAddress || 'Email not recorded'}</span><small>{member.externalUserId ? 'Linked User Role' : 'Manually entered contact'}</small></div>
    </article>)}</div>
  }
  return <section className="ipp-opening-section ipp-external-team" aria-labelledby={`${id}-heading`}>
    <header className="ipp-section-header">
      <span className="ipp-external-team-icon"><UsersRound size={20} aria-hidden="true" /></span>
      <div><h3 id={`${id}-heading`}>External Team Members</h3><p>People supporting the student’s Individual Education Plan.</p></div>
      <Button ref={manageButton} variant="secondary" size="small" icon={<UsersRound size={16} />} onClick={() => setManagerOpen(true)}>Manage external team</Button>
    </header>
    <div className="ipp-external-team-body" aria-busy={loading}>
      {error ? <Notice tone="danger" action={<Button variant="secondary" size="small" onClick={() => setReload(value => value + 1)}>Reload team</Button>}>{error}</Notice>
        : loading && !team ? <p role="status">Loading external team members…</p>
          : team?.members.length ? cards(false) : <p>No external team members have been assigned.</p>}
    </div>
    {managerOpen ? <Dialog open title="External Team Members" description="Student IPP" className="ipp-external-team-dialog"
      onClose={() => { if (!editor && !remove) setManagerOpen(false) }}
      footer={<Button variant="secondary" onClick={() => setManagerOpen(false)}>Close</Button>}
      headerActions={<Button variant="secondary" size="small" icon={<Plus size={16} />} disabled={loading || !team?.canEdit || !!error} onClick={() => setEditor({ member: null, readOnly: false })}>Add member</Button>}>
      <div className="ipp-external-team-toolbar"><span>{team?.members.length ?? 0} team {team?.members.length === 1 ? 'member' : 'members'}</span>
        <Button variant="secondary" size="small" icon={<RefreshCw size={16} />} disabled={loading} onClick={() => setReload(value => value + 1)}>Refresh</Button></div>
      {notice ? <Notice tone="success">{notice}</Notice> : null}
      {error ? <Notice tone="danger">{error}</Notice> : null}
      {team && !team.canEdit ? <Notice tone="info">This previous-year team is read-only.</Notice> : null}
      {loading ? <p role="status">Loading external team members…</p> : team?.members.length ? cards(true) : <p>No external team members have been assigned.</p>}
    </Dialog> : null}
    {editor && team ? <ExternalTeamEditor key={`${editor.member?.id ?? 'new'}:${editor.readOnly}`} member={editor.member} users={team.users} roles={team.roles}
      readOnly={editor.readOnly} canAddSignatory={team.canEdit} onAddSignatory={onAddSignatory}
      onClose={() => setEditor(null)} onSave={async entry => { await change(editor.member ? 'update' : 'create', editor.member, entry); setEditor(null) }} /> : null}
    {remove ? <Dialog open title="Remove external team member" className="ipp-external-team-dialog" onClose={() => { if (!removing) setRemove(null) }}
      footer={<><Button variant="secondary" disabled={removing} onClick={() => setRemove(null)}>Cancel</Button>
        <Button variant="danger" disabled={removing} icon={<Trash2 size={16} />} onClick={() => void (async () => {
          setRemoving(true); setRemoveError('')
          try { await change('remove', remove); setRemove(null) }
          catch (cause) { setRemoveError(cause instanceof Error ? cause.message : 'The team member could not be removed.') }
          finally { setRemoving(false) }
        })()}>{removing ? 'Removing…' : 'Remove member'}</Button></>}>
      <p>Remove <strong>{remove.fullName}</strong> from this IPP’s external team?</p>
      {removeError ? <Notice tone="danger">{removeError}</Notice> : null}
    </Dialog> : null}
  </section>
}

function ExternalTeamEditor({ member, users, roles, readOnly, canAddSignatory, onAddSignatory, onClose, onSave }: {
  member: Member | null; users: TeamUser[]; roles: TeamResponse['roles']; onClose: () => void; onSave: (input: Entry) => Promise<void>
  readOnly: boolean; canAddSignatory: boolean; onAddSignatory: (contact: { fullName: string; emailAddress: string }) => Promise<void>
}) {
  const [userId, setUserId] = useState(member?.externalUserId ?? '')
  const [fullName, setFullName] = useState(member?.fullName ?? '')
  const [emailAddress, setEmailAddress] = useState(member?.emailAddress ?? '')
  const [role, setRole] = useState(member?.role?.toString() ?? '')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const id = useId()
  const firstField = useRef<HTMLSelectElement>(null)
  const [openingSignature, setOpeningSignature] = useState(false)
  const working = busy || openingSignature
  const initial = useRef(JSON.stringify({ userId, fullName, emailAddress, role }))
  const dirty = initial.current !== JSON.stringify({ userId, fullName, emailAddress, role })
  const linkedUser = users.find(user => user.id === userId) ?? (member?.externalUserId === userId && userId
    ? { id: userId, fullName: member.fullName, emailAddress: member.emailAddress, userPrincipalName: member.userPrincipalName } : null)
  const visibleName = userId ? linkedUser?.fullName ?? '' : fullName
  const visibleEmail = userId ? linkedUser?.emailAddress ?? '' : emailAddress
  function close() { if (!working && (!dirty || window.confirm('Discard these external team member changes?'))) onClose() }
  async function addSignatory() {
    if (working) return
    setOpeningSignature(true); setError('')
    try { await onAddSignatory({ fullName: visibleName.trim(), emailAddress: visibleEmail.trim() }) }
    catch (cause) { setError(cause instanceof Error ? cause.message : 'Signature details could not be loaded.') }
    finally { setOpeningSignature(false) }
  }
  async function save(event: FormEvent) {
    event.preventDefault(); if (working || readOnly) return
    setBusy(true); setError('')
    try { await onSave({ externalUserId: userId || null, fullName, emailAddress, role: role ? Number(role) : null }) }
    catch (cause) { setError(cause instanceof Error ? cause.message : 'The team member could not be saved.') }
    finally { setBusy(false) }
  }
  return <Dialog open title={readOnly ? 'View external team member' : member ? 'Update external team member' : 'Add external team member'} description="Student IPP" className="ipp-external-team-dialog" helpTopic={helpTopics.externalTeam}
    initialFocusRef={readOnly ? undefined : firstField} onClose={close} footer={<>
      {member && canAddSignatory ? <Button variant="secondary" icon={<Signature size={16} />} busy={openingSignature}
        disabled={working || !visibleName.trim() || !/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(visibleEmail.trim())}
        onClick={() => void addSignatory()}>Add as signatory</Button> : null}
      <Button variant="secondary" disabled={working} onClick={close}>{readOnly ? 'Close' : 'Cancel'}</Button>
      {!readOnly ? <Button variant="primary" icon={<Save size={16} />} type="submit" form={id} disabled={working || !role || (!userId && (!fullName.trim() || !emailAddress.trim()))}>
        {busy ? 'Saving…' : 'Save member'}</Button> : null}</>}>
    <form id={id} className="ipp-external-team-form" onSubmit={event => void save(event)} aria-busy={working}>
      {error ? <Notice tone="danger">{error}</Notice> : null}
      <Field id={`${id}-user`} label="External team member" description="Choose a User Role marked External Team Member = Yes, or leave this blank and enter the contact’s details.">
        <select ref={firstField} id={`${id}-user`} value={userId} disabled={working || readOnly} aria-describedby={`${id}-user-description`} onChange={event => setUserId(event.target.value)}>
          <option value="">Enter Full Name and Email Address</option>
          {member?.externalUserId && !users.some(user => user.id === member.externalUserId) ? <option value={member.externalUserId} disabled>{member.fullName} (existing selection)</option> : null}
          {users.map(user => <option key={user.id} value={user.id} disabled={!user.userPrincipalName}>{user.fullName} — {user.userPrincipalName || 'UPN missing'}</option>)}
        </select>
      </Field>
      {!users.length ? <Notice tone="info">No User Roles are currently marked External Team Member = Yes. Enter the contact’s Full Name and Email Address below.</Notice> : null}
      <Field id={`${id}-role`} label="External user role" required>
        <select id={`${id}-role`} required value={role} disabled={working || readOnly} onChange={event => setRole(event.target.value)}>
          <option value="">Select a role</option>{roles.map(option => <option key={option.value} value={option.value}>{sentenceCaseRole(option.label)}</option>)}
        </select>
      </Field>
      <Field id={`${id}-name`} label="Full Name" required={!userId}>
        <input id={`${id}-name`} required={!userId} value={visibleName} maxLength={300}
          disabled={working || readOnly || !!userId} onChange={event => setFullName(event.target.value)} />
      </Field>
      <Field id={`${id}-email`} label="Email Address" required={!userId}>
        <input id={`${id}-email`} type="email" required={!userId} value={visibleEmail} maxLength={300}
          disabled={working || readOnly || !!userId} onChange={event => setEmailAddress(event.target.value)} />
      </Field>
    </form>
  </Dialog>
}
