import { fireEvent, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiError } from '@/api/errors';
import i18n from '@/i18n';
import { renderWithProviders } from '@/test/utils';
import { LoginPage } from './LoginPage';

const mocks = vi.hoisted(() => ({
  login: vi.fn(),
  me: vi.fn(),
  ensureCsrfToken: vi.fn().mockResolvedValue('token'),
}));

vi.mock('@/api/endpoints', () => ({
  authApi: { login: mocks.login, me: mocks.me, logout: vi.fn(), registerCustomer: vi.fn(), registerTechnician: vi.fn() },
}));
vi.mock('@/api/client', async (importOriginal) => {
  const original = await importOriginal<typeof import('@/api/client')>();
  return { ...original, ensureCsrfToken: mocks.ensureCsrfToken };
});

describe('LoginPage', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en');
    mocks.me.mockRejectedValue(new ApiError(401, 'UNAUTHORIZED', 'Unauthorized'));
    mocks.login.mockReset();
  });

  it('shows validation errors without calling the API', async () => {
    renderWithProviders(<LoginPage />, { route: '/login', withAuth: true });
    await screen.findByRole('button', { name: /sign in/i });
    fireEvent.input(screen.getByLabelText(/email/i), { target: { value: 'not-an-email' } });
    fireEvent.click(screen.getByRole('button', { name: /sign in/i }));
    expect(await screen.findByText('Enter a valid email address')).toBeInTheDocument();
    expect(await screen.findByText('This field is required')).toBeInTheDocument();
    expect(mocks.login).not.toHaveBeenCalled();
  });

  it('submits credentials with the selected role', async () => {
    mocks.login.mockResolvedValue({ id: 1, role: 'Technician', email: 't@x.test', fullName: 'Tech', preferredLanguage: 'en' });
    renderWithProviders(<LoginPage />, { route: '/login', withAuth: true });
    await screen.findByRole('button', { name: /sign in/i });
    fireEvent.click(screen.getByRole('button', { name: 'Technician' }));
    fireEvent.input(screen.getByLabelText(/email/i), { target: { value: 'tech@smartfix.test' } });
    fireEvent.input(screen.getByLabelText(/^password/i), { target: { value: 'Technician-Pass-12345' } });
    fireEvent.click(screen.getByRole('button', { name: /sign in/i }));
    await waitFor(() => expect(mocks.login).toHaveBeenCalledWith('tech@smartfix.test', 'Technician-Pass-12345', 'Technician'));
  });

  it('shows a generic error message when credentials are rejected', async () => {
    mocks.login.mockRejectedValue(new ApiError(401, 'INVALID_CREDENTIALS', 'Invalid credentials'));
    renderWithProviders(<LoginPage />, { route: '/login', withAuth: true });
    await screen.findByRole('button', { name: /sign in/i });
    fireEvent.input(screen.getByLabelText(/email/i), { target: { value: 'someone@smartfix.test' } });
    fireEvent.input(screen.getByLabelText(/^password/i), { target: { value: 'Wrong-Password-1' } });
    fireEvent.click(screen.getByRole('button', { name: /sign in/i }));
    expect(await screen.findByText('Incorrect email or password.')).toBeInTheDocument();
  });
});
