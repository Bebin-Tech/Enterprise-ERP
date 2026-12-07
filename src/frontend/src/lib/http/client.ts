import axios from 'axios';

// Same-origin gateway in production; Vite proxies these paths during development.
export const http = axios.create({
  baseURL: '/api/v1',
  timeout: 10000,
  headers: { Accept: 'application/json' },
});

export function describeApiError(error: unknown): string {
  if (axios.isAxiosError(error)) {
    if (!error.response)
      return 'The server could not be reached. Check your connection and try again.';
    if (error.response.status === 429) return 'Too many requests. Wait a minute and try again.';
  }
  return 'The service status could not be loaded. Please try again.';
}
