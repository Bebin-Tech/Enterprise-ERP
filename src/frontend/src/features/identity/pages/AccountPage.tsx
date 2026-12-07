import { useState } from 'react';
import { Navigate } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { z } from 'zod';
import { RoleAssignments } from './RoleAssignments';
import { http } from '../../../lib/http/client';
import { useAuth } from '../../../lib/auth/auth-context';
import {
  authError,
  command,
  ensureSession,
  selectCompany,
  refreshSession,
} from '../../../lib/auth/session';

const membershipSchema = z.array(
  z.object({ id: z.string(), companyId: z.string(), companyName: z.string(), status: z.string() }),
);
const companySchema = z.array(
  z.object({
    id: z.string(),
    name: z.string(),
    slug: z.string(),
    status: z.string(),
    version: z.string(),
  }),
);
export function AccountPage() {
  const auth = useAuth();
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const memberships = useQuery({
    queryKey: ['auth', 'memberships', auth.account?.id],
    enabled: !!auth.account,
    queryFn: async () => {
      await ensureSession();
      return membershipSchema.parse((await http.get('/auth/memberships')).data);
    },
  });
  if (auth.loading)
    return (
      <div className="details-panel" role="status">
        Loading your account…
      </div>
    );
  if (!auth.account) return <Navigate to="/auth/login" replace />;
  return (
    <>
      <div className="page-heading">
        <div>
          <p className="eyebrow">ACCOUNT & ACCESS</p>
          <h1>Your secure workspace</h1>
          <p className="subtitle">{auth.account.email}</p>
        </div>
        <button
          className="button"
          onClick={() => void auth.logout().catch((e) => setError(authError(e)))}
        >
          Sign out
        </button>
      </div>
      {error && (
        <p role="alert" className="error-panel">
          {error}
        </p>
      )}
      <section className="details-panel">
        <h2>Your companies</h2>
        <p className="subtitle">
          Choose an active membership. Switching companies clears cached company data.
        </p>
        {memberships.isPending && <p role="status">Loading memberships…</p>}
        {memberships.isError && <p role="alert">{authError(memberships.error)}</p>}
        {memberships.data?.length === 0 && (
          <p>No company memberships are assigned to this account.</p>
        )}
        <div className="account-list">
          {memberships.data?.map((member) => (
            <div key={member.id}>
              <div>
                <strong>{member.companyName}</strong>
                <p>
                  {member.status}
                  {member.companyId === auth.account?.companyId ? ' · Current company' : ''}
                </p>
              </div>
              {member.status === 'Active' && member.companyId !== auth.account?.companyId && (
                <button
                  disabled={busy}
                  className="button"
                  onClick={async () => {
                    setBusy(true);
                    setError('');
                    try {
                      await selectCompany(member.id);
                      await auth.reload();
                    } catch (e) {
                      setError(authError(e));
                    } finally {
                      setBusy(false);
                    }
                  }}
                >
                  Open company
                </button>
              )}
            </div>
          ))}
        </div>
        {auth.account.audience === 'bebin-selection' && (
          <p className="form-hint">
            Company access is available after email verification and platform activation.
          </p>
        )}
      </section>
      {auth.account.audience === 'bebin-platform' && <PlatformCompanies />}
      {auth.account.permissions['identity.roles.manage']?.includes('Company') && <RoleManagement />}
      <MfaSettings />
      <SessionSettings />
    </>
  );
}
function PlatformCompanies() {
  const [reason, setReason] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const companies = useQuery({
    queryKey: ['platform', 'companies'],
    queryFn: async () => {
      await ensureSession();
      return companySchema.parse((await http.get('/platform/companies')).data);
    },
  });
  return (
    <section className="details-panel">
      <h2>Company activation</h2>
      <p className="subtitle">
        Platform access manages company lifecycle. It does not grant access to private company
        records.
      </p>
      <label>
        Reason for the change
        <input value={reason} onChange={(event) => setReason(event.target.value)} maxLength={200} />
      </label>
      {companies.isPending && <p role="status">Loading companies…</p>}
      {companies.isError && <p role="alert">{authError(companies.error)}</p>}
      {error && (
        <p role="alert" className="form-error">
          {error}
        </p>
      )}
      <div className="account-list">
        {companies.data?.map((company) => (
          <div key={company.id}>
            <div>
              <strong>{company.name}</strong>
              <p>
                {company.slug} · {company.status}
              </p>
            </div>
            <button
              className="button"
              disabled={busy || !reason.trim()}
              onClick={async () => {
                setBusy(true);
                setError('');
                try {
                  await ensureSession();
                  await command(
                    `/platform/companies/${company.id}/${company.status === 'Active' ? 'suspend' : 'activate'}`,
                    { reason, version: company.version },
                  );
                  await companies.refetch();
                } catch (e) {
                  setError(authError(e));
                } finally {
                  setBusy(false);
                }
              }}
            >
              {company.status === 'Active' ? 'Suspend' : 'Activate'}
            </button>
          </div>
        ))}
      </div>
    </section>
  );
}
function MfaSettings() {
  const auth = useAuth();
  const [password, setPassword] = useState('');
  const [code, setCode] = useState('');
  const [secret, setSecret] = useState('');
  const [codes, setCodes] = useState<string[]>([]);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  return (
    <section className="details-panel">
      <h2>Authenticator security</h2>
      <p className="subtitle">
        Re-enter your password to enroll an authenticator. Enabling MFA ends existing sessions.
      </p>
      <form
        onSubmit={async (event) => {
          event.preventDefault();
          setBusy(true);
          setError('');
          try {
            await ensureSession();
            if (!secret) {
              const result = await command<{ secret: string }>('/auth/mfa/setup', { password });
              if (!(await refreshSession()))
                throw new Error('Please sign in again to finish authenticator enrollment.');
              setSecret(result.secret);
            } else {
              const result = await command<{ recoveryCodes: string[] }>('/auth/mfa/confirm', {
                password,
                code,
              });
              setCodes(result.recoveryCodes);
              setPassword('');
              setCode('');
              setSecret('');
            }
          } catch (e) {
            setError(authError(e));
          } finally {
            setBusy(false);
          }
        }}
      >
        {!codes.length && (
          <>
            <label>
              Current password
              <input
                type="password"
                autoComplete="current-password"
                required
                value={password}
                onChange={(event) => setPassword(event.target.value)}
              />
            </label>
            {secret && (
              <>
                <p>Enter this setup key into your authenticator app:</p>
                <code className="mfa-secret">{secret}</code>
                <label>
                  Six-digit authenticator code
                  <input
                    inputMode="numeric"
                    autoComplete="one-time-code"
                    required
                    value={code}
                    onChange={(event) => setCode(event.target.value)}
                  />
                </label>
              </>
            )}
            {error && (
              <p role="alert" className="form-error">
                {error}
              </p>
            )}
            <button className="button" disabled={busy}>
              {secret ? 'Enable MFA' : 'Set up authenticator'}
            </button>
          </>
        )}
        {!!codes.length && (
          <div role="status">
            <p>Save these recovery codes securely. Each code works once.</p>
            <pre className="mfa-secret">{codes.join('\n')}</pre>
            <button
              type="button"
              className="button"
              onClick={() => {
                setCodes([]);
                void auth.logout().catch(() => undefined);
              }}
            >
              I saved my codes — sign in again
            </button>
          </div>
        )}
      </form>
    </section>
  );
}
function SessionSettings() {
  const auth = useAuth();
  const [error, setError] = useState('');
  const sessions = useQuery({
    queryKey: ['auth', 'sessions', auth.account?.id],
    queryFn: async () => {
      await ensureSession();
      return z
        .array(
          z.object({
            id: z.string(),
            createdAt: z.string(),
            expiresAt: z.string(),
            audience: z.string(),
          }),
        )
        .parse((await http.get('/auth/sessions')).data);
    },
  });
  return (
    <section className="details-panel">
      <h2>Active sessions</h2>
      {error && <p role="alert">{error}</p>}
      {sessions.isError && <p role="alert">{authError(sessions.error)}</p>}
      <div className="account-list">
        {sessions.data?.map((session) => (
          <div key={session.id}>
            <div>
              <strong>{session.audience.replace('bebin-', '')} session</strong>
              <p>Started {new Date(session.createdAt).toLocaleString()}</p>
            </div>
            <button
              className="button"
              onClick={async () => {
                try {
                  await ensureSession();
                  await command(`/auth/sessions/${session.id}`, undefined, 'delete');
                  await sessions.refetch();
                } catch (e) {
                  setError(authError(e));
                }
              }}
            >
              Revoke session
            </button>
          </div>
        ))}
      </div>
    </section>
  );
}
function RoleManagement() {
  const [invitationRole, setInvitationRole] = useState('Employee');
  const [name, setName] = useState('');
  const [permission, setPermission] = useState('');
  const [scope, setScope] = useState('Company');
  const [email, setEmail] = useState('');
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [busy, setBusy] = useState(false);
  const roles = useQuery({
    queryKey: ['roles'],
    queryFn: async () => {
      await ensureSession();
      return z
        .array(z.object({ id: z.string(), name: z.string() }))
        .parse((await http.get('/roles')).data);
    },
  });
  const catalog = useQuery({
    queryKey: ['permission-catalog'],
    queryFn: async () => {
      await ensureSession();
      return z.array(z.string()).parse((await http.get('/permissions')).data);
    },
  });
  const templates = useQuery({
    queryKey: ['role-templates'],
    queryFn: async () => {
      await ensureSession();
      return z.array(z.string()).parse((await http.get('/role-templates')).data);
    },
  });
  return (
    <section className="details-panel">
      <h2>Company roles & invitations</h2>
      <p className="subtitle">
        Create a custom role with an explicit permission. Grants cannot exceed your own authority.
      </p>
      <form
        onSubmit={async (event) => {
          event.preventDefault();
          setError('');
          setBusy(true);
          try {
            await ensureSession();
            await http.post(
              '/roles',
              { name, permissions: [{ permission, scope }] },
              {
                headers: {
                  'Idempotency-Key': crypto.randomUUID(),
                  'X-CSRF-TOKEN': (await http.get('/auth/csrf')).data.token,
                },
              },
            );
            setName('');
            await roles.refetch();
            setMessage('Role created.');
          } catch (e) {
            setError(authError(e));
          } finally {
            setBusy(false);
          }
        }}
      >
        <label>
          Role name
          <input
            required
            maxLength={80}
            value={name}
            onChange={(event) => setName(event.target.value)}
          />
        </label>
        <label>
          Permission
          <select
            required
            value={permission}
            onChange={(event) => setPermission(event.target.value)}
          >
            <option value="">Choose a permission</option>
            {catalog.data?.map((code) => (
              <option key={code}>{code}</option>
            ))}
          </select>
        </label>
        <label>
          Scope
          <select value={scope} onChange={(event) => setScope(event.target.value)}>
            <option>Company</option>
            <option>Self</option>
          </select>
        </label>
        <button className="button" disabled={busy}>
          Create role
        </button>
      </form>
      {roles.isError && <p role="alert">{authError(roles.error)}</p>}
      {catalog.isError && <p role="alert">{authError(catalog.error)}</p>}
      <div className="account-list" role="list" aria-label="Custom roles">
        {roles.data?.map((role) => (
          <div key={role.id} role="listitem">{role.name}</div>
        ))}
      </div>
      <form
        onSubmit={async (event) => {
          event.preventDefault();
          setError('');
          setBusy(true);
          try {
            await ensureSession();
            await command('/auth/invitations', { email, roleCode: invitationRole });
            setEmail('');
            setMessage('Invitation queued for email delivery.');
          } catch (e) {
            setError(authError(e));
          } finally {
            setBusy(false);
          }
        }}
      >
        <label>
          Invite an employee by email
          <input
            required
            type="email"
            value={email}
            onChange={(event) => setEmail(event.target.value)}
          />
        </label>
        <label htmlFor="invitation-role">Company role template</label>
        <select
          id="invitation-role"
          value={invitationRole}
          onChange={(event) => setInvitationRole(event.target.value)}
        >
          {templates.data?.map((role) => (
            <option key={role}>{role}</option>
          ))}
        </select>
        <button className="button" disabled={busy || templates.isPending || templates.isError}>
          Send employee invitation
        </button>
      </form>
      {templates.isError && <p role="alert">{authError(templates.error)}</p>}
      <RoleAssignments roles={roles.data ?? []} />
      {message && <p role="status">{message}</p>}
      {error && (
        <p role="alert" className="form-error">
          {error}
        </p>
      )}
    </section>
  );
}
