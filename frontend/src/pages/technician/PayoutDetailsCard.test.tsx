import { fireEvent, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { TechnicianPayoutDetailsDto } from '@/api/types';
import i18n from '@/i18n';
import { renderWithProviders } from '@/test/utils';
import { PayoutDetailsCard, isValidAccountNumber, isValidIban, isValidInstaPayIdentifier } from './PayoutDetailsCard';

const mocks = vi.hoisted(() => ({ payoutDetails: vi.fn(), updatePayoutDetails: vi.fn() }));
vi.mock('@/api/endpoints', () => ({ techniciansApi: { payoutDetails: mocks.payoutDetails, updatePayoutDetails: mocks.updatePayoutDetails } }));

const unconfigured: TechnicianPayoutDetailsDto = { configured: false, decryptionFailed: false };
const configured: TechnicianPayoutDetailsDto = {
  configured: true,
  decryptionFailed: false,
  preferredMethod: 'INSTAPAY',
  instaPay: { identifier: 'ahmed.ali@instapay', mobile: '01012345678', holderName: 'Ahmed Ali', identifierMasked: 'a•••@instapay', mobileMasked: '•••• 5678' },
  bank: null,
  updatedAt: '2026-11-18T10:00:00Z',
};

describe('payout destination rules (mirror of the backend)', () => {
  it('validates Egyptian IBANs with the ISO mod-97 check', () => {
    expect(isValidIban('EG380019000500000000263180002')).toBe(true);
    expect(isValidIban('EG38 0019 0005 0000 0000 2631 8000 2')).toBe(true);
    expect(isValidIban('EG380019000500000000263180003')).toBe(false); // bad check digits
    expect(isValidIban('EG38001900050000000026318')).toBe(false); // wrong length for EG
    expect(isValidIban('not-an-iban')).toBe(false);
  });
  it('accepts InstaPay addresses and Egyptian mobiles, rejects garbage', () => {
    expect(isValidInstaPayIdentifier('ahmed.ali@instapay')).toBe(true);
    expect(isValidInstaPayIdentifier('01012345678')).toBe(true);
    expect(isValidInstaPayIdentifier('@instapay')).toBe(false);
    expect(isValidInstaPayIdentifier('ahmed')).toBe(false);
  });
  it('accepts 6–34 digit account numbers only', () => {
    expect(isValidAccountNumber('1234567890123')).toBe(true);
    expect(isValidAccountNumber('12345')).toBe(false);
    expect(isValidAccountNumber('12AB567890')).toBe(false);
  });
});

describe('PayoutDetailsCard', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en');
    mocks.payoutDetails.mockReset();
    mocks.updatePayoutDetails.mockReset();
  });

  it('shows the "not configured" warning and blocks an incomplete InstaPay group before calling the API', async () => {
    mocks.payoutDetails.mockResolvedValue(unconfigured);
    renderWithProviders(<PayoutDetailsCard />);
    expect(await screen.findByText('Payout account not configured')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Add payout account' }));
    fireEvent.change(await screen.findByLabelText(/InstaPay address or mobile number/i), { target: { value: 'ahmed.ali@instapay' } });
    fireEvent.click(screen.getByRole('button', { name: 'Save payout account' }));
    expect(await screen.findAllByText('This field is required')).not.toHaveLength(0); // holder name missing
    expect(mocks.updatePayoutDetails).not.toHaveBeenCalled();
  });

  it('saves a complete InstaPay account (first-time setup saves without the confirmation dialog)', async () => {
    mocks.payoutDetails.mockResolvedValue(unconfigured);
    mocks.updatePayoutDetails.mockResolvedValue(configured);
    renderWithProviders(<PayoutDetailsCard />);
    fireEvent.click(await screen.findByRole('button', { name: 'Add payout account' }));
    fireEvent.change(await screen.findByLabelText(/InstaPay address or mobile number/i), { target: { value: 'ahmed.ali@instapay' } });
    fireEvent.change(screen.getByLabelText(/Mobile number linked to InstaPay/i), { target: { value: '01012345678' } });
    fireEvent.change(screen.getByLabelText(/^Account holder name/i), { target: { value: 'Ahmed Ali' } });
    fireEvent.click(screen.getByRole('button', { name: 'Save payout account' }));
    await waitFor(() => expect(mocks.updatePayoutDetails).toHaveBeenCalledTimes(1));
    expect(mocks.updatePayoutDetails.mock.calls[0][0]).toMatchObject({ preferredMethod: 'INSTAPAY', instaPayIdentifier: 'ahmed.ali@instapay', instaPayHolderName: 'Ahmed Ali', bankName: null, bankAccountNumber: null });
    expect(await screen.findByText('ahmed.ali@instapay')).toBeInTheDocument();
    expect(screen.getByText('Preferred')).toBeInTheDocument();
  });

  it('renders the configured summary with the owner’s full values and an edit action', async () => {
    mocks.payoutDetails.mockResolvedValue(configured);
    renderWithProviders(<PayoutDetailsCard />);
    expect(await screen.findByText('ahmed.ali@instapay')).toBeInTheDocument();
    expect(screen.getByText('Ahmed Ali')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Edit' })).toBeInTheDocument();
    expect(screen.queryByText('Payout account not configured')).not.toBeInTheDocument();
  });
});
