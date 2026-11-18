import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { ScheduleInfoDto } from '@/api/types';
import i18n from '@/i18n';
import { renderWithProviders } from '@/test/utils';
import { cairoLocalToUtc, cairoOffsetMinutes, utcToCairoDateTime } from '@/i18n/cairo';
import { AppointmentPicker } from './AppointmentPicker';

const mocks = vi.hoisted(() => ({ schedule: vi.fn() }));
vi.mock('@/api/endpoints', () => ({ catalogApi: { schedule: mocks.schedule } }));

function schedule(overrides: Partial<ScheduleInfoDto> = {}): ScheduleInfoDto {
  return { timeZone: 'Africa/Cairo', nowLocal: '2026-11-20T10:07:00', nowUtc: '2026-11-20T08:07:00Z', slotMinutes: 15, dayStart: '08:00', dayEnd: '23:00', horizonDays: 90, nextAvailableSlot: '2026-11-20T10:15:00', ...overrides };
}

describe('Cairo time helpers', () => {
  it('converts Cairo wall-clock to UTC and back (standard time offset +2 in November)', () => {
    const instant = cairoLocalToUtc('2026-11-20', '10:15');
    expect(instant?.toISOString()).toBe('2026-11-20T08:15:00.000Z');
    expect(cairoOffsetMinutes(instant!)).toBe(120);
    expect(utcToCairoDateTime('2026-11-20T08:15:00.000Z')).toEqual({ date: '2026-11-20', time: '10:15' });
  });
});

describe('AppointmentPicker', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en');
    mocks.schedule.mockReset();
  });

  it('uses the SERVER Cairo time: disables past dates and hides slots that already passed today', async () => {
    mocks.schedule.mockResolvedValue(schedule());
    const onChange = vi.fn();
    renderWithProviders(<AppointmentPicker value="" onChange={onChange} />);
    const date = (await screen.findByTestId('appointment-date')) as HTMLInputElement;
    await waitFor(() => expect(date.min).toBe('2026-11-20'));
    expect(date.max).toBe('2027-02-18');
    fireEvent.change(date, { target: { value: '2026-11-20' } });
    fireEvent.mouseDown(screen.getAllByRole('combobox')[0]);
    const listbox = await screen.findByRole('listbox');
    const options = within(listbox).getAllByRole('option').map((o) => o.textContent);
    expect(options[0]).toBe('10:15'); // 10:00 already passed at 10:07 Cairo time
    expect(options).not.toContain('09:45');
    expect(options[options.length - 1]).toBe('22:45'); // last 15-minute slot before 23:00
    fireEvent.click(within(listbox).getByText('10:30'));
    await waitFor(() => expect(onChange).toHaveBeenLastCalledWith('2026-11-20T08:30:00.000Z'));
    expect(screen.getByText(/Appointments are available from 08:00 to 23:00/)).toBeInTheDocument();
  });

  it('offers the full day for a future date and clamps dates before today', async () => {
    mocks.schedule.mockResolvedValue(schedule());
    const onChange = vi.fn();
    renderWithProviders(<AppointmentPicker value="" onChange={onChange} />);
    const date = (await screen.findByTestId('appointment-date')) as HTMLInputElement;
    await waitFor(() => expect(date.min).toBe('2026-11-20'));
    fireEvent.change(date, { target: { value: '2026-11-21' } });
    fireEvent.mouseDown(screen.getAllByRole('combobox')[0]);
    const listbox = await screen.findByRole('listbox');
    const options = within(listbox).getAllByRole('option');
    expect(options[0]).toHaveTextContent('08:00');
    expect(options).toHaveLength(60); // 15 h × 4 slots
    fireEvent.click(options[0]);
    await waitFor(() => expect(onChange).toHaveBeenLastCalledWith('2026-11-21T06:00:00.000Z'));
  });

  it('shows the no-slots message when the service day is over', async () => {
    mocks.schedule.mockResolvedValue(schedule({ nowLocal: '2026-11-20T22:50:00', nextAvailableSlot: '2026-11-21T08:00:00' }));
    renderWithProviders(<AppointmentPicker value="" onChange={() => undefined} />);
    const date = (await screen.findByTestId('appointment-date')) as HTMLInputElement;
    await waitFor(() => expect(date.min).toBe('2026-11-20'));
    fireEvent.change(date, { target: { value: '2026-11-20' } });
    expect(await screen.findByText(/No more slots available today/)).toBeInTheDocument();
    expect(screen.getByText(/Next available slot: 2026-11-21 08:00/)).toBeInTheDocument();
  });
});
