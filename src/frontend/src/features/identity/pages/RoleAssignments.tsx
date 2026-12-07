import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { z } from 'zod';
import { useAuth } from '../../../lib/auth/auth-context';
import { authError, command, ensureSession, refreshSession } from '../../../lib/auth/session';
import { http } from '../../../lib/http/client';

export function RoleAssignments({ roles }: { roles: { id: string; name: string }[] }) {
  const auth = useAuth();
  const [userId, setUserId] = useState('');
  const [roleId, setRoleId] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const allowed =
    !!auth.account?.permissions['identity.grants.assign']?.includes('Company') &&
    !!auth.account?.permissions['identity.users.read']?.includes('Company');
  const users = useQuery({
    queryKey: ['company', 'users'],
    enabled: allowed,
    queryFn: async () => {
      await ensureSession();
      return z
        .array(
          z.object({
            id: z.string(),
            email: z.string(),
            membershipId: z.string(),
            isActive: z.boolean(),
          }),
        )
        .parse((await http.get('/users')).data);
    },
  });
  const grants = useQuery({
    queryKey: ['company', 'role-grants'],
    enabled: allowed,
    queryFn: async () => {
      await ensureSession();
      return z
        .array(z.object({ id: z.string(), membershipId: z.string(), roleId: z.string() }))
        .parse((await http.get('/role-grants')).data);
    },
  });
  if (!allowed) return null;
  async function changed() {
    if (!(await refreshSession())) throw new Error('Sign in again to use the updated permissions.');
    await auth.reload();
  }
  return (
    <div>
      <h3>Assign custom roles</h3>
      <form
        onSubmit={async (event) => {
          event.preventDefault();
          setError('');
          setBusy(true);
          try {
            await ensureSession();
            await command('/role-grants', { userId, roleId });
            await changed();
          } catch (e) {
            setError(authError(e));
          } finally {
            setBusy(false);
          }
        }}
      >
        <label htmlFor="grant-user">Company user</label>
        <select
          id="grant-user"
          value={userId}
          onChange={(event) => setUserId(event.target.value)}
          required
        >
          <option value="">Choose a user</option>
          {users.data
            ?.filter((user) => user.isActive)
            .map((user) => (
              <option key={user.id} value={user.id}>
                {user.email}
              </option>
            ))}
        </select>
        <label htmlFor="grant-role">Custom role</label>
        <select
          id="grant-role"
          value={roleId}
          onChange={(event) => setRoleId(event.target.value)}
          required
        >
          <option value="">Choose a role</option>
          {roles.map((role) => (
            <option key={role.id} value={role.id}>
              {role.name}
            </option>
          ))}
        </select>
        <button className="button" disabled={busy || users.isPending}>
          Assign role
        </button>
      </form>
      {users.isError && <p role="alert">{authError(users.error)}</p>}
      {grants.isError && <p role="alert">{authError(grants.error)}</p>}
      {error && (
        <p role="alert" className="form-error">
          {error}
        </p>
      )}
      <div className="account-list">
        {grants.data?.map((grant) => (
          <div key={grant.id}>
            <span>
              {users.data?.find((user) => user.membershipId === grant.membershipId)?.email ??
                'Company member'}{' '}
              · {roles.find((role) => role.id === grant.roleId)?.name ?? 'Custom role'}
            </span>
            <button
              className="button"
              disabled={busy}
              onClick={async () => {
                setBusy(true);
                setError('');
                try {
                  await ensureSession();
                  await command(`/role-grants/${grant.id}`, undefined, 'delete');
                  await changed();
                } catch (e) {
                  setError(authError(e));
                } finally {
                  setBusy(false);
                }
              }}
            >
              Revoke role
            </button>
          </div>
        ))}
      </div>
    </div>
  );
}
