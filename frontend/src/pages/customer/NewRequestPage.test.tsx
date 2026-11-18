import { fireEvent, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import i18n from '@/i18n';
import { renderWithProviders } from '@/test/utils';
import { NewRequestPage, newRequestSchema } from './NewRequestPage';

const mocks = vi.hoisted(() => ({ services: vi.fn(), governorates: vi.fn(), pricing: vi.fn(), areas: vi.fn(), quote: vi.fn(), create: vi.fn() }));
vi.mock('@/api/endpoints', () => ({
  catalogApi: { services: mocks.services, governorates: mocks.governorates, pricing: mocks.pricing, areas: mocks.areas, quote: mocks.quote },
  requestsApi: { create: mocks.create },
}));
// Leaflet needs a real DOM layout; the picker is not under test here.
vi.mock('@/components/map/MapPicker', () => ({ MapPicker: () => <div data-testid="map-picker" /> }));

const catalog = [
  {
    category: { id: 1, slug: 'plumbing', nameAr: 'سباكة', nameEn: 'Plumbing', sortOrder: 1, isActive: true, servicesCount: 2 },
    services: [
      { id: 10, categoryId: 1, nameAr: 'إصلاح تسريب', nameEn: 'Water leak repair', pricingUnit: 'FIXED', basePrice: 250, currency: 'EGP', isActive: true },
      { id: 11, categoryId: 1, nameAr: 'تركيب مواسير', nameEn: 'Water pipe installation', pricingUnit: 'METER', basePrice: 120, currency: 'EGP', isActive: true },
    ],
  },
];

describe('newRequestSchema', () => {
  const valid = { categoryId: 1, serviceId: 10, description: 'Kitchen sink has been leaking under the cabinet since yesterday.', quantity: 1, isUrgent: false, governorateId: 2, areaId: 3, address: '12 Example Street, apartment 4', preferredDate: '2026-12-01T10:00' };

  it('accepts a complete request', () => {
    expect(newRequestSchema.safeParse(valid).success).toBe(true);
  });

  it('returns stable validation codes', () => {
    const result = newRequestSchema.safeParse({ ...valid, description: 'too short', quantity: 0, address: 'short', serviceId: 0 });
    expect(result.success).toBe(false);
    const codes = Object.fromEntries((result.success ? [] : result.error.issues).map((i) => [i.path.join('.'), i.message]));
    expect(codes.description).toBe('DESCRIPTION_TOO_SHORT');
    expect(codes.quantity).toBe('QUANTITY_INVALID');
    expect(codes.address).toBe('ADDRESS_TOO_SHORT');
    expect(codes.serviceId).toBe('REQUIRED');
  });
});

describe('NewRequestPage', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en');
    mocks.services.mockResolvedValue(catalog);
    mocks.governorates.mockResolvedValue([{ id: 2, code: 'QLY', nameAr: 'القليوبية', nameEn: 'Qalyubia' }]);
    mocks.areas.mockResolvedValue([{ id: 3, governorateId: 2, nameAr: 'الخصوص', nameEn: 'Al Khusus' }]);
    mocks.pricing.mockResolvedValue({ urgentSurchargeRate: 0.1, commissionRate: 0.1, maxQuantity: 1000, currency: 'EGP' });
    mocks.quote.mockImplementation(async (_id: number, quantity: number, urgent: boolean) => {
      const base = _id === 10 ? 250 : 120 * quantity;
      const fee = urgent ? base * 0.1 : 0;
      return { unitPrice: _id === 10 ? 250 : 120, pricingUnit: _id === 10 ? 'FIXED' : 'METER', quantity, baseAmount: base, isUrgent: urgent, urgentRate: 0.1, urgentFee: fee, totalAmount: base + fee, commissionRate: 0.1, commissionAmount: (base + fee) * 0.1, technicianPayout: (base + fee) * 0.9, currency: 'EGP' };
    });
    mocks.create.mockReset();
  });

  it('blocks the first step until the service details are valid and shows a live quote', async () => {
    renderWithProviders(<NewRequestPage />, { route: '/customer/requests/new' });
    await screen.findByLabelText(/category/i);
    fireEvent.mouseDown(screen.getAllByRole('combobox')[0]);
    fireEvent.click(await screen.findByRole('option', { name: 'Plumbing' }));
    fireEvent.mouseDown(screen.getAllByRole('combobox')[1]);
    fireEvent.click(await screen.findByRole('option', { name: /Water leak repair/ }));
    fireEvent.input(screen.getByLabelText(/problem description/i), { target: { value: 'short' } });

    fireEvent.click(screen.getByRole('button', { name: /^next$/i }));
    expect(await screen.findByText('Describe the problem in at least 20 characters')).toBeInTheDocument();
    // Still on the first step: the location fields are not rendered yet.
    expect(screen.queryByLabelText(/governorate/i)).not.toBeInTheDocument();

    await waitFor(() => expect(mocks.quote).toHaveBeenCalledWith(10, 1, false));
    // Unit price, base and total all show 250.00 for a fixed-price service with no surcharge.
    await waitFor(() => expect(screen.getAllByText(/250\.00/).length).toBeGreaterThanOrEqual(2));
    expect(screen.queryByText(/275\.00/)).not.toBeInTheDocument();

    fireEvent.click(screen.getByLabelText(/urgent/i));
    await waitFor(() => expect(mocks.quote).toHaveBeenCalledWith(10, 1, true));
    expect(await screen.findByText(/275\.00/)).toBeInTheDocument();
    expect(screen.getByText(/25\.00/)).toBeInTheDocument();

    fireEvent.input(screen.getByLabelText(/problem description/i), { target: { value: 'Kitchen sink has been leaking under the cabinet since yesterday.' } });
    fireEvent.click(screen.getByRole('button', { name: /^next$/i }));
    expect(await screen.findByLabelText(/governorate/i)).toBeInTheDocument();
  });

  it('hides the quantity field for fixed-price services and shows it for per-meter services', async () => {
    renderWithProviders(<NewRequestPage />, { route: '/customer/requests/new' });
    await screen.findByLabelText(/category/i);
    fireEvent.mouseDown(screen.getAllByRole('combobox')[0]);
    fireEvent.click(await screen.findByRole('option', { name: 'Plumbing' }));
    fireEvent.mouseDown(screen.getAllByRole('combobox')[1]);
    fireEvent.click(await screen.findByRole('option', { name: /Water leak repair/ }));
    expect(screen.queryByLabelText(/quantity/i)).not.toBeInTheDocument();
    fireEvent.mouseDown(screen.getAllByRole('combobox')[1]);
    fireEvent.click(await screen.findByRole('option', { name: /Water pipe installation/ }));
    expect(await screen.findByLabelText(/quantity/i)).toBeInTheDocument();
  });
});
