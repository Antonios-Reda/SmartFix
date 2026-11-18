/**
 * Cairo wall-clock helpers. Appointments are chosen in Africa/Cairo time regardless of the device time zone, and
 * sent to the API as UTC instants. The server (SchedulingRules) remains the source of truth for validity.
 */
export const CAIRO_TZ = 'Africa/Cairo';

const partsFormatter = new Intl.DateTimeFormat('en-US', {
  timeZone: CAIRO_TZ,
  hourCycle: 'h23',
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
  second: '2-digit',
});

export interface WallClock {
  year: number;
  month: number; // 1-12
  day: number;
  hour: number;
  minute: number;
  second: number;
}

/** Cairo wall-clock parts of a UTC instant. */
export function toCairoWallClock(instant: Date): WallClock {
  const parts = Object.fromEntries(partsFormatter.formatToParts(instant).filter((p) => p.type !== 'literal').map((p) => [p.type, Number(p.value)]));
  return { year: parts.year, month: parts.month, day: parts.day, hour: parts.hour === 24 ? 0 : parts.hour, minute: parts.minute, second: parts.second };
}

/** Offset (minutes) of Cairo time relative to UTC at the given instant (handles DST when Egypt observes it). */
export function cairoOffsetMinutes(instant: Date): number {
  const w = toCairoWallClock(instant);
  const asUtc = Date.UTC(w.year, w.month - 1, w.day, w.hour, w.minute, w.second);
  return Math.round((asUtc - instant.getTime()) / 60_000);
}

/** Converts a Cairo wall-clock date ("YYYY-MM-DD") + time ("HH:mm") into a UTC instant. */
export function cairoLocalToUtc(date: string, time: string): Date | null {
  const m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(date);
  const tm = /^(\d{2}):(\d{2})$/.exec(time);
  if (!m || !tm) return null;
  const naive = Date.UTC(Number(m[1]), Number(m[2]) - 1, Number(m[3]), Number(tm[1]), Number(tm[2]), 0);
  // Two-pass offset resolution covers the rare case where the offset changes between the guess and the real instant.
  let instant = new Date(naive - cairoOffsetMinutes(new Date(naive)) * 60_000);
  instant = new Date(naive - cairoOffsetMinutes(instant) * 60_000);
  return instant;
}

const pad = (n: number) => String(n).padStart(2, '0');

/** "YYYY-MM-DD" and "HH:mm" (Cairo) for a UTC instant / ISO string. */
export function utcToCairoDateTime(value: string | Date): { date: string; time: string } {
  const w = toCairoWallClock(typeof value === 'string' ? new Date(value) : value);
  return { date: `${w.year}-${pad(w.month)}-${pad(w.day)}`, time: `${pad(w.hour)}:${pad(w.minute)}` };
}

/** Parses the API's "yyyy-MM-ddTHH:mm[:ss]" Cairo-local strings (no offset) into naive wall-clock parts. */
export function parseLocalString(value: string): { date: string; time: string; minutesOfDay: number } | null {
  const m = /^(\d{4}-\d{2}-\d{2})T(\d{2}):(\d{2})/.exec(value);
  if (!m) return null;
  return { date: m[1], time: `${m[2]}:${m[3]}`, minutesOfDay: Number(m[2]) * 60 + Number(m[3]) };
}

export function addDaysToDateString(date: string, days: number): string {
  const [y, mo, d] = date.split('-').map(Number);
  const dt = new Date(Date.UTC(y, mo - 1, d + days));
  return `${dt.getUTCFullYear()}-${pad(dt.getUTCMonth() + 1)}-${pad(dt.getUTCDate())}`;
}

export function minutesToTime(minutes: number): string {
  return `${pad(Math.floor(minutes / 60))}:${pad(minutes % 60)}`;
}

export function timeToMinutes(time: string): number {
  const [h, m] = time.split(':').map(Number);
  return h * 60 + m;
}
