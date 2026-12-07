import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { SystemStatusPage } from './SystemStatusPage';
import { http } from '../../../lib/http/client';

afterEach(() => vi.restoreAllMocks());
function renderPage() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false, gcTime: 0 } } });
  render(
    <QueryClientProvider client={client}>
      <SystemStatusPage />
    </QueryClientProvider>,
  );
  return client;
}
const response = {
  data: {
    product: 'BEBIN ENTERPRISE',
    version: '1.0.0.0',
    databaseStatus: 'ready',
    checkedAt: '2026-12-07T14:00:00Z',
  },
};

describe('workspace service health', () => {
  it('renders the API result and refreshes it on request', async () => {
    const request = vi.spyOn(http, 'get').mockResolvedValue(response);
    const client = renderPage();
    expect(await screen.findByText('1.0.0.0')).toBeInTheDocument();
    expect(screen.getAllByText('Operational')).toHaveLength(2);
    await userEvent.click(screen.getByRole('button', { name: 'Refresh status' }));
    await waitFor(() => expect(request).toHaveBeenCalledTimes(2));
    client.clear();
  });
  it('distinguishes a responding API from an unavailable database', async () => {
    vi.spyOn(http, 'get').mockResolvedValue({
      data: { ...response.data, databaseStatus: 'unavailable' },
    });
    const client = renderPage();
    expect(await screen.findByText('Needs attention')).toBeInTheDocument();
    expect(screen.getAllByText('Operational')).toHaveLength(1);
    client.clear();
  });
  it('shows an error without fabricating successful health', async () => {
    vi.spyOn(http, 'get').mockRejectedValue(new Error('offline'));
    const client = renderPage();
    expect(await screen.findByRole('alert', {}, { timeout: 5000 })).toHaveTextContent(
      'Unable to check service health',
    );
    expect(screen.queryByText('Operational')).not.toBeInTheDocument();
    client.clear();
  });
});
