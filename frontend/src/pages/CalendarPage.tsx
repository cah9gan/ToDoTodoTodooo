import { useEffect, useMemo, useRef, useState, type DragEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, ChevronLeft, ChevronRight, Plus, Repeat, RotateCcw, X } from 'lucide-react';
import { api } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { FilterBar } from '../components/FilterBar';
import { TaskCard } from '../components/TaskCard';
import { WeekTimelineView } from '../components/WeekTimelineView';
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
  moveTimedTaskToSlotUtc,
  parseDateIso,
  rescheduleTimedTaskUtc,
  WEEK_DAYS_ORDERED,
} from '../utils/dates';

type CalendarViewMode = 'month' | 'week' | 'day';

interface CalendarPageProps {
  categories: Category[];
  onCreateTask: (date: string, startTime?: string) => void;
  onEditTask: (taskId: string) => void;
}

interface ToastState {
  message: string;
  onUndo?: () => void;
}

export function CalendarPage({ categories, onCreateTask, onEditTask }: CalendarPageProps) {
  const { user } = useAuth();
  const { t, locale } = useI18n();
  const queryClient = useQueryClient();

  const todayIso = formatDateIso(new Date());
  const [viewMode, setViewMode] = useState<CalendarViewMode>('week');
  const [anchorIso, setAnchorIso] = useState<string>(todayIso);
  const [dragOverDate, setDragOverDate] = useState<string | null>(null);
  const [toast, setToast] = useState<ToastState | null>(null);
  const toastTimerRef = useRef<number | null>(null);
  const [filters, setFilters] = useState<TaskFilterParams>({
    search: '',
    status: '',
    priority: '',
    categoryId: '',
  });

  useEffect(() => {
    return () => {
      if (toastTimerRef.current) window.clearTimeout(toastTimerRef.current);
    };
  }, []);

  const showToast = (next: ToastState) => {
    if (toastTimerRef.current) window.clearTimeout(toastTimerRef.current);
    setToast(next);
    toastTimerRef.current = window.setTimeout(() => setToast(null), 5000);
  };

  const invalidateCalendar = () => {
    void queryClient.invalidateQueries({ queryKey: ['calendar'] });
    void queryClient.invalidateQueries({ queryKey: ['today'] });
  };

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

  const moveOccurrenceOrTask = async (
    item: CalendarTaskItem,
    targetDate: string,
    targetStartMinutes?: number,
  ) => {
    const seriesDate = item.originalDate ?? item.occurrenceDate;

    // Для повторяющихся задач переносится ТОЛЬКО один экземпляр через TaskOccurrenceOverride —
    // вся серия на год вперёд остаётся нетронутой.
    if (item.isRecurring) {
      const wasRescheduled = Boolean(item.isRescheduled);
      const prevDate = item.occurrenceDate;
      const prevStartUtc = item.startAtUtc;
      const prevEndUtc = item.endAtUtc;

      if (item.isAllDay || !item.startAtUtc || !item.endAtUtc) {
        await api.tasks.upsertOccurrence(item.taskId, seriesDate, {
          status: item.status,
          isSkipped: false,
          rescheduledStartDate: targetDate,
          rescheduledStartAtUtc: null,
          rescheduledEndAtUtc: null,
        });
      } else {
        const nextInterval =
          targetStartMinutes !== undefined
            ? moveTimedTaskToSlotUtc(item.startAtUtc, item.endAtUtc, targetDate, targetStartMinutes, timeZoneId)
            : rescheduleTimedTaskUtc(item.startAtUtc, item.endAtUtc, targetDate, timeZoneId);

        await api.tasks.upsertOccurrence(item.taskId, seriesDate, {
          status: item.status,
          isSkipped: false,
          rescheduledStartDate: targetDate,
          rescheduledStartAtUtc: nextInterval.startAtUtc,
          rescheduledEndAtUtc: nextInterval.endAtUtc,
        });
      }

      invalidateCalendar();
      showToast({
        message: t.calendar.rescheduledToastSingle,
        onUndo: () => {
          const action = wasRescheduled
            ? api.tasks.upsertOccurrence(item.taskId, seriesDate, {
                status: item.status,
                isSkipped: false,
                rescheduledStartDate: prevDate,
                rescheduledStartAtUtc: prevStartUtc,
                rescheduledEndAtUtc: prevEndUtc,
              })
            : api.tasks.deleteOccurrence(item.taskId, seriesDate);
          void action.then(() => {
            invalidateCalendar();
            setToast(null);
          });
        },
      });
      return;
    }

    const fullTask = await api.tasks.getById(item.taskId);
    const prevStartDate = fullTask.startDate;
    const prevStartAtUtc = fullTask.startAtUtc;
    const prevEndAtUtc = fullTask.endAtUtc;

    if (fullTask.isAllDay || !fullTask.startAtUtc || !fullTask.endAtUtc) {
      await api.tasks.update(fullTask.id, {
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
    } else {
      const nextInterval =
        targetStartMinutes !== undefined
          ? moveTimedTaskToSlotUtc(fullTask.startAtUtc, fullTask.endAtUtc, targetDate, targetStartMinutes, timeZoneId)
          : rescheduleTimedTaskUtc(fullTask.startAtUtc, fullTask.endAtUtc, targetDate, timeZoneId);

      await api.tasks.update(fullTask.id, {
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
    }

    invalidateCalendar();
    showToast({
      message: t.calendar.rescheduledToastTask,
      onUndo: () => {
        void api.tasks
          .update(fullTask.id, {
            title: fullTask.title,
            description: fullTask.description,
            isAllDay: fullTask.isAllDay,
            startDate: fullTask.isAllDay ? prevStartDate : null,
            startAtUtc: fullTask.isAllDay ? null : prevStartAtUtc,
            endAtUtc: fullTask.isAllDay ? null : prevEndAtUtc,
            status: fullTask.status,
            priority: fullTask.priority,
            categoryId: fullTask.category?.id ?? null,
            colorHex: fullTask.colorHex,
            recurrence: fullTask.recurrence,
          })
          .then(() => {
            invalidateCalendar();
            setToast(null);
          });
      },
    });
  };

  const resetOccurrenceMutation = useMutation({
    mutationFn: (item: CalendarTaskItem) =>
      api.tasks.deleteOccurrence(item.taskId, item.originalDate ?? item.occurrenceDate),
    onSuccess: () => {
      invalidateCalendar();
      showToast({ message: t.calendar.resetDoneToast });
    },
  });

  const skipOccurrenceMutation = useMutation({
    mutationFn: (item: CalendarTaskItem) =>
      api.tasks.upsertOccurrence(item.taskId, item.originalDate ?? item.occurrenceDate, {
        isSkipped: true,
      }),
    onSuccess: (_, item) => {
      invalidateCalendar();
      showToast({
        message: t.calendar.skippedToast,
        onUndo: () => {
          void api.tasks
            .deleteOccurrence(item.taskId, item.originalDate ?? item.occurrenceDate)
            .then(() => {
              invalidateCalendar();
              setToast(null);
            });
        },
      });
    },
  });

  const statusMutation = useMutation({
    mutationFn: ({ item, status }: { item: CalendarTaskItem; status: TaskItemStatus }) =>
      api.tasks.updateStatus(
        item.taskId,
        status,
        item.isRecurring ? item.originalDate ?? item.occurrenceDate : undefined,
      ),
    onSuccess: invalidateCalendar,
  });

  const toggleSubtaskMutation = useMutation({
    mutationFn: ({ taskId, subtaskId }: { taskId: string; subtaskId: string }) =>
      api.subtasks.toggle(taskId, subtaskId),
    onSuccess: invalidateCalendar,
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
      if (item.occurrenceDate === targetDate) return;
      void moveOccurrenceOrTask(item, targetDate);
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
        key={`${item.taskId}-${item.originalDate ?? item.occurrenceDate}`}
        draggable
        onDragStart={(e) => handleDragStart(e, item)}
        onClick={(e) => {
          e.stopPropagation();
          onEditTask(item.taskId);
        }}
        title={
          item.isRescheduled && item.originalDate
            ? `${item.title} (${t.calendar.movedSingleBadge} ${t.calendar.movedFrom} ${item.originalDate})`
            : item.title
        }
        className={`flex items-center gap-1 rounded-lg px-1.5 py-1 text-[11px] font-medium transition-opacity cursor-grab active:cursor-grabbing hover:opacity-90 ${
          isDone ? 'opacity-50 line-through' : ''
        } ${item.isRescheduled ? 'ring-1 ring-dashed ring-[var(--accent)]/70' : ''}`}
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
    <div className="flex flex-1 flex-col space-y-3">
      <div className="flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between">
        <div className="flex flex-wrap items-center gap-3">
          <h1 className="text-xl font-semibold tracking-tight capitalize md:text-2xl">{headerTitle}</h1>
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

        <div className="flex flex-wrap items-center gap-2">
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
          <button
            type="button"
            onClick={() => onCreateTask(anchorIso)}
            className="inline-flex items-center gap-1.5 rounded-xl bg-[var(--accent)] px-3.5 py-2 text-xs font-medium text-white shadow-xs hover:bg-[var(--accent-hover)] cursor-pointer"
          >
            <Plus className="h-3.5 w-3.5" />
            {t.nav.newTask}
          </button>
        </div>
      </div>

      <FilterBar filters={filters} categories={categories} onChange={setFilters} />

      <div className="flex items-center justify-between gap-2 text-xs text-[var(--fg-muted)]">
        <p>{viewMode === 'week' ? t.calendar.weekDragHint : t.calendar.dragHint}</p>
        {isLoading && <span className="shrink-0">{t.common.loading}</span>}
      </div>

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
                  className={`min-h-[120px] border-b border-r border-[var(--border)] p-1.5 transition-colors cursor-pointer ${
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
                    <Plus className="h-3 w-3 text-[var(--fg-muted)] opacity-0 transition-opacity" />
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
        <WeekTimelineView
          dates={range.dates}
          todayIso={todayIso}
          timeZoneId={timeZoneId}
          itemsByDate={itemsByDate}
          onCreateTask={(dateIso, startTimeHm) => onCreateTask(dateIso, startTimeHm)}
          onEditTask={onEditTask}
          onMoveToSlot={(item, targetDateIso, targetStartMinutes) =>
            void moveOccurrenceOrTask(item, targetDateIso, targetStartMinutes)
          }
          onMoveAllDay={(item, targetDateIso) => void moveOccurrenceOrTask(item, targetDateIso)}
          onResetOccurrence={(item) => resetOccurrenceMutation.mutate(item)}
          onSkipOccurrence={(item) => skipOccurrenceMutation.mutate(item)}
          onSelectDay={(dateIso) => {
            setAnchorIso(dateIso);
            setViewMode('day');
          }}
        />
      )}

      {viewMode === 'day' && (
        <div className="mx-auto w-full max-w-4xl space-y-3">
          {(itemsByDate.get(anchorIso) ?? []).length === 0 ? (
            <div className="rounded-2xl border border-dashed border-[var(--border)] bg-[var(--surface)] p-12 text-center text-sm text-[var(--fg-muted)]">
              {t.calendar.noTasksDay}
            </div>
          ) : (
            <div className="space-y-2.5">
              {(itemsByDate.get(anchorIso) ?? []).map((item) => (
                <TaskCard
                  key={`${item.taskId}-${item.originalDate ?? item.occurrenceDate}`}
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

      {/* Floating Toast with Undo */}
      {toast && (
        <div
          role="status"
          className="fixed right-4 bottom-20 z-50 flex items-center gap-3 rounded-xl border border-[var(--border)] bg-[var(--surface)] px-4 py-3 text-sm shadow-lg md:bottom-6"
        >
          <span className="text-[var(--fg)]">{toast.message}</span>
          {toast.onUndo && (
            <button
              type="button"
              onClick={toast.onUndo}
              className="inline-flex items-center gap-1 rounded-lg bg-[var(--accent-soft)] px-2.5 py-1 text-xs font-semibold text-[var(--accent)] hover:opacity-90 cursor-pointer"
            >
              <RotateCcw className="h-3 w-3" />
              {t.calendar.undo}
            </button>
          )}
          <button
            type="button"
            onClick={() => setToast(null)}
            aria-label={t.common.close}
            className="rounded-lg p-1 text-[var(--fg-muted)] hover:bg-[var(--surface-muted)] hover:text-[var(--fg)] cursor-pointer"
          >
            <X className="h-3.5 w-3.5" />
          </button>
        </div>
      )}
    </div>
  );
}
