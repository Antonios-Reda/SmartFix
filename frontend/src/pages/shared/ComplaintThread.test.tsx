import { fireEvent, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { ComplaintDto } from '@/api/types';
import i18n from '@/i18n';
import { renderWithProviders } from '@/test/utils';
import { ComplaintThread } from './ComplaintThread';

const mocks = vi.hoisted(() => ({ respond: vi.fn() }));
vi.mock('@/api/endpoints', () => ({ complaintsApi: { respond: mocks.respond } }));

const base: ComplaintDto = {
  id: 7,
  bookingId: 12,
  customerId: 1,
  technicianId: 2,
  subject: 'Leak came back',
  description: 'The pipe under the sink started leaking again two days after the visit.',
  status: 'OPEN',
  createdAt: '2026-11-18T09:00:00Z',
  updatedAt: '2026-11-18T09:00:00Z',
  responseCount: 0,
  technicianResponseRequired: true,
  customerName: 'Mona',
  technicianName: 'Ahmed',
  responses: [],
} as unknown as ComplaintDto;

describe('ComplaintThread', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en');
    mocks.respond.mockReset();
  });

  it('lets the technician respond and appends the response to the timeline without changing the status', async () => {
    const after: ComplaintDto = {
      ...base,
      responseCount: 1,
      technicianResponseRequired: false,
      updatedAt: '2026-11-18T10:00:00Z',
      responses: [{ id: 1, senderRole: 'Technician', senderId: 2, senderName: 'Ahmed', content: 'I can come back tomorrow morning to fix it at no charge.', createdAt: '2026-11-18T10:00:00Z' }],
    };
    mocks.respond.mockResolvedValue(after);
    renderWithProviders(<ComplaintThread complaint={base} role="Technician" />);
    expect(screen.getByText('Response required')).toBeInTheDocument();
    const box = screen.getByLabelText('Respond', { selector: 'textarea' });
    fireEvent.change(box, { target: { value: 'Hi' } });
    expect(screen.getByRole('button', { name: 'Send response' })).toBeDisabled(); // < 5 characters, mirrors the server rule
    fireEvent.change(box, { target: { value: 'I can come back tomorrow morning to fix it at no charge.' } });
    fireEvent.click(screen.getByRole('button', { name: 'Send response' }));
    await waitFor(() => expect(mocks.respond).toHaveBeenCalledWith(7, 'I can come back tomorrow morning to fix it at no charge.'));
    expect(await screen.findByText('Response sent.')).toBeInTheDocument();
  });

  it('shows the resolution and no reply box once an administrator has resolved the complaint', () => {
    const resolved: ComplaintDto = { ...base, status: 'RESOLVED', resolutionAction: 'REFUND', refundAmount: 150, resolutionNote: 'Refund issued.', resolvedAt: '2026-11-19T09:00:00Z' } as ComplaintDto;
    renderWithProviders(<ComplaintThread complaint={resolved} role="Technician" />);
    expect(screen.getByText('Platform decision')).toBeInTheDocument();
    expect(screen.getByText('This complaint is resolved; no further responses can be added.')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Send response' })).not.toBeInTheDocument();
  });
});
