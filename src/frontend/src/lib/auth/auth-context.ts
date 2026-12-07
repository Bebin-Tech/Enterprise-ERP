import { createContext, useContext } from 'react';
import type { Account } from './session';
export interface AuthContextValue {
  account: Account | null;
  loading: boolean;
  reload: () => Promise<void>;
  logout: () => Promise<void>;
}
export const AuthContext = createContext<AuthContextValue | null>(null);
export function useAuth() {
  const context = useContext(AuthContext);
  if (!context) throw new Error('AuthProvider is required');
  return context;
}
