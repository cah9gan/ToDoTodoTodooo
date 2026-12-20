import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, CheckCircle2, Plus } from 'lucide-react';
import { api } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { FilterBar } from '../components/FilterBar';
import { TaskCard } from '../components/TaskCard';
import { useToast } from '../components/ToastContext';
import { useI18n } from '../i18n/I18nContext';
import type { CalendarTaskItem, Category, TaskFilterParams, TaskItemStatus } from '../types';
import { formatReadableDate } from '../utils/dates';

interface TodayPageProps {
  categories: Category[];
  onCreateTask: (date?: string) => void;
  onEditTask: (taskId: string) => void;
}

export function TodayPage({ categories, onCreateTask, onEditTask }: TodayPageProps) {
  const { user } = useAuth();
  const { t, locale } = useI18n();
  const { showToast } = useToast();
  const queryClient = useQueryClient();

  const [filters, setFilters] = useState<TaskFilterParams>({
    search: '',
    status: '',
    priority: '',
    categoryId: '',
  });

  const { data, isLoading, error, refetch } = useQuery({
    queryKey: ['today', filters],
    queryFn: () => api.today.get(filters),
  });

  const statusMutation = useMutation({
    mutationFn: ({ item, status }: { item: CalendarTaskItem; status: TaskItemStatus }) =>
      api.tasks.updateStatus(
        item.taskId,
        status,
        item.isRecurring ? item.originalDate ?? item.occurrenceDate : undefined,
      ),
    onSuccess: (_, { item, status }) => {
      void queryClient.invalidateQueries({ queryKey: ['today'] });
      void queryClient.invalidateQueries({ queryKey: ['calendar'] });
      if (item.status !== status) {
        const occ = item.isRecurring ? item.originalDate ?? item.occurrenceDate : undefined;
        showToast({
          message: `${t.task.status}: ${t.status[status]}`,
          kind: 'success',
          onUndo: () => {
            void api.tasks.updateStatus(item.taskId, item.status, occ).then(() => {
              void queryClient.invalidateQueries({ queryKey: ['today'] });
              void queryClient.invalidateQueries({ queryKey: ['calendar'] });
            });
          },
        });
      }
    },
  });

  const toggleSubtaskMutation = useMutation({
    mutationFn: ({ item, subtaskId }: { item: CalendarTaskItem; subtaskId: string }) =>
      api.subtasks.toggle(
        item.taskId,
        subtaskId,
        item.isRecurring ? item.originalDate ?? item.occurrenceDate : undefined,
      ),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['today'] });
      void queryClient.invalidateQueries({ queryKey: ['calendar'] });
    },
  });

  const overdueItems = data?.items.filter((i) => i.isOverdue) ?? [];
  const todayItems = data?.items.filter((i) => !i.isOverdue) ?? [];
  const timeZoneId = data?.timeZoneId ?? user?.timeZoneId ?? 'UTC';

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight">{t.today.title}</h1>
          <p className="mt-1 text-sm text-[var(--fg-muted)]">
            {data
              ? formatReadableDate(data.localDate, locale, {
                  weekday: 'long',
                  day: 'numeric',
                  month: 'long',
                })
              : '…'}{' '}
            · {timeZoneId}
          </p>
        </div>

        <button
          type="button"
          onClick={() => onCreateTask(data?.localDate)}
          className="inline-flex items-center justify-center gap-2 rounded-xl bg-[var(--accent)] px-4 py-2 text-sm font-medium text-white shadow-sm transition-colors hover:bg-[var(--accent-hover)] cursor-pointer"
        >
          <Plus className="h-4 w-4" />
          {t.nav.newTask}
        </button>
      </div>

      {/* Stats */}
      {data && (
        <div className="grid grid-cols-3 gap-3">
          <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-4">
            <p className="text-xs text-[var(--fg-muted)]">{t.today.statsTotal}</p>
            <p className="mt-1 text-2xl font-semibold">{data.totalCount}</p>
          </div>
          <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-4">
            <p className="text-xs text-[var(--fg-muted)]">{t.today.statsOverdue}</p>
            <p className={`mt-1 text-2xl font-semibold ${data.overdueCount > 0 ? 'text-[var(--danger)]' : ''}`}>
              {data.overdueCount}
            </p>
          </div>
          <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-4">
            <p className="text-xs text-[var(--fg-muted)]">{t.today.statsConflicts}</p>
            <p className={`mt-1 text-2xl font-semibold ${data.conflictCount > 0 ? 'text-[var(--warning)]' : ''}`}>
              {data.conflictCount}
            </p>
          </div>
        </div>
      )}

      <FilterBar filters={filters} categories={categories} onChange={setFilters} />

      {isLoading && <p className="py-10 text-center text-sm text-[var(--fg-muted)]">{t.common.loading}</p>}

      {error && (
        <div className="flex items-center justify-between rounded-2xl bg-[var(--danger-soft)] px-4 py-3 text-sm text-[var(--danger)]">
          <span>{t.common.error}</span>
          <button
            type="button"
            onClick={() => void refetch()}
            className="font-medium underline cursor-pointer"
          >
            {t.common.retry}
          </button>
        </div>
      )}

      {data && data.items.length === 0 && (
        <div className="flex flex-col items-center justify-center rounded-3xl border border-dashed border-[var(--border)] bg-[var(--surface)] px-6 py-16 text-center">
          <div className="flex h-12 w-12 items-center justify-center rounded-2xl bg-[var(--success-soft)] text-[var(--success)]">
            <CheckCircle2 className="h-6 w-6" />
          </div>
          <h2 className="mt-4 text-base font-semibold">{t.today.emptyTitle}</h2>
          <p className="mt-1 text-sm text-[var(--fg-muted)]">{t.today.emptySubtitle}</p>
        </div>
      )}

      {overdueItems.length > 0 && (
        <section className="space-y-3">
          <div className="flex items-center gap-2">
            <AlertTriangle className="h-4 w-4 text-[var(--danger)]" />
            <h2 className="text-sm font-semibold text-[var(--danger)]">{t.today.overdueSection}</h2>
            <span className="text-xs text-[var(--fg-muted)]">— {t.today.overdueHint}</span>
          </div>
          <div className="space-y-2.5">
            {overdueItems.map((item) => (
              <TaskCard
                key={`${item.taskId}-${item.occurrenceDate}`}
                item={item}
                timeZoneId={timeZoneId}
                onEdit={(i) => onEditTask(i.taskId)}
                onStatusChange={(i, status) => statusMutation.mutate({ item: i, status })}
                onToggleSubtask={(it, subtaskId) => toggleSubtaskMutation.mutate({ item: it, subtaskId })}
              />
            ))}
          </div>
        </section>
      )}

      {todayItems.length > 0 && (
        <section className="space-y-3">
          <h2 className="text-sm font-semibold text-[var(--fg-muted)]">{t.today.todaySection}</h2>
          <div className="space-y-2.5">
            {todayItems.map((item) => (
              <TaskCard
                key={`${item.taskId}-${item.occurrenceDate}`}
                item={item}
                timeZoneId={timeZoneId}
                onEdit={(i) => onEditTask(i.taskId)}
                onStatusChange={(i, status) => statusMutation.mutate({ item: i, status })}
                onToggleSubtask={(it, subtaskId) => toggleSubtaskMutation.mutate({ item: it, subtaskId })}
              />
            ))}
          </div>
        </section>
      )}
    </div>
  );
}
