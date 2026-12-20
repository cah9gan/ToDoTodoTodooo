import { useEffect, useMemo, useRef, useState, type DragEvent, type MouseEvent } from 'react';
import { AlertTriangle, Ban, Plus, Repeat, RotateCcw } from 'lucide-react';
import { useI18n } from '../i18n/I18nContext';
import type { CalendarTaskItem } from '../types';
import {
  formatMinutesHm,
  formatReadableDate,
  formatTimeInZone,
  getDateInputInZone,
  getMinutesInZone,
  snapMinutes,
} from '../utils/dates';

const HOUR_HEIGHT = 64; // px per hour (64px = ~1.07px/min)
const HOURS = Array.from({ length: 24 }, (_, i) => i);
const TOTAL_GRID_HEIGHT = HOUR_HEIGHT * 24;
const MIN_EVENT_HEIGHT = 26;
const SNAP_STEP = 15;

interface WeekTimelineViewProps {
  dates: string[];
  todayIso: string;
  timeZoneId: string;
  itemsByDate: Map<string, CalendarTaskItem[]>;
  onCreateTask: (dateIso: string, startTimeHm?: string, endTimeHm?: string) => void;
  onEditTask: (taskId: string) => void;
  onMoveToSlot: (item: CalendarTaskItem, targetDateIso: string, targetStartMinutes: number) => void;
  onMoveAllDay: (item: CalendarTaskItem, targetDateIso: string) => void;
  onResetOccurrence: (item: CalendarTaskItem) => void;
  onSkipOccurrence: (item: CalendarTaskItem) => void;
  onSelectDay: (dateIso: string) => void;
}

interface PositionedEvent {
  item: CalendarTaskItem;
  startMin: number;
  endMin: number;
  column: number;
  totalColumns: number;
}

interface DragState {
  item: CalendarTaskItem;
  grabOffsetMinutes: number;
  durationMinutes: number;
}

interface HoverPreview {
  dateIso: string;
  startMin: number;
  durationMin: number;
  color: string;
}

interface HoverSlot {
  dateIso: string;
  startMin: number;
}

interface SelectionState {
  dateIso: string;
  anchorMin: number;
  currentMin: number;
  columnEl: HTMLDivElement;
}

function getDurationMinutes(item: CalendarTaskItem): number {
  if (!item.startAtUtc || !item.endAtUtc) return 60;
  const diff = Math.round((new Date(item.endAtUtc).getTime() - new Date(item.startAtUtc).getTime()) / 60_000);
  return Math.max(SNAP_STEP, Math.min(24 * 60, diff));
}

/**
 * Splits overlapping timed events inside a single day into clean side-by-side columns.
 */
function layoutDayEvents(items: CalendarTaskItem[], timeZoneId: string): PositionedEvent[] {
  const timed = items
    .filter((i) => !i.isAllDay && i.startAtUtc && i.endAtUtc)
    .map((item) => {
      const startMin = getMinutesInZone(item.startAtUtc!, timeZoneId);
      const duration = getDurationMinutes(item);
      const endMin = Math.min(24 * 60, Math.max(startMin + SNAP_STEP, startMin + duration));
      return { item, startMin, endMin };
    })
    .sort((a, b) => a.startMin - b.startMin || b.endMin - a.endMin);

  if (timed.length === 0) return [];

  const result: PositionedEvent[] = [];
  let cluster: typeof timed = [];
  let clusterEnd = -1;

  const flushCluster = () => {
    if (cluster.length === 0) return;
    const colEnds: number[] = [];
    const placed: { raw: (typeof timed)[number]; col: number }[] = [];

    for (const ev of cluster) {
      let col = colEnds.findIndex((end) => end <= ev.startMin);
      if (col === -1) {
        col = colEnds.length;
        colEnds.push(ev.endMin);
      } else {
        colEnds[col] = ev.endMin;
      }
      placed.push({ raw: ev, col });
    }

    const totalColumns = colEnds.length;
    for (const p of placed) {
      result.push({
        item: p.raw.item,
        startMin: p.raw.startMin,
        endMin: p.raw.endMin,
        column: p.col,
        totalColumns,
      });
    }

    cluster = [];
    clusterEnd = -1;
  };

  for (const ev of timed) {
    if (cluster.length === 0 || ev.startMin < clusterEnd) {
      cluster.push(ev);
      clusterEnd = Math.max(clusterEnd, ev.endMin);
    } else {
      flushCluster();
      cluster.push(ev);
      clusterEnd = ev.endMin;
    }
  }
  flushCluster();

  return result;
}

export function WeekTimelineView({
  dates,
  todayIso,
  timeZoneId,
  itemsByDate,
  onCreateTask,
  onEditTask,
  onMoveToSlot,
  onMoveAllDay,
  onResetOccurrence,
  onSkipOccurrence,
  onSelectDay,
}: WeekTimelineViewProps) {
  const { t, locale } = useI18n();
  const scrollContainerRef = useRef<HTMLDivElement | null>(null);
  const [dragState, setDragState] = useState<DragState | null>(null);
  const [hoverPreview, setHoverPreview] = useState<HoverPreview | null>(null);
  const [hoverSlot, setHoverSlot] = useState<HoverSlot | null>(null);
  const [selection, setSelection] = useState<SelectionState | null>(null);
  const selectionRef = useRef<SelectionState | null>(null);
  const [allDayDragOverDate, setAllDayDragOverDate] = useState<string | null>(null);
  const [nowTick, setNowTick] = useState(() => new Date());

  useEffect(() => {
    selectionRef.current = selection;
  }, [selection]);

  // Global mousemove / mouseup / Escape listeners for smooth drag-to-select time ranges.
  useEffect(() => {
    if (!selection) return;

    const getMinutesFromClientY = (clientY: number, el: HTMLDivElement) => {
      const rect = el.getBoundingClientRect();
      const relativeY = Math.max(0, Math.min(TOTAL_GRID_HEIGHT - 1, clientY - rect.top));
      return snapMinutes((relativeY / HOUR_HEIGHT) * 60, SNAP_STEP);
    };

    const handleMouseMove = (e: globalThis.MouseEvent) => {
      const current = selectionRef.current;
      if (!current) return;
      const nextMin = getMinutesFromClientY(e.clientY, current.columnEl);
      setSelection((prev) => (prev && prev.currentMin !== nextMin ? { ...prev, currentMin: nextMin } : prev));
    };

    const handleMouseUp = () => {
      const current = selectionRef.current;
      setSelection(null);
      if (!current) return;

      const isDrag = current.anchorMin !== current.currentMin;
      const startMin = Math.min(current.anchorMin, current.currentMin);
      const endMin = isDrag
        ? Math.min(24 * 60 - 1, Math.max(current.anchorMin, current.currentMin) + SNAP_STEP)
        : Math.min(24 * 60 - 1, startMin + 60);

      onCreateTask(current.dateIso, formatMinutesHm(startMin), formatMinutesHm(endMin));
    };

    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') {
        setSelection(null);
      }
    };

    window.addEventListener('mousemove', handleMouseMove);
    window.addEventListener('mouseup', handleMouseUp);
    window.addEventListener('keydown', handleKeyDown);
    return () => {
      window.removeEventListener('mousemove', handleMouseMove);
      window.removeEventListener('mouseup', handleMouseUp);
      window.removeEventListener('keydown', handleKeyDown);
    };
  }, [selection !== null, onCreateTask]); // eslint-disable-line react-hooks/exhaustive-deps

  // Live current-time indicator updated once per minute.
  useEffect(() => {
    const id = window.setInterval(() => setNowTick(new Date()), 60_000);
    return () => window.clearInterval(id);
  }, []);

  // Scroll to ~07:30 (or 1 hour before current time) on mount.
  useEffect(() => {
    const el = scrollContainerRef.current;
    if (!el) return;
    const nowMin = getMinutesInZone(new Date().toISOString(), timeZoneId);
    const targetHour = nowMin >= 8 * 60 && nowMin <= 22 * 60 ? Math.max(0, Math.floor(nowMin / 60) - 2) : 7.5;
    el.scrollTop = targetHour * HOUR_HEIGHT;
  }, [timeZoneId]);

  const nowDateInZone = getDateInputInZone(nowTick.toISOString(), timeZoneId);
  const nowMinutesInZone = getMinutesInZone(nowTick.toISOString(), timeZoneId);

  const positionedByDate = useMemo(() => {
    const map = new Map<string, PositionedEvent[]>();
    for (const dateIso of dates) {
      map.set(dateIso, layoutDayEvents(itemsByDate.get(dateIso) ?? [], timeZoneId));
    }
    return map;
  }, [dates, itemsByDate, timeZoneId]);

  const allDayByDate = useMemo(() => {
    const map = new Map<string, CalendarTaskItem[]>();
    for (const dateIso of dates) {
      map.set(
        dateIso,
        (itemsByDate.get(dateIso) ?? []).filter((i) => i.isAllDay),
      );
    }
    return map;
  }, [dates, itemsByDate]);

  const hasAnyAllDay = useMemo(
    () => dates.some((d) => (allDayByDate.get(d)?.length ?? 0) > 0),
    [dates, allDayByDate],
  );

  const handleTimedDragStart = (e: DragEvent<HTMLDivElement>, item: CalendarTaskItem) => {
    setHoverSlot(null);
    setSelection(null);
    const rect = e.currentTarget.getBoundingClientRect();
    const grabOffsetPx = Math.max(0, e.clientY - rect.top);
    const grabOffsetMinutes = (grabOffsetPx / HOUR_HEIGHT) * 60;
    const durationMinutes = getDurationMinutes(item);

    setDragState({ item, grabOffsetMinutes, durationMinutes });
    e.dataTransfer.setData('application/json', JSON.stringify(item));
    e.dataTransfer.setData('text/plain', item.taskId);
    e.dataTransfer.effectAllowed = 'move';
  };

  const handleAllDayDragStart = (e: DragEvent<HTMLDivElement>, item: CalendarTaskItem) => {
    setDragState({ item, grabOffsetMinutes: 0, durationMinutes: 60 });
    e.dataTransfer.setData('application/json', JSON.stringify(item));
    e.dataTransfer.setData('text/plain', item.taskId);
    e.dataTransfer.effectAllowed = 'move';
  };

  const handleDragEnd = () => {
    setDragState(null);
    setHoverPreview(null);
    setAllDayDragOverDate(null);
  };

  const computeDropMinutes = (e: DragEvent<HTMLDivElement>, grabOffsetMinutes: number): number => {
    const rect = e.currentTarget.getBoundingClientRect();
    const relativeY = Math.max(0, e.clientY - rect.top);
    const rawMinutes = (relativeY / HOUR_HEIGHT) * 60 - grabOffsetMinutes;
    return snapMinutes(rawMinutes, SNAP_STEP);
  };

  const handleDayDragOver = (e: DragEvent<HTMLDivElement>, dateIso: string) => {
    e.preventDefault();
    e.dataTransfer.dropEffect = 'move';
    setAllDayDragOverDate(null);

    if (!dragState) return;
    if (dragState.item.isAllDay) {
      setHoverPreview({
        dateIso,
        startMin: snapMinutes(((e.clientY - e.currentTarget.getBoundingClientRect().top) / HOUR_HEIGHT) * 60, SNAP_STEP),
        durationMin: 60,
        color: dragState.item.effectiveColorHex ?? '#4F46E5',
      });
      return;
    }

    const startMin = computeDropMinutes(e, dragState.grabOffsetMinutes);
    setHoverPreview({
      dateIso,
      startMin,
      durationMin: dragState.durationMinutes,
      color: dragState.item.effectiveColorHex ?? '#4F46E5',
    });
  };

  const handleDayDrop = (e: DragEvent<HTMLDivElement>, dateIso: string) => {
    e.preventDefault();
    let item = dragState?.item ?? null;
    if (!item) {
      try {
        const raw = e.dataTransfer.getData('application/json');
        if (raw) item = JSON.parse(raw) as CalendarTaskItem;
      } catch {
        // ignore invalid payloads
      }
    }

    const grabOffset = dragState?.grabOffsetMinutes ?? 0;
    setDragState(null);
    setHoverPreview(null);
    setAllDayDragOverDate(null);

    if (!item) return;

    if (item.isAllDay) {
      if (item.occurrenceDate !== dateIso) {
        onMoveAllDay(item, dateIso);
      }
      return;
    }

    const targetStartMinutes = computeDropMinutes(e, grabOffset);
    const currentStartMinutes = item.startAtUtc ? getMinutesInZone(item.startAtUtc, timeZoneId) : -1;
    if (item.occurrenceDate === dateIso && currentStartMinutes === targetStartMinutes) {
      return;
    }

    onMoveToSlot(item, dateIso, targetStartMinutes);
  };

  const handleAllDayDrop = (e: DragEvent<HTMLDivElement>, dateIso: string) => {
    e.preventDefault();
    let item = dragState?.item ?? null;
    if (!item) {
      try {
        const raw = e.dataTransfer.getData('application/json');
        if (raw) item = JSON.parse(raw) as CalendarTaskItem;
      } catch {
        // ignore invalid payloads
      }
    }

    setDragState(null);
    setHoverPreview(null);
    setAllDayDragOverDate(null);

    if (!item) return;
    if (item.occurrenceDate === dateIso) return;
    onMoveAllDay(item, dateIso);
  };

  const handleColumnMouseMove = (e: MouseEvent<HTMLDivElement>, dateIso: string) => {
    if (dragState || selection) return;
    const rect = e.currentTarget.getBoundingClientRect();
    const rawMinutes = Math.max(0, Math.min(24 * 60 - 1, ((e.clientY - rect.top) / HOUR_HEIGHT) * 60));
    const snapped = snapMinutes(rawMinutes, SNAP_STEP);
    setHoverSlot((prev) =>
      prev && prev.dateIso === dateIso && prev.startMin === snapped ? prev : { dateIso, startMin: snapped },
    );
  };

  const handleColumnMouseDown = (e: MouseEvent<HTMLDivElement>, dateIso: string) => {
    if (e.button !== 0 || dragState) return;
    const target = e.target as HTMLElement;
    if (target.closest('[data-event-card="true"]') || target.closest('button')) return;

    const rect = e.currentTarget.getBoundingClientRect();
    const rawMinutes = Math.max(0, Math.min(24 * 60 - 1, ((e.clientY - rect.top) / HOUR_HEIGHT) * 60));
    const anchorMin = snapMinutes(rawMinutes, SNAP_STEP);
    setHoverSlot(null);
    setSelection({ dateIso, anchorMin, currentMin: anchorMin, columnEl: e.currentTarget });
  };

  return (
    <div className="flex flex-1 flex-col overflow-hidden rounded-2xl border border-[var(--border)] bg-[var(--surface)] shadow-xs min-h-[540px] h-[calc(100vh-14.5rem)]">
      {/* Unified horizontally scrollable wrapper for small screens */}
      <div className="flex flex-1 flex-col overflow-x-auto overflow-y-hidden">
        <div className="flex flex-1 flex-col min-w-[840px] h-full">
          {/* Sticky Day Headers */}
          <div className="grid grid-cols-[64px_repeat(7,minmax(0,1fr))] border-b border-[var(--border)] bg-[var(--surface)] shrink-0">
            <div className="flex items-end justify-end border-r border-[var(--border)] pb-2 pr-2 text-[10px] font-medium text-[var(--fg-muted)]">
              {timeZoneId.split('/').pop()?.replace(/_/g, ' ') ?? 'UTC'}
            </div>
            {dates.map((dateIso) => {
              const isToday = dateIso === todayIso;
              const dayItems = itemsByDate.get(dateIso) ?? [];
              const weekdayLabel = formatReadableDate(dateIso, locale, { weekday: 'short' });
              const dayNumber = Number(dateIso.split('-')[2]);

              return (
                <div
                  key={dateIso}
                  className={`group flex items-center justify-between gap-1 border-r border-[var(--border)] last:border-r-0 px-2.5 py-2.5 transition-colors ${
                    isToday ? 'bg-[var(--accent-soft)]/55' : ''
                  }`}
                >
                  <button
                    type="button"
                    onClick={() => onSelectDay(dateIso)}
                    className="flex min-w-0 items-center gap-2 text-left cursor-pointer"
                  >
                    <span
                      className={`flex h-8 w-8 shrink-0 items-center justify-center rounded-full text-sm font-semibold transition-colors ${
                        isToday
                          ? 'bg-[var(--accent)] text-white shadow-xs'
                          : 'text-[var(--fg)] group-hover:bg-[var(--surface-muted)]'
                      }`}
                    >
                      {dayNumber}
                    </span>
                    <div className="min-w-0">
                      <p
                        className={`truncate text-xs font-semibold uppercase tracking-wide ${
                          isToday ? 'text-[var(--accent)]' : 'text-[var(--fg-muted)]'
                        }`}
                      >
                        {weekdayLabel}
                      </p>
                      {dayItems.length > 0 && (
                        <p className="text-[10px] text-[var(--fg-muted)]">{dayItems.length}</p>
                      )}
                    </div>
                  </button>
                  <button
                    type="button"
                    onClick={() => onCreateTask(dateIso)}
                    title={t.calendar.addHere}
                    aria-label={t.calendar.addHere}
                    className="flex h-7 w-7 shrink-0 items-center justify-center rounded-lg text-[var(--fg-muted)] opacity-60 transition hover:bg-[var(--surface-muted)] hover:text-[var(--fg)] hover:opacity-100 cursor-pointer"
                  >
                    <Plus className="h-4 w-4" />
                  </button>
                </div>
              );
            })}
          </div>

          {/* All-day Strip */}
          {(hasAnyAllDay || dragState) && (
            <div className="grid grid-cols-[64px_repeat(7,minmax(0,1fr))] border-b border-[var(--border)] bg-[var(--surface-muted)]/35 shrink-0">
              <div className="flex items-center justify-end border-r border-[var(--border)] px-2 py-1.5 text-[10px] font-medium text-[var(--fg-muted)]">
                {t.calendar.allDayRow}
              </div>
              {dates.map((dateIso) => {
                const allDayItems = allDayByDate.get(dateIso) ?? [];
                const isDragOver = allDayDragOverDate === dateIso;

                return (
                  <div
                    key={dateIso}
                    onDragOver={(e) => {
                      e.preventDefault();
                      setAllDayDragOverDate(dateIso);
                    }}
                    onDragLeave={() => setAllDayDragOverDate(null)}
                    onDrop={(e) => handleAllDayDrop(e, dateIso)}
                    className={`min-h-[34px] space-y-1 border-r border-[var(--border)] last:border-r-0 p-1.5 transition-colors ${
                      isDragOver ? 'bg-[var(--accent-soft)]' : ''
                    }`}
                  >
                    {allDayItems.map((item) => {
                      const color = item.effectiveColorHex ?? '#4F46E5';
                      const isDone = item.status === 'Completed' || item.status === 'Cancelled';
                      return (
                        <div
                          key={`${item.taskId}-${item.originalDate ?? item.occurrenceDate}`}
                          draggable
                          onDragStart={(e) => handleAllDayDragStart(e, item)}
                          onDragEnd={handleDragEnd}
                          onClick={(e) => {
                            e.stopPropagation();
                            onEditTask(item.taskId);
                          }}
                          title={
                            item.isRescheduled && item.originalDate
                              ? `${item.title} (${t.calendar.movedSingleBadge} ${t.calendar.movedFrom} ${item.originalDate})`
                              : item.title
                          }
                          className={`group/chip flex items-center gap-1 rounded-md px-1.5 py-1 text-[11px] font-medium cursor-grab active:cursor-grabbing hover:opacity-90 ${
                            isDone ? 'opacity-50 line-through' : ''
                          } ${item.isRescheduled ? 'ring-1 ring-dashed ring-[var(--accent)]/60' : ''}`}
                          style={{
                            backgroundColor: `${color}22`,
                            color: 'var(--fg)',
                            borderLeft: `3px solid ${color}`,
                          }}
                        >
                          <span className="min-w-0 flex-1 truncate">{item.title}</span>
                          {item.isRecurring && <Repeat className="h-2.5 w-2.5 shrink-0 text-[var(--accent)]" />}
                          {item.isRescheduled && (
                            <button
                              type="button"
                              onClick={(e) => {
                                e.stopPropagation();
                                onResetOccurrence(item);
                              }}
                              title={t.calendar.resetOccurrence}
                              className="hidden shrink-0 rounded p-0.5 text-[var(--accent)] hover:bg-[var(--surface)] group-hover/chip:inline-flex cursor-pointer"
                            >
                              <RotateCcw className="h-2.5 w-2.5" />
                            </button>
                          )}
                        </div>
                      );
                    })}
                  </div>
                );
              })}
            </div>
          )}

          {/* Scrollable 24-Hour Time Grid */}
          <div ref={scrollContainerRef} className="flex-1 overflow-y-auto overflow-x-hidden">
            <div
              className="grid grid-cols-[64px_repeat(7,minmax(0,1fr))] relative"
              style={{ height: `${TOTAL_GRID_HEIGHT}px` }}
            >
              {/* Left Time Axis */}
              <div className="relative border-r border-[var(--border)] bg-[var(--surface)] select-none">
                {HOURS.map((hour) => (
                  <div
                    key={hour}
                    className="absolute inset-x-0 pr-2 text-right text-[11px] font-medium tabular-nums text-[var(--fg-muted)]"
                    style={{
                      top: `${hour * HOUR_HEIGHT}px`,
                      transform: hour === 0 ? 'translateY(2px)' : 'translateY(-8px)',
                    }}
                  >
                    {String(hour).padStart(2, '0')}:00
                  </div>
                ))}
              </div>

              {/* 7 Day Columns */}
              {dates.map((dateIso) => {
                const isToday = dateIso === todayIso;
                const isNowDay = dateIso === nowDateInZone;
                const positionedEvents = positionedByDate.get(dateIso) ?? [];
                const isHoveringDay = hoverPreview?.dateIso === dateIso;

                return (
                  <div
                    key={dateIso}
                    data-testid={`day-column-${dateIso}`}
                    onMouseMove={(e) => handleColumnMouseMove(e, dateIso)}
                    onMouseLeave={() =>
                      setHoverSlot((prev) => (prev?.dateIso === dateIso ? null : prev))
                    }
                    onMouseDown={(e) => handleColumnMouseDown(e, dateIso)}
                    onDragOver={(e) => handleDayDragOver(e, dateIso)}
                    onDragLeave={(e) => {
                      if (!e.currentTarget.contains(e.relatedTarget as Node | null)) {
                        setHoverPreview((prev) => (prev?.dateIso === dateIso ? null : prev));
                      }
                    }}
                    onDrop={(e) => handleDayDrop(e, dateIso)}
                    className={`relative border-r border-[var(--border)] last:border-r-0 select-none cursor-crosshair ${
                      isToday ? 'bg-[var(--accent-soft)]/25' : ''
                    } ${isHoveringDay ? 'bg-[var(--accent-soft)]/45' : ''}`}
                    style={{ height: `${TOTAL_GRID_HEIGHT}px` }}
                  >
                    {/* Hour & half-hour grid lines */}
                    {HOURS.map((hour) => (
                      <div
                        key={hour}
                        className="pointer-events-none absolute inset-x-0 border-t border-[var(--border)]"
                        style={{ top: `${hour * HOUR_HEIGHT}px`, height: `${HOUR_HEIGHT}px` }}
                      >
                        <div
                          className="absolute inset-x-0 border-t border-dashed border-[var(--border)]/55"
                          style={{ top: `${HOUR_HEIGHT / 2}px` }}
                        />
                      </div>
                    ))}

                    {/* Current Time Indicator */}
                    {isNowDay && (
                      <div
                        className="pointer-events-none absolute inset-x-0 z-20 flex items-center"
                        style={{ top: `${(nowMinutesInZone / 60) * HOUR_HEIGHT}px` }}
                      >
                        <span className="-ml-1.5 h-2.5 w-2.5 rounded-full bg-[var(--danger)] shadow-xs" />
                        <div className="h-[2px] flex-1 bg-[var(--danger)]" />
                      </div>
                    )}

                    {/* Hover Slot Preview (before dragging / clicking) */}
                    {!dragState && !selection && hoverSlot?.dateIso === dateIso && (
                      <div
                        data-testid="hover-slot-preview"
                        className="pointer-events-none absolute inset-x-1 z-[5] flex items-center justify-between rounded-lg border border-dashed border-[var(--accent)]/65 bg-[var(--accent-soft)]/70 px-2 text-[11px] font-medium text-[var(--accent)] transition-opacity"
                        style={{
                          top: `${(hoverSlot.startMin / 60) * HOUR_HEIGHT}px`,
                          height: `${Math.max(24, (30 / 60) * HOUR_HEIGHT)}px`,
                        }}
                      >
                        <span className="tabular-nums">
                          {formatMinutesHm(hoverSlot.startMin)} –{' '}
                          {formatMinutesHm(Math.min(24 * 60 - 1, hoverSlot.startMin + 30))}
                        </span>
                        <Plus className="h-3.5 w-3.5 shrink-0" />
                      </div>
                    )}

                    {/* Active Drag-to-Select Range Highlight */}
                    {selection?.dateIso === dateIso && (() => {
                      const selStart = Math.min(selection.anchorMin, selection.currentMin);
                      const selEnd = Math.min(24 * 60, Math.max(selection.anchorMin, selection.currentMin) + SNAP_STEP);
                      const isSingleSlot = selEnd - selStart <= SNAP_STEP;
                      const displayEnd = isSingleSlot ? Math.min(24 * 60 - 1, selStart + 60) : Math.min(24 * 60 - 1, selEnd);
                      return (
                        <div
                          data-testid="selection-range-preview"
                          className="pointer-events-none absolute inset-x-1 z-30 flex items-start rounded-lg border-2 border-[var(--accent)] bg-[var(--accent)]/20 px-2 py-1 text-[11px] font-semibold text-[var(--accent)] shadow-sm"
                          style={{
                            top: `${(selStart / 60) * HOUR_HEIGHT}px`,
                            height: `${Math.max(24, ((displayEnd - selStart) / 60) * HOUR_HEIGHT)}px`,
                          }}
                        >
                          <span className="tabular-nums">
                            {formatMinutesHm(selStart)} – {formatMinutesHm(displayEnd)}
                          </span>
                        </div>
                      );
                    })()}

                    {/* Drop Preview Ghost */}
                    {isHoveringDay && hoverPreview && (
                      <div
                        className="pointer-events-none absolute inset-x-1 z-30 rounded-lg border-2 border-dashed px-2 py-1 text-[11px] font-semibold shadow-sm"
                        style={{
                          top: `${(hoverPreview.startMin / 60) * HOUR_HEIGHT}px`,
                          height: `${Math.max(MIN_EVENT_HEIGHT, (hoverPreview.durationMin / 60) * HOUR_HEIGHT)}px`,
                          borderColor: hoverPreview.color,
                          backgroundColor: `${hoverPreview.color}28`,
                          color: 'var(--fg)',
                        }}
                      >
                        {formatMinutesHm(hoverPreview.startMin)} –{' '}
                        {formatMinutesHm(Math.min(24 * 60 - 1, hoverPreview.startMin + hoverPreview.durationMin))}
                      </div>
                    )}

                    {/* Timed Event Cards */}
                    {positionedEvents.map(({ item, startMin, endMin, column, totalColumns }) => {
                      const color = item.effectiveColorHex ?? '#4F46E5';
                      const isDone = item.status === 'Completed' || item.status === 'Cancelled';
                      const topPx = (startMin / 60) * HOUR_HEIGHT;
                      const heightPx = Math.max(MIN_EVENT_HEIGHT, ((endMin - startMin) / 60) * HOUR_HEIGHT - 2);
                      const widthPct = 100 / totalColumns;
                      const leftPct = column * widthPct;
                      const isCompact = heightPx < 44;
                      const isDraggingThis =
                        dragState?.item.taskId === item.taskId &&
                        (dragState.item.originalDate ?? dragState.item.occurrenceDate) ===
                          (item.originalDate ?? item.occurrenceDate);

                      return (
                        <div
                          key={`${item.taskId}-${item.originalDate ?? item.occurrenceDate}`}
                          data-event-card="true"
                          draggable
                          onMouseEnter={() => setHoverSlot(null)}
                          onMouseDown={(e) => e.stopPropagation()}
                          onDragStart={(e) => handleTimedDragStart(e, item)}
                          onDragEnd={handleDragEnd}
                          onClick={(e) => {
                            e.stopPropagation();
                            onEditTask(item.taskId);
                          }}
                          style={{
                            top: `${topPx}px`,
                            height: `${heightPx}px`,
                            left: `calc(${leftPct}% + 3px)`,
                            width: `calc(${widthPct}% - 6px)`,
                            backgroundColor: `${color}22`,
                            borderLeft: `3.5px solid ${color}`,
                          }}
                          title={`${item.title}${
                            item.startAtUtc && item.endAtUtc
                              ? ` · ${formatTimeInZone(item.startAtUtc, timeZoneId, locale)}–${formatTimeInZone(
                                  item.endAtUtc,
                                  timeZoneId,
                                  locale,
                                )}`
                              : ''
                          }${
                            item.isRescheduled && item.originalDate
                              ? ` · ${t.calendar.movedSingleBadge} ${t.calendar.movedFrom} ${item.originalDate}`
                              : ''
                          }`}
                          className={`group/event absolute z-10 flex flex-col overflow-hidden rounded-lg px-2 py-1 text-left shadow-2xs backdrop-blur-[1px] transition-shadow cursor-grab active:cursor-grabbing hover:z-20 hover:shadow-md ${
                            isDone ? 'opacity-50' : ''
                          } ${isDraggingThis ? 'opacity-35' : ''} ${
                            item.hasConflict ? 'ring-1 ring-[var(--warning)]' : ''
                          } ${item.isRescheduled ? 'ring-1 ring-dashed ring-[var(--accent)]/75' : ''}`}
                        >
                          <div className="flex items-start justify-between gap-1">
                            <p
                              className={`min-w-0 flex-1 truncate text-xs font-semibold leading-tight text-[var(--fg)] ${
                                isDone ? 'line-through' : ''
                              }`}
                            >
                              {item.title}
                            </p>
                            <div className="flex shrink-0 items-center gap-0.5">
                              {item.isRecurring && (
                                <Repeat
                                  className="h-3 w-3 text-[var(--accent)]"
                                  aria-label={t.recurrence.recurringBadge}
                                />
                              )}
                              {item.hasConflict && (
                                <AlertTriangle
                                  className="h-3 w-3 text-[var(--warning)]"
                                  aria-label={t.today.conflictBadge}
                                />
                              )}
                            </div>
                          </div>

                          {!isCompact && item.startAtUtc && item.endAtUtc && (
                            <p className="mt-0.5 truncate text-[10px] font-medium tabular-nums text-[var(--fg-muted)]">
                              {formatTimeInZone(item.startAtUtc, timeZoneId, locale)} –{' '}
                              {formatTimeInZone(item.endAtUtc, timeZoneId, locale)}
                            </p>
                          )}

                          {heightPx >= 64 && item.isRescheduled && item.originalDate && (
                            <p className="mt-0.5 truncate text-[10px] font-medium text-[var(--accent)]">
                              {t.calendar.movedSingleBadge} ({t.calendar.movedFrom} {item.originalDate})
                            </p>
                          )}

                          {heightPx >= 82 && item.category && (
                            <span
                              className="mt-auto inline-flex w-fit max-w-full truncate rounded px-1.5 py-0.5 text-[9px] font-medium"
                              style={{
                                backgroundColor: `${item.category.colorHex}26`,
                                color: 'var(--fg)',
                              }}
                            >
                              {item.category.name}
                            </span>
                          )}

                          {/* Quick occurrence actions on hover for recurring tasks */}
                          {item.isRecurring && (
                            <div className="absolute right-1 bottom-1 hidden items-center gap-0.5 rounded-md bg-[var(--surface)]/95 p-0.5 shadow-xs group-hover/event:flex">
                              {item.isRescheduled && (
                                <button
                                  type="button"
                                  onClick={(e) => {
                                    e.stopPropagation();
                                    onResetOccurrence(item);
                                  }}
                                  title={t.calendar.resetOccurrence}
                                  className="rounded p-1 text-[var(--accent)] hover:bg-[var(--accent-soft)] cursor-pointer"
                                >
                                  <RotateCcw className="h-3 w-3" />
                                </button>
                              )}
                              <button
                                type="button"
                                onClick={(e) => {
                                  e.stopPropagation();
                                  onSkipOccurrence(item);
                                }}
                                title={t.calendar.skipOccurrence}
                                className="rounded p-1 text-[var(--fg-muted)] hover:bg-[var(--danger-soft)] hover:text-[var(--danger)] cursor-pointer"
                              >
                                <Ban className="h-3 w-3" />
                              </button>
                            </div>
                          )}
                        </div>
                      );
                    })}
                  </div>
                );
              })}
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}
