import type { DayOfWeekName } from '../types';
import { localeIntlTags, type Locale } from '../i18n/translations';

export const WEEK_DAYS_ORDERED: DayOfWeekName[] = [
  'Monday',
  'Tuesday',
  'Wednesday',
  'Thursday',
  'Friday',
  'Saturday',
  'Sunday',
];

export function formatDateIso(date: Date): string {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

export function parseDateIso(iso: string): Date {
  const [y, m, d] = iso.split('-').map(Number);
  return new Date(y, m - 1, d);
}

export function addDaysIso(iso: string, days: number): string {
  const date = parseDateIso(iso);
  date.setDate(date.getDate() + days);
  return formatDateIso(date);
}

export function getMondayIso(iso: string): string {
  const date = parseDateIso(iso);
  const diff = (date.getDay() + 6) % 7;
  date.setDate(date.getDate() - diff);
  return formatDateIso(date);
}

export function getMonthGridDates(year: number, monthIndex: number): {
  dates: string[];
  from: string;
  to: string;
} {
  const first = new Date(year, monthIndex, 1);
  const last = new Date(year, monthIndex + 1, 0);
  const startIso = getMondayIso(formatDateIso(first));
  const endOffset = (7 - ((last.getDay() + 6) % 7) - 1 + 7) % 7;
  const endDate = new Date(last);
  endDate.setDate(last.getDate() + endOffset);
  const endIso = formatDateIso(endDate);

  const dates: string[] = [];
  let cursor = startIso;
  while (cursor <= endIso) {
    dates.push(cursor);
    cursor = addDaysIso(cursor, 1);
  }

  return { dates, from: startIso, to: endIso };
}

export function getWeekDates(anchorIso: string): string[] {
  const monday = getMondayIso(anchorIso);
  return Array.from({ length: 7 }, (_, i) => addDaysIso(monday, i));
}

export function formatReadableDate(iso: string, locale: Locale, options?: Intl.DateTimeFormatOptions): string {
  return new Intl.DateTimeFormat(
    localeIntlTags[locale],
    options ?? { weekday: 'short', day: 'numeric', month: 'short' },
  ).format(parseDateIso(iso));
}

export function formatMonthYear(year: number, monthIndex: number, locale: Locale): string {
  return new Intl.DateTimeFormat(localeIntlTags[locale], { month: 'long', year: 'numeric' }).format(
    new Date(year, monthIndex, 1),
  );
}

export function formatTimeInZone(isoUtc: string, timeZoneId: string, locale: Locale): string {
  try {
    return new Intl.DateTimeFormat(localeIntlTags[locale], {
      timeZone: timeZoneId,
      hour: '2-digit',
      minute: '2-digit',
      hour12: false,
    }).format(new Date(isoUtc));
  } catch {
    return new Intl.DateTimeFormat(localeIntlTags[locale], {
      hour: '2-digit',
      minute: '2-digit',
      hour12: false,
    }).format(new Date(isoUtc));
  }
}

export function toLocalTimeInput(isoUtc: string, timeZoneId: string): string {
  try {
    const parts = new Intl.DateTimeFormat('en-GB', {
      timeZone: timeZoneId,
      hour: '2-digit',
      minute: '2-digit',
      hour12: false,
    }).formatToParts(new Date(isoUtc));
    const h = parts.find((p) => p.type === 'hour')?.value ?? '09';
    const m = parts.find((p) => p.type === 'minute')?.value ?? '00';
    return `${h === '24' ? '00' : h}:${m}`;
  } catch {
    const d = new Date(isoUtc);
    return `${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`;
  }
}

export function getDateInputInZone(isoUtc: string, timeZoneId: string): string {
  try {
    const parts = new Intl.DateTimeFormat('en-CA', {
      timeZone: timeZoneId,
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
    }).formatToParts(new Date(isoUtc));
    const y = parts.find((p) => p.type === 'year')?.value;
    const m = parts.find((p) => p.type === 'month')?.value;
    const d = parts.find((p) => p.type === 'day')?.value;
    return `${y}-${m}-${d}`;
  } catch {
    return formatDateIso(new Date(isoUtc));
  }
}

/**
 * Converts a local date (YYYY-MM-DD) + time (HH:mm) in a target IANA timezone into a UTC ISO string.
 */
export function localDateTimeToUtcIso(dateIso: string, timeHm: string, timeZoneId: string): string {
  const [y, m, d] = dateIso.split('-').map(Number);
  const [hh, mm] = timeHm.split(':').map(Number);
  const approxUtc = new Date(Date.UTC(y, m - 1, d, hh, mm, 0));

  try {
    const tzDateStr = new Intl.DateTimeFormat('en-CA', {
      timeZone: timeZoneId,
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
      hour: '2-digit',
      minute: '2-digit',
      second: '2-digit',
      hour12: false,
    }).formatToParts(approxUtc);

    const get = (type: string) => Number(tzDateStr.find((p) => p.type === type)?.value ?? 0);
    const asTzUtc = Date.UTC(get('year'), get('month') - 1, get('day'), get('hour') === 24 ? 0 : get('hour'), get('minute'), get('second'));
    const offsetMs = asTzUtc - approxUtc.getTime();
    return new Date(approxUtc.getTime() - offsetMs).toISOString();
  } catch {
    return new Date(y, m - 1, d, hh, mm, 0).toISOString();
  }
}

/**
 * Moves a timed task to a new local date while preserving its local start time and duration.
 */
export function rescheduleTimedTaskUtc(
  startAtUtc: string,
  endAtUtc: string,
  targetDateIso: string,
  timeZoneId: string,
): { startAtUtc: string; endAtUtc: string } {
  const durationMs = new Date(endAtUtc).getTime() - new Date(startAtUtc).getTime();
  const timeHm = toLocalTimeInput(startAtUtc, timeZoneId);
  const nextStartIso = localDateTimeToUtcIso(targetDateIso, timeHm, timeZoneId);
  const nextEndIso = new Date(new Date(nextStartIso).getTime() + durationMs).toISOString();
  return { startAtUtc: nextStartIso, endAtUtc: nextEndIso };
}

export function getMinutesInZone(isoUtc: string, timeZoneId: string): number {
  const hm = toLocalTimeInput(isoUtc, timeZoneId);
  const [hh, mm] = hm.split(':').map(Number);
  return hh * 60 + mm;
}

export function formatMinutesHm(totalMinutes: number): string {
  const clamped = Math.max(0, Math.min(23 * 60 + 59, Math.round(totalMinutes)));
  const hh = String(Math.floor(clamped / 60)).padStart(2, '0');
  const mm = String(clamped % 60).padStart(2, '0');
  return `${hh}:${mm}`;
}

export function snapMinutes(minutes: number, step = 15): number {
  const snapped = Math.round(minutes / step) * step;
  return Math.max(0, Math.min(24 * 60 - step, snapped));
}

/**
 * Moves a timed task (or single occurrence) to a specific local date and start minute-of-day,
 * preserving its duration.
 */
export function moveTimedTaskToSlotUtc(
  startAtUtc: string,
  endAtUtc: string,
  targetDateIso: string,
  targetStartMinutes: number,
  timeZoneId: string,
): { startAtUtc: string; endAtUtc: string } {
  const durationMs = Math.max(15 * 60_000, new Date(endAtUtc).getTime() - new Date(startAtUtc).getTime());
  const clampedStart = Math.max(0, Math.min(24 * 60 - 15, targetStartMinutes));
  const timeHm = formatMinutesHm(clampedStart);
  const nextStartIso = localDateTimeToUtcIso(targetDateIso, timeHm, timeZoneId);
  const nextEndIso = new Date(new Date(nextStartIso).getTime() + durationMs).toISOString();
  return { startAtUtc: nextStartIso, endAtUtc: nextEndIso };
}

export function detectBrowserTimeZone(): string {
  try {
    return Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC';
  } catch {
    return 'UTC';
  }
}

export const COMMON_TIME_ZONES: string[] = [
  'UTC',
  'Europe/London',
  'Europe/Paris',
  'Europe/Berlin',
  'Europe/Warsaw',
  'Europe/Kyiv',
  'Europe/Moscow',
  'America/New_York',
  'America/Chicago',
  'America/Denver',
  'America/Los_Angeles',
  'Asia/Dubai',
  'Asia/Almaty',
  'Asia/Tokyo',
  'Asia/Singapore',
  'Australia/Sydney',
];
