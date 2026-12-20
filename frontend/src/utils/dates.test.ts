import { describe, expect, it } from 'vitest';
import {
  formatMinutesHm,
  getMinutesInZone,
  getMonthGridDates,
  getWeekDates,
  localDateTimeToUtcIso,
  moveTimedTaskToSlotUtc,
  rescheduleTimedTaskUtc,
  snapMinutes,
  toLocalTimeInput,
} from './dates';
import { translations } from '../i18n/translations';

describe('date utilities', () => {
  it('builds a full Monday-to-Sunday month grid', () => {
    const grid = getMonthGridDates(2026, 11); // December 2026
    expect(grid.dates.length % 7).toBe(0);
    expect(grid.from).toBe('2026-11-30');
    expect(grid.to).toBe('2027-01-03');
  });

  it('builds a 7-day week starting on Monday', () => {
    const week = getWeekDates('2026-12-20'); // Sunday
    expect(week).toHaveLength(7);
    expect(week[0]).toBe('2026-12-14');
    expect(week[6]).toBe('2026-12-20');
  });

  it('preserves local time and duration when rescheduling timed task across dates', () => {
    const startUtc = localDateTimeToUtcIso('2026-12-20', '09:30', 'Europe/Berlin');
    const endUtc = localDateTimeToUtcIso('2026-12-20', '11:00', 'Europe/Berlin');

    const moved = rescheduleTimedTaskUtc(startUtc, endUtc, '2026-12-22', 'Europe/Berlin');

    expect(toLocalTimeInput(moved.startAtUtc, 'Europe/Berlin')).toBe('09:30');
    expect(toLocalTimeInput(moved.endAtUtc, 'Europe/Berlin')).toBe('11:00');
  });

  it('moves a timed task to a specific day and time slot while preserving duration', () => {
    const startUtc = localDateTimeToUtcIso('2026-12-21', '09:00', 'Europe/Berlin');
    const endUtc = localDateTimeToUtcIso('2026-12-21', '10:30', 'Europe/Berlin');

    const moved = moveTimedTaskToSlotUtc(startUtc, endUtc, '2026-12-23', 14 * 60 + 15, 'Europe/Berlin');

    expect(toLocalTimeInput(moved.startAtUtc, 'Europe/Berlin')).toBe('14:15');
    expect(toLocalTimeInput(moved.endAtUtc, 'Europe/Berlin')).toBe('15:45');
    expect(getMinutesInZone(moved.startAtUtc, 'Europe/Berlin')).toBe(14 * 60 + 15);
  });

  it('snaps and formats timeline minutes cleanly', () => {
    expect(snapMinutes(52, 15)).toBe(45);
    expect(snapMinutes(53, 15)).toBe(60);
    expect(snapMinutes(-10, 15)).toBe(0);
    expect(formatMinutesHm(9 * 60 + 5)).toBe('09:05');
  });
});

describe('i18n translations', () => {
  it('contains matching top-level keys for ru, en, and fr', () => {
    const ruKeys = Object.keys(translations.ru).sort();
    expect(Object.keys(translations.en).sort()).toEqual(ruKeys);
    expect(Object.keys(translations.fr).sort()).toEqual(ruKeys);
  });
});
