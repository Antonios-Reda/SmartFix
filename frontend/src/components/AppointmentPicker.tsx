import { Alert, MenuItem, Stack, TextField, Typography } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { useEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { catalogApi } from '@/api/endpoints';
import { addDaysToDateString, cairoLocalToUtc, minutesToTime, parseLocalString, timeToMinutes, utcToCairoDateTime } from '@/i18n/cairo';

interface Props {
  /** UTC ISO string (or empty). */
  value: string;
  onChange: (isoUtc: string) => void;
  error?: boolean;
  helperText?: string;
  disabled?: boolean;
}

/**
 * Appointment picker driven by the server's scheduling rules (`GET /api/catalog/schedule`): Cairo "now", business hours,
 * slot interval and horizon all come from the API, so the device clock/time zone never decides what is bookable.
 * Past dates are not selectable; for today, slots that already passed (Cairo time) are hidden and recomputed every 30 s.
 */
export function AppointmentPicker({ value, onChange, error, helperText, disabled }: Props) {
  const { t } = useTranslation();
  const schedule = useQuery({ queryKey: ['catalog', 'schedule'], queryFn: catalogApi.schedule, staleTime: 60_000, refetchInterval: 5 * 60_000 });
  const [fetchedAt, setFetchedAt] = useState(() => Date.now());
  const [tick, setTick] = useState(0);
  useEffect(() => {
    if (schedule.dataUpdatedAt) setFetchedAt(schedule.dataUpdatedAt);
  }, [schedule.dataUpdatedAt]);
  useEffect(() => {
    const id = window.setInterval(() => setTick((x) => x + 1), 30_000);
    return () => window.clearInterval(id);
  }, []);

  const info = schedule.data;
  // Server "now" in Cairo wall-clock terms, advanced by the time elapsed since the response (device clock only measures elapsed time).
  const now = useMemo(() => {
    void tick;
    if (!info) return null;
    const base = parseLocalString(info.nowLocal);
    if (!base) return null;
    const elapsedMinutes = Math.max(0, Math.floor((Date.now() - fetchedAt) / 60_000));
    let minutes = base.minutesOfDay + elapsedMinutes;
    let date = base.date;
    while (minutes >= 24 * 60) {
      minutes -= 24 * 60;
      date = addDaysToDateString(date, 1);
    }
    return { date, minutesOfDay: minutes };
  }, [info, fetchedAt, tick]);

  const selected = value ? utcToCairoDateTime(value) : { date: '', time: '' };
  // Date chosen but no time yet: nothing is emitted upstream, so the date lives here until a slot is picked.
  const [pendingDate, setPendingDate] = useState('');
  const dateValue = selected.date || pendingDate;
  const slotMinutes = info?.slotMinutes ?? 15;
  const dayStart = info ? timeToMinutes(info.dayStart) : 8 * 60;
  const dayEnd = info ? timeToMinutes(info.dayEnd) : 23 * 60;
  const minDate = now?.date ?? '';
  const maxDate = now ? addDaysToDateString(now.date, info?.horizonDays ?? 90) : '';

  const slots = useMemo(() => {
    const out: string[] = [];
    for (let m = dayStart; m + slotMinutes <= dayEnd; m += slotMinutes) {
      // Today: hide slots that already started (server now, rounded down to the slot grid is still "past").
      if (now && dateValue === now.date && m <= now.minutesOfDay) continue;
      out.push(minutesToTime(m));
    }
    return out;
  }, [dayStart, dayEnd, slotMinutes, now, dateValue]);

  // If the chosen slot slid into the past while the form was open, clear it so the user has to pick again.
  const onChangeRef = useRef(onChange);
  onChangeRef.current = onChange;
  useEffect(() => {
    if (!value || !now) return;
    if (selected.date < now.date || (selected.date === now.date && timeToMinutes(selected.time) <= now.minutesOfDay)) onChangeRef.current('');
  }, [now, value, selected.date, selected.time]);

  const emit = (date: string, time: string) => {
    if (!date || !time) {
      onChange('');
      return;
    }
    const instant = cairoLocalToUtc(date, time);
    onChange(instant ? instant.toISOString() : '');
  };
  const onDate = (date: string) => {
    if (date && minDate && date < minDate) date = minDate;
    const keepTime = selected.time && (!now || date !== now.date || timeToMinutes(selected.time) > now.minutesOfDay) ? selected.time : '';
    setPendingDate(date);
    emit(date, keepTime);
  };
  const noSlotsToday = Boolean(now && dateValue === now.date && slots.length === 0);
  const nextAvailable = info ? parseLocalString(info.nextAvailableSlot) : null;

  return (
    <Stack spacing={1}>
      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1}>
        <TextField
          label={t('requests.schedule.date')}
          type="date"
          value={dateValue}
          onChange={(e) => onDate(e.target.value)}
          InputLabelProps={{ shrink: true }}
          inputProps={{ min: minDate || undefined, max: maxDate || undefined, 'data-testid': 'appointment-date' }}
          error={error}
          disabled={disabled || schedule.isLoading}
          fullWidth
        />
        <TextField
          select
          label={t('requests.schedule.time')}
          value={slots.includes(selected.time) ? selected.time : ''}
          onChange={(e) => emit(dateValue, e.target.value)}
          disabled={disabled || !dateValue || slots.length === 0}
          error={error}
          fullWidth
          SelectProps={{ MenuProps: { PaperProps: { sx: { maxHeight: 320 } } } }}
          inputProps={{ 'data-testid': 'appointment-time' }}
        >
          {slots.map((s) => (
            <MenuItem key={s} value={s}>
              {s}
            </MenuItem>
          ))}
        </TextField>
      </Stack>
      {helperText && <Typography variant="caption" color={error ? 'error' : 'text.secondary'}>{helperText}</Typography>}
      {noSlotsToday && <Alert severity="info">{t('requests.schedule.noSlots')}</Alert>}
      {info && (
        <Typography variant="caption" color="text.secondary">
          {t('requests.schedule.hours', { start: info.dayStart, end: info.dayEnd, minutes: info.slotMinutes })}
          {now ? ` · ${t('requests.schedule.serverTime', { now: `${now.date} ${minutesToTime(now.minutesOfDay)}` })}` : ''}
          {nextAvailable ? ` · ${t('requests.schedule.nextAvailable', { next: `${nextAvailable.date} ${nextAvailable.time}` })}` : ''}
        </Typography>
      )}
      {schedule.isError && <Alert severity="warning">{t('requests.schedule.unavailable')}</Alert>}
    </Stack>
  );
}
