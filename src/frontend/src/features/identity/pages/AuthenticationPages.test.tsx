import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { AuthContext } from '../../../lib/auth/auth-context';
import { RegisterCompanyPage } from './AuthenticationPages';
import { http } from '../../../lib/http/client';

describe('company registration validation', () => {
  it('prevents weak passwords and invalid company identifiers from reaching the API', async () => {
    const post = vi.spyOn(http, 'request');
    render(
      <MemoryRouter>
        <AuthContext.Provider
          value={{ account: null, loading: false, reload: vi.fn(), logout: vi.fn() }}
        >
          <RegisterCompanyPage />
        </AuthContext.Provider>
      </MemoryRouter>,
    );
    await userEvent.type(
      screen.getByLabelText('Company name', { exact: true }),
      'Validation Company',
    );
    await userEvent.type(screen.getByLabelText('Company identifier'), 'INVALID ID');
    await userEvent.type(screen.getByLabelText('Administrator email'), 'owner@fixture.example');
    await userEvent.type(screen.getByLabelText('Password', { exact: true }), 'short');
    await userEvent.type(screen.getByLabelText('Functional currency'), 'INR');
    await userEvent.click(screen.getByRole('button', { name: 'Create company account' }));
    expect(await screen.findByText('Use at least 12 characters.')).toBeInTheDocument();
    expect(screen.getByText('Use 3–63 lowercase letters, numbers or hyphens.')).toBeInTheDocument();
    expect(post).not.toHaveBeenCalled();
  });
});
