import { z } from 'zod';
import { http } from '../../../lib/http/client';

export const systemStatusSchema = z.object({
  product: z.string().min(1),
  version: z.string().min(1),
  databaseStatus: z.enum(['ready', 'unavailable']),
  checkedAt: z.iso.datetime({ offset: true }),
});
export type SystemStatus = z.infer<typeof systemStatusSchema>;

export async function getSystemStatus(signal?: AbortSignal): Promise<SystemStatus> {
  const response = await http.get('/system/status', {
    signal,
    validateStatus: (status) => status === 200 || status === 503,
  });
  return systemStatusSchema.parse(response.data);
}
