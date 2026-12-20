import { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  ArrowUpDown,
  Calendar,
  CheckSquare,
  ChevronLeft,
  ChevronRight,
  Clock,
  Pencil,
  Plus,
  Repeat,
  Square,
  Trash2,
} from 'lucide-react';
import { api } from '../api/client';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { FilterBar } from '../components/FilterBar';
import { useToast } from '../components/ToastContext';
import { useI18n } from '../i18n/I18nContext';
import type { Category, TaskFilterParams, TaskItem, TaskItemStatus, TaskPriority } from '../types';
import { formatDateIso, formatReadableDate, formatTimeInZone } from '../utils/dates';

const STATUSES: TaskItemStatus[] = ['NotStarted', 'InProgress', 'Postponed', 'Completed', 'Cancelled'];
const PRIORITY_STYLES: Record<TaskPriority, string> = {
  High: 'bg-rose-500/15 text-rose-600 dark:text-rose-400',
  Medium: 'bg-amber-500/15 text-amber-700 dark:text-amber-400',
  Low: 'bg-slate-500/15 text-slate-600 dark:text-slate-300',
};

interface TasksPageProps {
  categories: Category[];
  timeZoneId: string;
  onCreateTask: () => void;
  onEditTask: (taskId: string) => void;
}

export function TasksPage({ categories, timeZoneId, onCreateTask, onEditTask }: TasksPageProps) {
  const { t, locale } = useI18n();
  const { showToast } = useToast();
  const queryClient = useQueryClient();

  const [filters, setFilters] = useState<TaskFilterParams>({
    search: '',
    status: '',
    priority: '',
    categoryId: '',
    from: '',
    to: '',
    overdueOnly: false,
    sortBy: 'startDate',
    sortDir: 'desc',
    page: 1,
    pageSize: 20,
  });

  const [selectedIds, setSelectedIds] = useState<Set<string>>(new Set());
  const [bulkStatus, setBulkStatus] = useState<TaskItemStatus>('Completed');
  const [bulkDate, setBulkDate] = useState<string>(formatDateIso(new Date()));
  const [confirmBulkDelete, setConfirmBulkDelete] = useState(false);

  const { data, isLoading } = useQuery({
    queryKey: ['tasks', filters],
    queryFn: () => api.tasks.getList(filters),
  });

  const items = useMemo(() => data?.items ?? [], [data]);
  const totalPages = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1;

  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: ['tasks'] });
    void queryClient.invalidateQueries({ queryKey: ['today'] });
    void queryClient.invalidateQueries({ queryKey: ['calendar'] });
    void queryClient.invalidateQueries({ queryKey: ['trash'] });
  };

  const bulkStatusMutation = useMutation({
    mutationFn: () => api.tasks.bulkStatus(Array.from(selectedIds), bulkStatus),
    onSuccess: (res) => {
      setSelectedIds(new Set());
      invalidate();
      showToast({ message: `${t.tasks.bulkDoneToast}: ${res.affectedCount}`, kind: 'success' });
    },
  });

  const bulkMoveMutation = useMutation({
    mutationFn: () => api.tasks.bulkReschedule(Array.from(selectedIds), bulkDate),
    onSuccess: (res) => {
      setSelectedIds(new Set());
      invalidate();
      showToast({ message: `${t.tasks.bulkDoneToast}: ${res.affectedCount}`, kind: 'success' });
    },
  });

  const bulkDeleteMutation = useMutation({
    mutationFn: () => api.tasks.bulkDelete(Array.from(selectedIds)),
    onSuccess: (res) => {
      setSelectedIds(new Set());
      setConfirmBulkDelete(false);
      invalidate();
      showToast({ message: `${t.tasks.bulkDoneToast}: ${res.affectedCount}`, kind: 'info' });
    },
  });

  const toggleSelect = (id: string) => {
    setSelectedIds((prev) => {
      const next = new Set(prev);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
  };

  const allOnPageSelected = items.length > 0 && items.every((i) => selectedIds.has(i.id));
  const toggleSelectAll = () => {
    if (allOnPageSelected) {
      setSelectedIds(new Set());
    } else {
      setSelectedIds(new Set(items.map((i) => i.id)));
    }
  };

  const updateFilters = (patch: Partial<TaskFilterParams>) => {
    setSelectedIds(new Set());
    setFilters((prev) => ({ ...prev, ...patch, page: patch.page ?? 1 }));
  };

  const renderTaskRow = (task: TaskItem) => {
    const selected = selectedIds.has(task.id);
    const isDone = task.status === 'Completed' || task.status === 'Cancelled';
    const color = task.effectiveColorHex ?? 'var(--accent)';

    return (
      <div
        key={task.id}
        className={`flex flex-col gap-3 rounded-2xl border bg-[var(--surface)] p-4 transition-colors sm:flex-row sm:items-center sm:justify-between ${
          selected ? 'border-[var(--accent)] ring-1 ring-[var(--accent)]/40' : 'border-[var(--border)]'
        }`}
        style={{ borderLeftWidth: '4px', borderLeftColor: color }}
      >
        <div className="flex min-w-0 flex-1 items-start gap-3">
          <button
            type="button"
            onClick={() => toggleSelect(task.id)}
            aria-label={task.title}
            className="mt-0.5 shrink-0 text-[var(--fg-muted)] hover:text-[var(--accent)] cursor-pointer"
          >
            {selected ? (
              <CheckSquare className="h-4.5 w-4.5 text-[var(--accent)]" />
            ) : (
              <Square className="h-4.5 w-4.5" />
            )}
          </button>

          <div className="min-w-0 flex-1 space-y-1.5">
            <div className="flex flex-wrap items-center gap-2">
              <button
                type="button"
                onClick={() => onEditTask(task.id)}
                className={`truncate text-left text-sm font-semibold hover:text-[var(--accent)] cursor-pointer ${
                  isDone ? 'text-[var(--fg-muted)] line-through' : 'text-[var(--fg)]'
                }`}
              >
                {task.title}
              </button>
              <span className={`rounded-full px-2 py-0.5 text-[11px] font-medium ${PRIORITY_STYLES[task.priority]}`}>
                {t.priority[task.priority]}
              </span>
              {task.category && (
                <span
                  className="inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-[11px] font-medium"
                  style={{ backgroundColor: `${task.category.colorHex}20`, color: task.category.colorHex }}
                >
                  <span className="h-1.5 w-1.5 rounded-full" style={{ backgroundColor: task.category.colorHex }} />
                  {task.category.name}
                </span>
              )}
              {task.recurrence && (
                <span className="inline-flex items-center gap-1 rounded-full bg-[var(--accent-soft)] px-2 py-0.5 text-[11px] font-medium text-[var(--accent)]">
                  <Repeat className="h-3 w-3" />
                  {t.recurrence[task.recurrence.frequency]}
                </span>
              )}
            </div>

            <div className="flex flex-wrap items-center gap-3 text-xs text-[var(--fg-muted)]">
              <span className="inline-flex items-center gap-1">
                <Calendar className="h-3.5 w-3.5" />
                {formatReadableDate(task.startDate, locale)}
              </span>
              <span className="inline-flex items-center gap-1">
                <Clock className="h-3.5 w-3.5" />
                {task.isAllDay || !task.startAtUtc || !task.endAtUtc
                  ? t.today.allDay
                  : `${formatTimeInZone(task.startAtUtc, timeZoneId, locale)} – ${formatTimeInZone(
                      task.endAtUtc,
                      timeZoneId,
                      locale,
                    )}`}
              </span>
              <span className="rounded-md bg-[var(--surface-muted)] px-2 py-0.5 text-[11px] font-medium">
                {t.status[task.status]}
              </span>
            </div>
          </div>
        </div>

        <button
          type="button"
          onClick={() => onEditTask(task.id)}
          className="inline-flex h-8 w-8 shrink-0 items-center justify-center self-end rounded-lg border border-[var(--border)] bg-[var(--surface)] text-[var(--fg-muted)] hover:bg-[var(--surface-muted)] hover:text-[var(--fg)] sm:self-center cursor-pointer"
        >
          <Pencil className="h-3.5 w-3.5" />
        </button>
      </div>
    );
  };

  return (
    <div className="space-y-5">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight">{t.tasks.title}</h1>
          <p className="mt-1 text-sm text-[var(--fg-muted)]">{t.tasks.subtitle}</p>
        </div>
        <button
          type="button"
          onClick={onCreateTask}
          className="inline-flex items-center justify-center gap-2 rounded-xl bg-[var(--accent)] px-4 py-2 text-sm font-medium text-white shadow-sm hover:bg-[var(--accent-hover)] cursor-pointer"
        >
          <Plus className="h-4 w-4" />
          {t.nav.newTask}
        </button>
      </div>

      <FilterBar
        filters={filters}
        categories={categories}
        onChange={(next) => updateFilters(next)}
      />

      {/* Extended filters: date range, overdueOnly, sort */}
      <div className="flex flex-wrap items-center gap-3 rounded-2xl border border-[var(--border)] bg-[var(--surface)] px-4 py-3 text-xs">
        <label className="flex items-center gap-1.5 text-[var(--fg-muted)]">
          <span>{t.tasks.fromDate}</span>
          <input
            type="date"
            value={filters.from ?? ''}
            onChange={(e) => updateFilters({ from: e.target.value })}
            className="rounded-lg border border-[var(--border)] bg-[var(--surface-muted)] px-2 py-1 text-xs text-[var(--fg)]"
          />
        </label>
        <label className="flex items-center gap-1.5 text-[var(--fg-muted)]">
          <span>{t.tasks.toDate}</span>
          <input
            type="date"
            value={filters.to ?? ''}
            onChange={(e) => updateFilters({ to: e.target.value })}
            className="rounded-lg border border-[var(--border)] bg-[var(--surface-muted)] px-2 py-1 text-xs text-[var(--fg)]"
          />
        </label>
        <label className="flex items-center gap-2 font-medium text-[var(--fg)] cursor-pointer">
          <input
            type="checkbox"
            checked={Boolean(filters.overdueOnly)}
            onChange={(e) => updateFilters({ overdueOnly: e.target.checked })}
            className="h-3.5 w-3.5 rounded accent-[var(--accent)]"
          />
          {t.tasks.overdueOnly}
        </label>

        <div className="ml-auto flex items-center gap-2">
          <span className="text-[var(--fg-muted)]">{t.tasks.sortBy}</span>
          <select
            value={filters.sortBy}
            onChange={(e) => updateFilters({ sortBy: e.target.value as TaskFilterParams['sortBy'] })}
            className="rounded-lg border border-[var(--border)] bg-[var(--surface-muted)] px-2.5 py-1 text-xs text-[var(--fg)]"
          >
            <option value="startDate">{t.tasks.sortStartDate}</option>
            <option value="priority">{t.tasks.sortPriority}</option>
            <option value="createdAt">{t.tasks.sortCreatedAt}</option>
            <option value="updatedAt">{t.tasks.sortUpdatedAt}</option>
            <option value="title">{t.tasks.sortTitle}</option>
          </select>
          <button
            type="button"
            onClick={() => updateFilters({ sortDir: filters.sortDir === 'asc' ? 'desc' : 'asc' })}
            className="inline-flex h-7 w-7 items-center justify-center rounded-lg border border-[var(--border)] bg-[var(--surface-muted)] text-[var(--fg)] hover:bg-[var(--accent-soft)] cursor-pointer"
            title={filters.sortDir === 'asc' ? 'ASC' : 'DESC'}
          >
            <ArrowUpDown className="h-3.5 w-3.5" />
          </button>
        </div>
      </div>

      {/* Bulk actions bar */}
      {selectedIds.size > 0 && (
        <div className="flex flex-wrap items-center gap-3 rounded-2xl border border-[var(--accent)]/40 bg-[var(--accent-soft)] px-4 py-3 text-xs">
          <span className="font-semibold text-[var(--accent)]">
            {t.tasks.selectedCount}: {selectedIds.size}
          </span>

          <div className="flex items-center gap-1.5">
            <select
              value={bulkStatus}
              onChange={(e) => setBulkStatus(e.target.value as TaskItemStatus)}
              className="rounded-lg border border-[var(--border)] bg-[var(--surface)] px-2 py-1.5 text-xs text-[var(--fg)]"
            >
              {STATUSES.map((s) => (
                <option key={s} value={s}>
                  {t.status[s]}
                </option>
              ))}
            </select>
            <button
              type="button"
              disabled={bulkStatusMutation.isPending}
              onClick={() => bulkStatusMutation.mutate()}
              className="rounded-lg bg-[var(--accent)] px-3 py-1.5 font-medium text-white hover:bg-[var(--accent-hover)] cursor-pointer"
            >
              {t.tasks.bulkStatus}
            </button>
          </div>

          <div className="flex items-center gap-1.5">
            <input
              type="date"
              value={bulkDate}
              onChange={(e) => setBulkDate(e.target.value)}
              className="rounded-lg border border-[var(--border)] bg-[var(--surface)] px-2 py-1.5 text-xs text-[var(--fg)]"
            />
            <button
              type="button"
              disabled={bulkMoveMutation.isPending || !bulkDate}
              onClick={() => bulkMoveMutation.mutate()}
              className="rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-1.5 font-medium text-[var(--fg)] hover:bg-[var(--surface-muted)] cursor-pointer"
            >
              {t.tasks.bulkMove}
            </button>
          </div>

          <button
            type="button"
            onClick={() => setConfirmBulkDelete(true)}
            className="ml-auto inline-flex items-center gap-1 rounded-lg bg-[var(--danger-soft)] px-3 py-1.5 font-semibold text-[var(--danger)] hover:opacity-90 cursor-pointer"
          >
            <Trash2 className="h-3.5 w-3.5" />
            {t.tasks.bulkDelete}
          </button>
        </div>
      )}

      {items.length > 0 && (
        <div className="flex items-center justify-between px-1 text-xs text-[var(--fg-muted)]">
          <button
            type="button"
            onClick={toggleSelectAll}
            className="inline-flex items-center gap-1.5 font-medium hover:text-[var(--fg)] cursor-pointer"
          >
            {allOnPageSelected ? (
              <CheckSquare className="h-4 w-4 text-[var(--accent)]" />
            ) : (
              <Square className="h-4 w-4" />
            )}
            {t.tasks.selectAll}
          </button>
          <span>{data?.totalCount ?? 0}</span>
        </div>
      )}

      {isLoading && (
        <div className="space-y-2.5">
          <div className="skeleton h-18 rounded-2xl" />
          <div className="skeleton h-18 rounded-2xl" />
          <div className="skeleton h-18 rounded-2xl" />
        </div>
      )}

      {!isLoading && items.length === 0 && (
        <div className="rounded-3xl border border-dashed border-[var(--border)] bg-[var(--surface)] px-6 py-16 text-center text-sm text-[var(--fg-muted)]">
          {t.tasks.empty}
        </div>
      )}

      {!isLoading && items.length > 0 && (
        <div className="space-y-2.5">{items.map(renderTaskRow)}</div>
      )}

      {/* Pagination */}
      {totalPages > 1 && (
        <div className="flex items-center justify-center gap-3 pt-2">
          <button
            type="button"
            disabled={(filters.page ?? 1) <= 1}
            onClick={() => updateFilters({ page: (filters.page ?? 1) - 1 })}
            className="inline-flex items-center gap-1 rounded-xl border border-[var(--border)] bg-[var(--surface)] px-3 py-1.5 text-xs font-medium disabled:opacity-40 cursor-pointer"
          >
            <ChevronLeft className="h-3.5 w-3.5" />
            {t.tasks.prevPage}
          </button>
          <span className="text-xs text-[var(--fg-muted)]">
            {filters.page ?? 1} {t.tasks.pageOf} {totalPages}
          </span>
          <button
            type="button"
            disabled={(filters.page ?? 1) >= totalPages}
            onClick={() => updateFilters({ page: (filters.page ?? 1) + 1 })}
            className="inline-flex items-center gap-1 rounded-xl border border-[var(--border)] bg-[var(--surface)] px-3 py-1.5 text-xs font-medium disabled:opacity-40 cursor-pointer"
          >
            {t.tasks.nextPage}
            <ChevronRight className="h-3.5 w-3.5" />
          </button>
        </div>
      )}

      <ConfirmDialog
        open={confirmBulkDelete}
        title={t.tasks.bulkDelete}
        description={t.tasks.bulkDeleteConfirm}
        confirmLabel={t.tasks.bulkDelete}
        busy={bulkDeleteMutation.isPending}
        onCancel={() => setConfirmBulkDelete(false)}
        onConfirm={() => bulkDeleteMutation.mutate()}
      />
    </div>
  );
}
