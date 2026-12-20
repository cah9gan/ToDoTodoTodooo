import { useState } from 'react';
import {
  AlertTriangle,
  ChevronDown,
  ChevronRight,
  Clock,
  Pencil,
  Repeat,
  Square,
  CheckSquare,
} from 'lucide-react';
import { useI18n } from '../i18n/I18nContext';
import type { CalendarTaskItem, TaskItemStatus, TaskPriority } from '../types';
import { formatReadableDate, formatTimeInZone } from '../utils/dates';

const STATUSES: TaskItemStatus[] = ['NotStarted', 'InProgress', 'Postponed', 'Completed', 'Cancelled'];

const PRIORITY_STYLES: Record<TaskPriority, string> = {
  High: 'bg-rose-500/15 text-rose-600 dark:text-rose-400',
  Medium: 'bg-amber-500/15 text-amber-700 dark:text-amber-400',
  Low: 'bg-slate-500/15 text-slate-600 dark:text-slate-300',
};

interface TaskCardProps {
  item: CalendarTaskItem;
  timeZoneId: string;
  onEdit: (item: CalendarTaskItem) => void;
  onStatusChange: (item: CalendarTaskItem, status: TaskItemStatus) => void;
  onToggleSubtask: (item: CalendarTaskItem, subtaskId: string) => void;
}

export function TaskCard({
  item,
  timeZoneId,
  onEdit,
  onStatusChange,
  onToggleSubtask,
}: TaskCardProps) {
  const { t, locale } = useI18n();
  const [expanded, setExpanded] = useState(false);

  const isCompleted = item.status === 'Completed';
  const isCancelled = item.status === 'Cancelled';
  const doneCount = item.subtasks.filter((s) => s.isCompleted).length;
  const accentColor = item.effectiveColorHex ?? 'var(--accent)';

  return (
    <div
      className="group relative overflow-hidden rounded-2xl border border-[var(--border)] bg-[var(--surface)] transition-all hover:shadow-sm"
      style={{ borderLeftWidth: '4px', borderLeftColor: accentColor }}
    >
      <div className="flex flex-col gap-3 p-4 sm:flex-row sm:items-start sm:justify-between">
        <div className="min-w-0 flex-1 space-y-2">
          <div className="flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={() => onEdit(item)}
              className={`text-left text-sm font-semibold transition-colors hover:text-[var(--accent)] cursor-pointer ${
                isCompleted || isCancelled ? 'text-[var(--fg-muted)] line-through' : 'text-[var(--fg)]'
              }`}
            >
              {item.title}
            </button>

            <span className={`rounded-full px-2 py-0.5 text-[11px] font-medium ${PRIORITY_STYLES[item.priority]}`}>
              {t.priority[item.priority]}
            </span>

            {item.category && (
              <span
                className="inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-[11px] font-medium"
                style={{
                  backgroundColor: `${item.category.colorHex}20`,
                  color: item.category.colorHex,
                }}
              >
                <span
                  className="h-1.5 w-1.5 rounded-full"
                  style={{ backgroundColor: item.category.colorHex }}
                />
                {item.category.name}
              </span>
            )}

            {item.isRecurring && (
              <span className="inline-flex items-center gap-1 rounded-full bg-[var(--accent-soft)] px-2 py-0.5 text-[11px] font-medium text-[var(--accent)]">
                <Repeat className="h-3 w-3" />
                {t.recurrence.recurringBadge}
              </span>
            )}

            {item.isOverdue && item.originalDate && (
              <span className="inline-flex items-center gap-1 rounded-full bg-[var(--danger-soft)] px-2 py-0.5 text-[11px] font-medium text-[var(--danger)]">
                <AlertTriangle className="h-3 w-3" />
                {t.today.fromDate} {formatReadableDate(item.originalDate, locale)}
              </span>
            )}

            {item.hasConflict && (
              <span className="inline-flex items-center gap-1 rounded-full bg-[var(--warning-soft)] px-2 py-0.5 text-[11px] font-medium text-[var(--warning)]">
                <AlertTriangle className="h-3 w-3" />
                {t.today.conflictBadge}
              </span>
            )}
          </div>

          {item.description && (
            <p className="line-clamp-2 text-xs text-[var(--fg-muted)]">{item.description}</p>
          )}

          <div className="flex flex-wrap items-center gap-3 text-xs text-[var(--fg-muted)]">
            <span className="inline-flex items-center gap-1">
              <Clock className="h-3.5 w-3.5" />
              {item.isAllDay || !item.startAtUtc || !item.endAtUtc
                ? t.today.allDay
                : `${formatTimeInZone(item.startAtUtc, timeZoneId, locale)} – ${formatTimeInZone(item.endAtUtc, timeZoneId, locale)}`}
            </span>

            {item.subtasks.length > 0 && (
              <button
                type="button"
                onClick={() => setExpanded((prev) => !prev)}
                className="inline-flex items-center gap-1 rounded-md px-1.5 py-0.5 font-medium transition-colors hover:bg-[var(--surface-muted)] hover:text-[var(--fg)] cursor-pointer"
              >
                {expanded ? <ChevronDown className="h-3.5 w-3.5" /> : <ChevronRight className="h-3.5 w-3.5" />}
                {doneCount}/{item.subtasks.length} {t.common.subtasksDone}
              </button>
            )}
          </div>
        </div>

        <div className="flex shrink-0 items-center gap-2">
          <select
            value={item.status}
            onChange={(e) => onStatusChange(item, e.target.value as TaskItemStatus)}
            aria-label={t.task.status}
            className="h-8 rounded-lg border border-[var(--border)] bg-[var(--surface-muted)] px-2.5 text-xs font-medium text-[var(--fg)] focus:border-[var(--accent)] focus:outline-none cursor-pointer"
          >
            {STATUSES.map((s) => (
              <option key={s} value={s}>
                {t.status[s]}
              </option>
            ))}
          </select>

          <button
            type="button"
            onClick={() => onEdit(item)}
            title={t.common.edit}
            aria-label={t.common.edit}
            className="flex h-8 w-8 items-center justify-center rounded-lg border border-[var(--border)] bg-[var(--surface)] text-[var(--fg-muted)] transition-colors hover:bg-[var(--surface-muted)] hover:text-[var(--fg)] cursor-pointer"
          >
            <Pencil className="h-3.5 w-3.5" />
          </button>
        </div>
      </div>

      {expanded && item.subtasks.length > 0 && (
        <div className="space-y-1.5 border-t border-[var(--border)] bg-[var(--surface-muted)]/50 px-4 py-3">
          {item.subtasks.map((sub) => (
            <button
              key={sub.id}
              type="button"
              onClick={() => onToggleSubtask(item, sub.id)}
              className="flex w-full items-center gap-2 rounded-lg px-2 py-1 text-left text-xs transition-colors hover:bg-[var(--surface)] cursor-pointer"
            >
              {sub.isCompleted ? (
                <CheckSquare className="h-4 w-4 shrink-0 text-[var(--success)]" />
              ) : (
                <Square className="h-4 w-4 shrink-0 text-[var(--fg-muted)]" />
              )}
              <span className={sub.isCompleted ? 'text-[var(--fg-muted)] line-through' : 'text-[var(--fg)]'}>
                {sub.title}
              </span>
            </button>
          ))}
        </div>
      )}
    </div>
  );
}
