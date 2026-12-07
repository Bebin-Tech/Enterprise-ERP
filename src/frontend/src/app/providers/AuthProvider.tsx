import { useCallback, useEffect, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { AuthContext } from '../../lib/auth/auth-context';
import {
  clearSession,
  loadAccount,
  onSessionChange,
  refreshSession,
  signOut,
} from '../../lib/auth/session';
import type { Account } from '../../lib/auth/session';

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [account, setAccount] = useState<Account | null>(null);
  const [loading, setLoading] = useState(true);
  const queries = useQueryClient();
  const reload = useCallback(async () => {
    queries.clear();
    setAccount(await loadAccount());
  }, [queries]);
  const logout = useCallback(async () => {
    try {
      await signOut();
    } finally {
      queries.clear();
      setAccount(null);
    }
  }, [queries]);
  useEffect(() => {
    let active = true;
    const bootstrap = async () => {
      if (await refreshSession()) {
        try {
          const user = await loadAccount();
          if (active) setAccount(user);
        } catch {
          clearSession(false);
          if (active) setAccount(null);
        }
      }
      if (active) setLoading(false);
    };
    void bootstrap();
    const unsubscribe = onSessionChange(() => {
      queries.clear();
      setAccount(null);
      setLoading(true);
      void bootstrap();
    });
    return () => {
      active = false;
      unsubscribe();
    };
  }, [queries]);
  return (
    <AuthContext.Provider value={{ account, loading, reload, logout }}>
      {children}
    </AuthContext.Provider>
  );
}
