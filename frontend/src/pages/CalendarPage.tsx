import { useMemo, useState, type DragEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, ChevronLeft, ChevronRight, Plus, Repeat } from 'lucide-react';
import { api } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { FilterBar } from '../components/FilterBar';
import { TaskCard } from '../components/TaskCard';
import { useI18n } from '../i18n/I18nContext';
import type { CalendarTaskItem, Category, TaskFilterParams, TaskItemStatus } from '../types';
import {
  addDaysIso,
  formatDateIso,
  formatMonthYear,
  formatReadableDate,
  formatTimeInZone,
  getMonthGridDates,
  getWeekDates,
  parseDateIso,
  rescheduleTimedTaskUtc,
  WEEK_DAYS_ORDERED,
} from '../utils/dates';

type CalendarViewMode = 'month' | 'week' | 'day';

interface CalendarPageProps {
  categories: Category[];
  onCreateTask: (date: string) => void;
  onEditTask: (taskId: string) => void;
}

export function CalendarPage({ categories, onCreateTask, onEditTask }: CalendarPageProps) {
  const { user } = useAuth();
  const { t, locale } = useI18n();
  const queryClient = useQueryClient();

  const todayIso = formatDateIso(new Date());
  const [viewMode, setViewMode] = useState<CalendarViewMode>('month');
  const [anchorIso, setAnchorIso] = useState<string>(todayIso);
  const [dragOverDate, setDragOverDate] = useState<string | null>(null);
  const [filters, setFilters] = useState<TaskFilterParams>({
    search: '',
    status: '',
    priority: '',
    categoryId: '',
  });

  const anchorDate = parseDateIso(anchorIso);
  const year = anchorDate.getFullYear();
  const monthIndex = anchorDate.getMonth();

  const range = useMemo(() => {
    if (viewMode === 'month') return getMonthGridDates(year, monthIndex);
    if (viewMode === 'week') {
      const dates = getWeekDates(anchorIso);
      return { dates, from: dates[0], to: dates[6] };
    }
    return { dates: [anchorIso], from: anchorIso, to: anchorIso };
  }, [viewMode, year, monthIndex, anchorIso]);

  const { data, isLoading } = useQuery({
    queryKey: ['calendar', range.from, range.to, filters],
    queryFn: () => api.calendar.getRange(range.from, range.to, filters),
  });

  const timeZoneId = data?.timeZoneId ?? user?.timeZoneId ?? 'UTC';

  const itemsByDate = useMemo(() => {
    const map = new Map<string, CalendarTaskItem[]>();
    for (const item of data?.items ?? []) {
      const list = map.get(item.occurrenceDate) ?? [];
      list.push(item);
      map.set(item.occurrenceDate, list);
    }
    return map;
  }, [data]);

  const rescheduleMutation = useMutation({
    mutationFn: async ({ item, targetDate }: { item: CalendarTaskItem; targetDate: string }) => {
      const fullTask = await api.tasks.getById(item.taskId);
      if (fullTask.isAllDay || !fullTask.startAtUtc || !fullTask.endAtUtc) {
        return api.tasks.update(fullTask.id, {
          title: fullTask.title,
          description: fullTask.description,
          isAllDay: true,
          startDate: targetDate,
          startAtUtc: null,
          endAtUtc: null,
          status: fullTask.status,
          priority: fullTask.priority,
          categoryId: fullTask.category?.id ?? null,
          colorHex: fullTask.colorHex,
          recurrence: fullTask.recurrence,
        });
      }

      const nextInterval = rescheduleTimedTaskUtc(
        fullTask.startAtUtc,
        fullTask.endAtUtc,
        targetDate,
        timeZoneId,
      );

      return api.tasks.update(fullTask.id, {
        title: fullTask.title,
        description: fullTask.description,
        isAllDay: false,
        startDate: null,
        startAtUtc: nextInterval.startAtUtc,
        endAtUtc: nextInterval.endAtUtc,
        status: fullTask.status,
        priority: fullTask.priority,
        categoryId: fullTask.category?.id ?? null,
        colorHex: fullTask.colorHex,
        recurrence: fullTask.recurrence,
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['calendar'] });
      void queryClient.invalidateQueries({ queryKey: ['today'] });
    },
  });

  const statusMutation = useMutation({
    mutationFn: ({ item, status }: { item: CalendarTaskItem; status: TaskItemStatus }) =>
      api.tasks.updateStatus(item.taskId, status, item.isRecurring ? item.occurrenceDate : undefined),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['calendar'] });
      void queryClient.invalidateQueries({ queryKey: ['today'] });
    },
  });

  const toggleSubtaskMutation = useMutation({
    mutationFn: ({ taskId, subtaskId }: { taskId: string; subtaskId: string }) =>
      api.subtasks.toggle(taskId, subtaskId),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['calendar'] });
      void queryClient.invalidateQueries({ queryKey: ['today'] });
    },
  });

  const shiftPeriod = (direction: -1 | 1) => {
    if (viewMode === 'month') {
      const next = new Date(year, monthIndex + direction, 1);
      setAnchorIso(formatDateIso(next));
    } else if (viewMode === 'week') {
      setAnchorIso(addDaysIso(anchorIso, 7 * direction));
    } else {
      setAnchorIso(addDaysIso(anchorIso, direction));
    }
  };

  const handleDragStart = (e: DragEvent, item: CalendarTaskItem) => {
    e.dataTransfer.setData('application/json', JSON.stringify(item));
    e.dataTransfer.effectAllowed = 'move';
  };

  const handleDrop = (e: DragEvent, targetDate: string) => {
    e.preventDefault();
    setDragOverDate(null);
    const raw = e.dataTransfer.getData('application/json');
    if (!raw) return;

    try {
      const item = JSON.parse(raw) as CalendarTaskItem;
      if (item.occurrenceDate === targetDate || item.isRecurring) return;
      rescheduleMutation.mutate({ item, targetDate });
    } catch {
      // ignore invalid drag payloads
    }
  };

  const headerTitle =
    viewMode === 'month'
      ? formatMonthYear(year, monthIndex, locale)
      : viewMode === 'week'
        ? `${formatReadableDate(range.from, locale)} – ${formatReadableDate(range.to, locale)}`
        : formatReadableDate(anchorIso, locale, { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' });

  const renderChip = (item: CalendarTaskItem) => {
    const color = item.effectiveColorHex ?? '#4F46E5';
    const isDone = item.status === 'Completed' || item.status === 'Cancelled';
    return (
      <div
        key={`${item.taskId}-${item.occurrenceDate}`}
        draggable={!item.isRecurring}
        onDragStart={(e) => handleDragStart(e, item)}
        onClick={(e) => {
          e.stopPropagation();
          onEditTask(item.taskId);
        }}
        title={item.title}
        className={`flex items-center gap-1 rounded-lg px-1.5 py-1 text-[11px] font-medium transition-opacity cursor-pointer hover:opacity-90 ${
          isDone ? 'opacity-50 line-through' : ''
        }`}
        style={{
          backgroundColor: `${color}1f`,
          color: 'var(--fg)',
          borderLeft: `3px solid ${color}`,
        }}
      >
        {!item.isAllDay && item.startAtUtc && (
          <span className="shrink-0 text-[10px] text-[var(--fg-muted)]">
            {formatTimeInZone(item.startAtUtc, timeZoneId, locale)}
          </span>
        )}
        <span className="min-w-0 flex-1 truncate">{item.title}</span>
        {item.isRecurring && <Repeat className="h-2.5 w-2.5 shrink-0 text-[var(--accent)]" />}
        {item.hasConflict && <AlertTriangle className="h-2.5 w-2.5 shrink-0 text-[var(--warning)]" />}
      </div>
    );
  };

  return (
    <div className="space-y-5">
      <div className="flex flex-col gap-4 lg:flex-row lg:items-center lg:justify-between">
        <div className="flex items-center gap-3">
          <h1 className="text-2xl font-semibold tracking-tight capitalize">{headerTitle}</h1>
          <div className="flex items-center gap-1">
            <button
              type="button"
              onClick={() => shiftPeriod(-1)}
              className="flex h-8 w-8 items-center justify-center rounded-lg border border-[var(--border)] bg-[var(--surface)] text-[var(--fg-muted)] hover:text-[var(--fg)] cursor-pointer"
            >
              <ChevronLeft className="h-4 w-4" />
            </button>
            <button
              type="button"
              onClick={() => setAnchorIso(todayIso)}
              className="h-8 rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 text-xs font-medium hover:bg-[var(--surface-muted)] cursor-pointer"
            >
              {t.calendar.jumpToday}
            </button>
            <button
              type="button"
              onClick={() => shiftPeriod(1)}
              className="flex h-8 w-8 items-center justify-center rounded-lg border border-[var(--border)] bg-[var(--surface)] text-[var(--fg-muted)] hover:text-[var(--fg)] cursor-pointer"
            >
              <ChevronRight className="h-4 w-4" />
            </button>
          </div>
        </div>

        <div className="flex items-center rounded-xl border border-[var(--border)] bg-[var(--surface-muted)] p-1">
          {(['month', 'week', 'day'] as CalendarViewMode[]).map((mode) => (
            <button
              key={mode}
              type="button"
              onClick={() => setViewMode(mode)}
              className={`rounded-lg px-3 py-1.5 text-xs font-medium transition-colors cursor-pointer ${
                viewMode === mode
                  ? 'bg-[var(--surface)] text-[var(--fg)] shadow-xs'
                  : 'text-[var(--fg-muted)] hover:text-[var(--fg)]'
              }`}
            >
              {t.calendar[mode]}
            </button>
          ))}
        </div>
      </div>

      <FilterBar filters={filters} categories={categories} onChange={setFilters} />

      <p className="text-xs text-[var(--fg-muted)]">{t.calendar.dragHint}</p>

      {isLoading && <p className="py-10 text-center text-sm text-[var(--fg-muted)]">{t.common.loading}</p>}

      {viewMode === 'month' && (
        <div className="overflow-hidden rounded-2xl border border-[var(--border)] bg-[var(--surface)]">
          <div className="grid grid-cols-7 border-b border-[var(--border)] bg-[var(--surface-muted)]/60">
            {WEEK_DAYS_ORDERED.map((d) => (
              <div key={d} className="px-2 py-2.5 text-center text-xs font-medium text-[var(--fg-muted)]">
                {t.daysShort[d]}
              </div>
            ))}
          </div>
          <div className="grid grid-cols-7">
            {range.dates.map((dateIso) => {
              const dObj = parseDateIso(dateIso);
              const inCurrentMonth = dObj.getMonth() === monthIndex;
              const isToday = dateIso === todayIso;
              const dayItems = itemsByDate.get(dateIso) ?? [];
              const isDragOver = dragOverDate === dateIso;

              return (
                <div
                  key={dateIso}
                  onClick={() => onCreateTask(dateIso)}
                  onDragOver={(e) => {
                    e.preventDefault();
                    setDragOverDate(dateIso);
                  }}
                  onDragLeave={() => setDragOverDate(null)}
                  onDrop={(e) => handleDrop(e, dateIso)}
                  className={`min-h-[112px] border-b border-r border-[var(--border)] p-1.5 transition-colors cursor-pointer ${
                    !inCurrentMonth ? 'bg-[var(--surface-muted)]/35 opacity-65' : ''
                  } ${isDragOver ? 'bg-[var(--accent-soft)]' : 'hover:bg-[var(--surface-muted)]/40'}`}
                >
                  <div className="mb-1 flex items-center justify-between px-1">
                    <span
                      className={`flex h-6 w-6 items-center justify-center rounded-full text-xs font-medium ${
                        isToday ? 'bg-[var(--accent)] text-white' : 'text-[var(--fg)]'
                      }`}
                    >
                      {dObj.getDate()}
                    </span>
                    <Plus className="h-3 w-3 text-[var(--fg-muted)] opacity-0 transition-opacity group-hover:opacity-100" />
                  </div>
                  <div className="space-y-1">
                    {dayItems.slice(0, 4).map(renderChip)}
                    {dayItems.length > 4 && (
                      <p className="px-1 text-[10px] font-medium text-[var(--fg-muted)]">
                        +{dayItems.length - 4}
                      </p>
                    )}
                  </div>
                </div>
              );
            })}
          </div>
        </div>
      )}

      {viewMode === 'week' && (
        <div className="grid grid-cols-1 gap-3 md:grid-cols-7">
          {range.dates.map((dateIso) => {
            const isToday = dateIso === todayIso;
            const dayItems = itemsByDate.get(dateIso) ?? [];
            const isDragOver = dragOverDate === dateIso;

            return (
              <div
                key={dateIso}
                onDragOver={(e) => {
                  e.preventDefault();
                  setDragOverDate(dateIso);
                }}
                onDragLeave={() => setDragOverDate(null)}
                onDrop={(e) => handleDrop(e, dateIso)}
                className={`flex min-h-[260px] flex-col rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-3 transition-colors ${
                  isDragOver ? 'ring-2 ring-[var(--accent)]' : ''
                }`}
              >
                <div className="mb-3 flex items-center justify-between">
                  <button
                    type="button"
                    onClick={() => {
                      setAnchorIso(dateIso);
                      setViewMode('day');
                    }}
                    className={`rounded-lg px-2 py-0.5 text-xs font-semibold cursor-pointer ${
                      isToday ? 'bg-[var(--accent)] text-white' : 'hover:bg-[var(--surface-muted)]'
                    }`}
                  >
                    {formatReadableDate(dateIso, locale, { weekday: 'short', day: 'numeric' })}
                  </button>
                  <button
                    type="button"
                    onClick={() => onCreateTask(dateIso)}
                    title={t.calendar.addHere}
                    className="rounded-lg p-1 text-[var(--fg-muted)] hover:bg-[var(--surface-muted)] hover:text-[var(--fg)] cursor-pointer"
                  >
                    <Plus className="h-3.5 w-3.5" />
                  </button>
                </div>

                <div className="flex-1 space-y-1.5">
                  {dayItems.length === 0 ? (
                    <p className="text-[11px] text-[var(--fg-muted)]">—</p>
                  ) : (
                    dayItems.map(renderChip)
                  )}
                </div>
              </div>
            );
          })}
        </div>
      )}

      {viewMode === 'day' && (
        <div className="space-y-3">
          <div className="flex justify-end">
            <button
              type="button"
              onClick={() => onCreateTask(anchorIso)}
              className="inline-flex items-center gap-1.5 rounded-xl bg-[var(--accent)] px-4 py-2 text-sm font-medium text-white hover:bg-[var(--accent-hover)] cursor-pointer"
            >
              <Plus className="h-4 w-4" />
              {t.nav.newTask}
            </button>
          </div>
          {(itemsByDate.get(anchorIso) ?? []).length === 0 ? (
            <div className="rounded-2xl border border-dashed border-[var(--border)] bg-[var(--surface)] p-12 text-center text-sm text-[var(--fg-muted)]">
              {t.calendar.noTasksDay}
            </div>
          ) : (
            <div className="space-y-2.5">
              {(itemsByDate.get(anchorIso) ?? []).map((item) => (
                <TaskCard
                  key={`${item.taskId}-${item.occurrenceDate}`}
                  item={item}
                  timeZoneId={timeZoneId}
                  onEdit={(i) => onEditTask(i.taskId)}
                  onStatusChange={(i, status) => statusMutation.mutate({ item: i, status })}
                  onToggleSubtask={(taskId, subtaskId) => toggleSubtaskMutation.mutate({ taskId, subtaskId })}
                />
              ))}
            </div>
          )}
        </div>
      )}
    </div>
  );
}
