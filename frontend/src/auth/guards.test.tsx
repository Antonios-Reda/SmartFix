import { screen } from '@testing-library/react';
import { Route, Routes, useLocation } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiError } from '@/api/errors';
import { renderWithProviders } from '@/test/utils';
import { RequireRole, RedirectIfAuthenticated } from './guards';

const mocks = vi.hoisted(() => ({ me: vi.fn(), ensureCsrfToken: vi.fn().mockResolvedValue('token') }));
vi.mock('@/api/endpoints', () => ({ authApi: { me: mocks.me, login: vi.fn(), logout: vi.fn(), registerCustomer: vi.fn(), registerTechnician: vi.fn() } }));
vi.mock('@/api/client', async (importOriginal) => {
  const original = await importOriginal<typeof import('@/api/client')>();
  return { ...original, ensureCsrfToken: mocks.ensureCsrfToken };
});

function LoginStub() {
  const location = useLocation();
  return <div>login page {location.search}</div>;
}

function App() {
  return (
    <Routes>
      <Route path="/login" element={<LoginStub />} />
      <Route element={<RedirectIfAuthenticated />}>
        <Route path="/register" element={<div>register page</div>} />
      </Route>
      <Route path="/customer" element={<RequireRole role="Customer" />}>
        <Route index element={<div>customer home</div>} />
        <Route path="bookings/:id" element={<div>customer booking</div>} />
      </Route>
      <Route path="/technician" element={<RequireRole role="Technician" />}>
        <Route index element={<div>technician home</div>} />
      </Route>
      <Route path="/admin" element={<RequireRole role="Admin" />}>
        <Route index element={<div>admin home</div>} />
      </Route>
    </Routes>
  );
}

describe('route guards', () => {
  beforeEach(() => {
    mocks.me.mockReset();
  });

  it('redirects anonymous users to login with the role and return url', async () => {
    mocks.me.mockRejectedValue(new ApiError(401, 'UNAUTHORIZED', 'Unauthorized'));
    renderWithProviders(<App />, { route: '/customer/bookings/42', withAuth: true });
    expect(await screen.findByText(/login page/)).toHaveTextContent('login page ?role=Customer&returnUrl=%2Fcustomer%2Fbookings%2F42');
  });

  it('renders the portal for the matching role', async () => {
    mocks.me.mockResolvedValue({ id: 7, role: 'Technician', email: 't@x.test', fullName: 'Tech', preferredLanguage: 'en' });
    renderWithProviders(<App />, { route: '/technician', withAuth: true });
    expect(await screen.findByText('technician home')).toBeInTheDocument();
  });

  it('sends users of another role to their own portal', async () => {
    mocks.me.mockResolvedValue({ id: 3, role: 'Customer', email: 'c@x.test', fullName: 'Cust', preferredLanguage: 'en' });
    renderWithProviders(<App />, { route: '/admin', withAuth: true });
    expect(await screen.findByText('customer home')).toBeInTheDocument();
  });

  it('keeps signed-in users away from public auth pages', async () => {
    mocks.me.mockResolvedValue({ id: 9, role: 'Admin', email: 'a@x.test', fullName: 'Admin', preferredLanguage: 'en' });
    renderWithProviders(<App />, { route: '/register', withAuth: true });
    expect(await screen.findByText('admin home')).toBeInTheDocument();
  });
});
