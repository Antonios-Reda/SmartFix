import { fireEvent, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { PlatformSettingsDto } from '@/api/types';
import i18n from '@/i18n';
import { renderWithProviders } from '@/test/utils';
import { AdminSettingsPage } from './AdminSettingsPage';

const mocks = vi.hoisted(() => ({ settings: vi.fn(), updateSettings: vi.fn(), assistantStatus: vi.fn(), assistantProbe: vi.fn() }));
vi.mock('@/api/endpoints', () => ({ adminApi: { settings: mocks.settings, updateSettings: mocks.updateSettings, assistantStatus: mocks.assistantStatus, assistantProbe: mocks.assistantProbe } }));

function settings(overrides: Partial<PlatformSettingsDto> = {}): PlatformSettingsDto {
  return {
    commissionRate: 0.1,
    urgentSurchargeRate: 0.1,
    maxActiveBookingsPerTechnician: 3,
    etaAverageSpeedKmh: 30,
    maxQuantity: 1000,
    bankName: null,
    bankAccountName: null,
    bankAccountNumber: null,
    bankIban: null,
    bankInstructions: null,
    instaPayHandle: null,
    instaPayMobile: null,
    instaPayAccountName: null,
    instaPayInstructions: null,
    bankConfigured: false,
    instaPayConfigured: false,
    updatedAt: '2026-11-01T10:00:00Z',
    ...overrides,
  };
}

describe('AdminSettingsPage', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en');
    mocks.settings.mockReset();
    mocks.updateSettings.mockReset();
    mocks.assistantStatus.mockReset();
    mocks.assistantProbe.mockReset();
    mocks.assistantStatus.mockResolvedValue({ configured: false, model: 'gemini-3.5-flash-lite', baseUrlHost: 'generativelanguage.googleapis.com', timeoutSeconds: 25, maxRetries: 3, thinkingLevel: 'minimal', maxOutputTokens: 1024, historyWindow: 12, maxMessagesPerHour: 20, maxInputLength: 1000 });
  });

  it('loads once, shows "Not configured" badges and keeps the admin\'s edits (no reset loop)', async () => {
    mocks.settings.mockResolvedValue(settings());
    renderWithProviders(<AdminSettingsPage />);
    const bankName = (await screen.findByLabelText(/^bank name/i)) as HTMLInputElement;
    expect(screen.getAllByText('Not configured').length).toBeGreaterThanOrEqual(2);
    // Regression: the old page re-ran form.reset() on every render, so typed values were wiped and the save button never enabled.
    fireEvent.input(bankName, { target: { value: 'Banque Misr' } });
    await new Promise((r) => setTimeout(r, 150));
    expect(bankName.value).toBe('Banque Misr');
    expect(mocks.settings).toHaveBeenCalledTimes(1);
    expect(screen.getByRole('button', { name: /save settings/i })).toBeEnabled();
  });

  it('submits the full settings payload once, with percent inputs converted to rates', async () => {
    mocks.settings.mockResolvedValue(settings({ bankName: 'Banque Misr', bankAccountNumber: '123456', bankConfigured: true }));
    mocks.updateSettings.mockImplementation(async (body) => settings({ ...body, bankConfigured: true, instaPayConfigured: Boolean(body.instaPayHandle || body.instaPayMobile) }));
    renderWithProviders(<AdminSettingsPage />);
    const commission = (await screen.findByLabelText(/platform commission/i)) as HTMLInputElement;
    expect(commission.value).toBe('10');
    fireEvent.input(commission, { target: { value: '12.5' } });
    fireEvent.input(screen.getByLabelText(/instapay address/i), { target: { value: 'smartfix@instapay' } });
    fireEvent.input(screen.getByLabelText(/account holder/i, { selector: 'input[name="instaPayAccountName"]' }), { target: { value: 'SmartFix LLC' } });
    fireEvent.click(screen.getByRole('button', { name: /save settings/i }));
    await waitFor(() => expect(mocks.updateSettings).toHaveBeenCalledTimes(1));
    const body = mocks.updateSettings.mock.calls[0][0];
    expect(body.commissionRate).toBeCloseTo(0.125, 6);
    expect(body.urgentSurchargeRate).toBeCloseTo(0.1, 6);
    expect(body.bankName).toBe('Banque Misr');
    expect(body.bankAccountNumber).toBe('123456');
    expect(body.instaPayHandle).toBe('smartfix@instapay');
    expect(body.instaPayAccountName).toBe('SmartFix LLC');
    expect(body.bankIban).toBeNull();
    await screen.findByText('Settings saved');
    // after a successful save the form is clean again and reflects the server response
    await waitFor(() => expect(screen.getByRole('button', { name: /save settings/i })).toBeDisabled());
    await new Promise((r) => setTimeout(r, 100));
    expect(mocks.updateSettings).toHaveBeenCalledTimes(1);
  });

  it('rejects an out-of-range commission client-side using the same bounds as the backend (0–50%)', async () => {
    mocks.settings.mockResolvedValue(settings());
    renderWithProviders(<AdminSettingsPage />);
    const commission = (await screen.findByLabelText(/platform commission/i)) as HTMLInputElement;
    fireEvent.input(commission, { target: { value: '60' } });
    fireEvent.click(screen.getByRole('button', { name: /save settings/i }));
    await waitFor(() => expect(commission).toHaveAttribute('aria-invalid', 'true'));
    expect(mocks.updateSettings).not.toHaveBeenCalled();
  });
});
