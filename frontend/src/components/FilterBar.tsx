import { RotateCcw, Search } from 'lucide-react';
import { useI18n } from '../i18n/I18nContext';
import type { Category, TaskFilterParams, TaskItemStatus, TaskPriority } from '../types';

const STATUSES: TaskItemStatus[] = ['NotStarted', 'InProgress', 'Postponed', 'Completed', 'Cancelled'];
const PRIORITIES: TaskPriority[] = ['High', 'Medium', 'Low'];

interface FilterBarProps {
  filters: TaskFilterParams;
  categories: Category[];
  onChange: (next: TaskFilterParams) => void;
}

export function FilterBar({ filters, categories, onChange }: FilterBarProps) {
  const { t } = useI18n();
  const hasAny = Boolean(filters.search || filters.status || filters.priority || filters.categoryId);

  const selectCls =
    'h-9 rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 text-sm text-[var(--fg)] focus:border-[var(--accent)] focus:outline-none';

  return (
    <div className="flex flex-wrap items-center gap-2">
      <div className="relative min-w-[200px] flex-1">
        <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[var(--fg-muted)]" />
        <input
          type="text"
          value={filters.search ?? ''}
          onChange={(e) => onChange({ ...filters, search: e.target.value })}
          placeholder={t.filters.searchPlaceholder}
          className="h-9 w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] pl-9 pr-3 text-sm text-[var(--fg)] placeholder:text-[var(--fg-muted)] focus:border-[var(--accent)] focus:outline-none"
        />
      </div>

      <select
        value={filters.status ?? ''}
        onChange={(e) => onChange({ ...filters, status: e.target.value as TaskItemStatus | '' })}
        className={selectCls}
      >
        <option value="">{t.filters.allStatuses}</option>
        {STATUSES.map((s) => (
          <option key={s} value={s}>
            {t.status[s]}
          </option>
        ))}
      </select>

      <select
        value={filters.priority ?? ''}
        onChange={(e) => onChange({ ...filters, priority: e.target.value as TaskPriority | '' })}
        className={selectCls}
      >
        <option value="">{t.filters.allPriorities}</option>
        {PRIORITIES.map((p) => (
          <option key={p} value={p}>
            {t.priority[p]}
          </option>
        ))}
      </select>

      <select
        value={filters.categoryId ?? ''}
        onChange={(e) => onChange({ ...filters, categoryId: e.target.value })}
        className={selectCls}
      >
        <option value="">{t.filters.allCategories}</option>
        {categories.map((c) => (
          <option key={c.id} value={c.id}>
            {c.name}
          </option>
        ))}
      </select>

      {hasAny && (
        <button
          type="button"
          onClick={() => onChange({ search: '', status: '', priority: '', categoryId: '' })}
          className="flex h-9 items-center gap-1.5 rounded-lg border border-[var(--border)] bg-[var(--surface-muted)] px-3 text-xs font-medium text-[var(--fg-muted)] transition-colors hover:text-[var(--fg)] cursor-pointer"
        >
          <RotateCcw className="h-3.5 w-3.5" />
          {t.filters.reset}
        </button>
      )}
    </div>
  );
}
