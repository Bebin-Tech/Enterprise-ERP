import { describe, expect, it } from 'vitest';
import { systemStatusSchema } from './system-status';

describe('service contract validation', () => {
  it('rejects an invented database status and invalid server timestamp', () => {
    expect(
      systemStatusSchema.safeParse({
        product: 'BEBIN ENTERPRISE',
        version: '1',
        databaseStatus: 'probably fine',
        checkedAt: 'yesterday',
      }).success,
    ).toBe(false);
  });
});
