import axios from 'axios';
import { z } from 'zod';
import { http } from '../http/client';

const issueSchema = z.object({
  accessToken: z.string(),
  expiresAt: z.string(),
  audience: z.string(),
  companyId: z.string().nullable(),
});
export const accountSchema = z.object({
  id: z.string(),
  email: z.string(),
  companyId: z.string().nullable(),
  audience: z.string(),
  permissions: z.record(z.string(), z.array(z.string())),
});
export type Account = z.infer<typeof accountSchema>;
let accessToken: string | null = null;
let expiresAt = 0;
let refreshing: Promise<boolean> | null = null;
const changes =
  typeof BroadcastChannel !== 'undefined' ? new BroadcastChannel('bebin-session') : null;
const listeners = new Set<() => void>();
changes?.addEventListener('message', () => {
  clearSession(false);
  listeners.forEach((listener) => listener());
});
export function onSessionChange(listener: () => void) {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}
export function clearSession(broadcast = true) {
  accessToken = null;
  expiresAt = 0;
  if (broadcast) changes?.postMessage('changed');
}
function acceptIssue(data: unknown) {
  const issue = issueSchema.parse(data);
  accessToken = issue.accessToken;
  expiresAt = Date.parse(issue.expiresAt);
}
http.interceptors.request.use((config) => {
  if (accessToken) config.headers.Authorization = `Bearer ${accessToken}`;
  return config;
});

async function csrf() {
  return z.object({ token: z.string() }).parse((await http.get('/auth/csrf')).data).token;
}
export async function command<T = unknown>(
  route: string,
  data?: unknown,
  method: 'post' | 'delete' = 'post',
): Promise<T> {
  const response = await http.request<T>({
    url: route,
    method,
    data,
    headers: { 'X-CSRF-TOKEN': await csrf() },
  });
  return response.data;
}
export function refreshSession(): Promise<boolean> {
  if (refreshing) return refreshing;
  const rotate = async () => {
    try {
      acceptIssue(await command('/auth/refresh'));
      return true;
    } catch {
      clearSession(false);
      return false;
    }
  };
  refreshing = (
    navigator.locks ? navigator.locks.request('bebin-refresh', rotate) : rotate()
  ).finally(() => {
    refreshing = null;
  });
  return refreshing;
}
export async function ensureSession() {
  if (Date.now() > expiresAt - 30000 && !(await refreshSession()))
    throw new Error('Your session has ended. Sign in again.');
}
export async function signIn(data: unknown) {
  clearSession(false);
  acceptIssue(await command('/auth/login', data));
  changes?.postMessage('changed');
}
export async function selectCompany(membershipId: string) {
  await ensureSession();
  acceptIssue(await command('/auth/select-company', { membershipId }));
  changes?.postMessage('changed');
}
export async function signOut() {
  try {
    await command('/auth/logout');
  } finally {
    clearSession();
  }
}
export async function loadAccount(): Promise<Account> {
  return accountSchema.parse((await http.get('/auth/me')).data);
}
export function authError(error: unknown) {
  if (axios.isAxiosError(error)) {
    const details = error.response?.data;
    if (details && typeof details.title === 'string') return details.title;
    if (!error.response) return 'The server could not be reached. Please try again.';
  }
  return error instanceof Error ? error.message : 'The request could not be completed.';
}
