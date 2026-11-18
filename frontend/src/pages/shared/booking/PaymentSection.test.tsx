import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { BookingDetailDto, PaymentDto, PaymentInstructionsDto } from '@/api/types';
import i18n from '@/i18n';
import { renderWithProviders } from '@/test/utils';
import { PaymentSection } from './PaymentSection';

const mocks = vi.hoisted(() => ({ submitProof: vi.fn(), confirmCashReceived: vi.fn(), selectPaymentMethod: vi.fn() }));
vi.mock('@/api/endpoints', () => ({
  paymentsApi: { submitProof: mocks.submitProof },
  bookingsApi: { selectPaymentMethod: mocks.selectPaymentMethod, confirmCashReceived: mocks.confirmCashReceived },
}));

const bankInstructions: PaymentInstructionsDto = {
  method: 'BANK_TRANSFER',
  requiresProofUpload: true,
  isConfigured: true,
  bankName: 'Banque Misr',
  bankAccountName: 'SmartFix',
  bankAccountNumber: '123456',
  bankIban: 'EG00',
};
const cashInstructions: PaymentInstructionsDto = { method: 'CASH', requiresProofUpload: false, isConfigured: true };

function payment(overrides: Partial<PaymentDto> = {}): PaymentDto {
  return {
    id: 11,
    bookingId: 5,
    method: 'BANK_TRANSFER',
    status: 'PENDING_PAYMENT',
    amount: 1000,
    currency: 'EGP',
    proofs: [],
    instructions: bankInstructions,
    breakdown: { serviceTotal: 1000, commissionRate: 0.1, commissionAmount: 100, technicianNet: 900, currency: 'EGP' },
    createdAt: new Date().toISOString(),
    ...overrides,
  };
}

function booking(status: BookingDetailDto['status'], p: PaymentDto, extra: Partial<BookingDetailDto> = {}): BookingDetailDto {
  return {
    id: 5,
    status,
    serviceRequestId: 1,
    customer: { id: 1 },
    technician: { id: 2 },
    quote: { unitPrice: 1000, pricingUnit: 'FIXED', quantity: 1, baseAmount: 1000, isUrgent: false, urgentRate: 0.1, urgentFee: 0, totalAmount: 1000, commissionRate: 0.1, commissionAmount: 100, technicianPayout: 900, currency: 'EGP' },
    preferredDate: new Date().toISOString(),
    trackingActive: false,
    payment: p,
    hasOpenComplaint: false,
    canClose: false,
    canConfirmCashReceived: false,
    nextStepBlockedCode: null,
    createdAt: new Date().toISOString(),
    ...extra,
  } as BookingDetailDto;
}

describe('PaymentSection', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en');
    mocks.submitProof.mockReset();
    mocks.confirmCashReceived.mockReset();
    mocks.selectPaymentMethod.mockReset();
  });

  it('shows the server-side breakdown (1000 → 100 commission / 900 net) without recomputing anything', () => {
    renderWithProviders(<PaymentSection booking={booking('ACCEPTED', payment())} role="Customer" onChanged={() => undefined} />);
    const breakdown = within(screen.getByTestId('payment-breakdown'));
    expect(breakdown.getByText(/Platform commission \(10%\)/)).toBeInTheDocument();
    expect(breakdown.getByText(/100(\.00)?/)).toBeInTheDocument();
    expect(breakdown.getByText(/900(\.00)?/)).toBeInTheDocument();
  });

  it('shows transfer instructions and submits the proof with a required reference', async () => {
    mocks.submitProof.mockResolvedValue(payment({ status: 'AWAITING_VERIFICATION' }));
    renderWithProviders(<PaymentSection booking={booking('ACCEPTED', payment())} role="Customer" onChanged={() => undefined} />);
    expect(screen.getByText('Banque Misr')).toBeInTheDocument();
    const submit = screen.getByRole('button', { name: /submit proof/i });
    expect(submit).toBeDisabled();
    const file = new File(['receipt'], 'receipt.png', { type: 'image/png' });
    fireEvent.change(screen.getByTestId('file-input'), { target: { files: [file] } });
    expect(submit).toBeDisabled(); // reference is mandatory
    fireEvent.input(screen.getByLabelText(/transfer reference/i), { target: { value: 'TRX-001' } });
    expect(submit).toBeEnabled();
    fireEvent.click(submit);
    await waitFor(() => expect(mocks.submitProof).toHaveBeenCalledTimes(1));
    const [paymentId, sentFile, note, reference, idempotencyKey] = mocks.submitProof.mock.calls[0];
    expect(paymentId).toBe(11);
    expect(sentFile).toBe(file);
    expect(note).toBeNull();
    expect(reference).toBe('TRX-001');
    expect(typeof idempotencyKey).toBe('string');
    expect(submit).toBeDisabled(); // cooldown prevents double submission
  });

  it('renders an explicit "not configured" state instead of fake account details', () => {
    const notConfigured = payment({ instructions: { method: 'BANK_TRANSFER', requiresProofUpload: true, isConfigured: false } });
    renderWithProviders(<PaymentSection booking={booking('ACCEPTED', notConfigured)} role="Customer" onChanged={() => undefined} />);
    expect(screen.getByText(/is not configured by the platform yet/i)).toBeInTheDocument();
    expect(screen.queryByText('Banque Misr')).not.toBeInTheDocument();
  });

  it('never offers a cash confirmation to the customer', () => {
    const cash = payment({ method: 'CASH', instructions: cashInstructions });
    renderWithProviders(<PaymentSection booking={booking('IN_PROGRESS', cash, { canConfirmCashReceived: true })} role="Customer" onChanged={() => undefined} />);
    expect(screen.queryByRole('button', { name: /confirm cash received/i })).not.toBeInTheDocument();
    expect(screen.getByText(/pay the technician in cash on site/i)).toBeInTheDocument();
  });

  it('lets the technician confirm the cash receipt only when the server allows it, after an explicit confirmation', async () => {
    const cash = payment({ method: 'CASH', instructions: cashInstructions });
    mocks.confirmCashReceived.mockResolvedValue(booking('IN_PROGRESS', { ...cash, status: 'PAID' }));
    const { unmount } = renderWithProviders(<PaymentSection booking={booking('ON_THE_WAY', cash, { canConfirmCashReceived: false })} role="Technician" onChanged={() => undefined} />);
    expect(screen.queryByRole('button', { name: /confirm cash received/i })).not.toBeInTheDocument();
    expect(screen.getByText(/after arriving at the customer/i)).toBeInTheDocument();
    unmount();

    const onChanged = vi.fn();
    renderWithProviders(<PaymentSection booking={booking('IN_PROGRESS', cash, { canConfirmCashReceived: true, nextStepBlockedCode: 'CASH_NOT_CONFIRMED' })} role="Technician" onChanged={onChanged} />);
    expect(screen.getByText(/completion is blocked until you confirm the cash receipt/i)).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: /confirm cash received/i }));
    const dialog = await screen.findByRole('dialog');
    expect(within(dialog).getByText(/cannot be undone/i)).toBeInTheDocument();
    expect(mocks.confirmCashReceived).not.toHaveBeenCalled();
    fireEvent.click(within(dialog).getByRole('button', { name: /yes, i received the cash/i }));
    await waitFor(() => expect(mocks.confirmCashReceived).toHaveBeenCalledTimes(1));
    const [bookingId, idempotencyKey] = mocks.confirmCashReceived.mock.calls[0];
    expect(bookingId).toBe(5);
    expect(typeof idempotencyKey).toBe('string');
    await waitFor(() => expect(onChanged).toHaveBeenCalled());
  });

  it('blocks the technician until the platform verifies an electronic payment and hides customer actions', () => {
    renderWithProviders(<PaymentSection booking={booking('ACCEPTED', payment({ status: 'AWAITING_VERIFICATION' }), { nextStepBlockedCode: 'PAYMENT_NOT_VERIFIED' })} role="Technician" onChanged={() => undefined} />);
    expect(screen.queryByRole('button', { name: /submit proof/i })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /confirm cash received/i })).not.toBeInTheDocument();
    expect(screen.getByText('Awaiting verification')).toBeInTheDocument();
    expect(screen.getByText(/cannot start this job until the platform verifies/i)).toBeInTheDocument();
  });

  it('shows the verification timestamp once the admin verified the transfer', () => {
    renderWithProviders(<PaymentSection booking={booking('ON_THE_WAY', payment({ status: 'PAID', verifiedAt: '2026-11-10T10:00:00Z' }))} role="Customer" onChanged={() => undefined} />);
    expect(screen.getByText(/transfer verified by the platform on/i)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /submit proof/i })).not.toBeInTheDocument();
  });
});
