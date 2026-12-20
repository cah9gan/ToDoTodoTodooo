import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { RotateCcw, Trash2 } from 'lucide-react';
import { api } from '../api/client';
import { useI18n } from '../i18n/I18nContext';
import { localeIntlTags } from '../i18n/translations';

export function TrashPage() {
  const { t, locale } = useI18n();
  const queryClient = useQueryClient();

  const { data: items, isLoading } = useQuery({
    queryKey: ['trash'],
    queryFn: () => api.tasks.getTrash(),
  });

  const restoreMutation = useMutation({
    mutationFn: (id: string) => api.tasks.restore(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['trash'] });
      void queryClient.invalidateQueries({ queryKey: ['today'] });
      void queryClient.invalidateQueries({ queryKey: ['calendar'] });
    },
  });

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-semibold tracking-tight">{t.trash.title}</h1>
        <p className="mt-1 text-sm text-[var(--fg-muted)]">{t.trash.subtitle}</p>
      </div>

      {isLoading && <p className="py-10 text-center text-sm text-[var(--fg-muted)]">{t.common.loading}</p>}

      {!isLoading && (!items || items.length === 0) && (
        <div className="flex flex-col items-center justify-center rounded-3xl border border-dashed border-[var(--border)] bg-[var(--surface)] px-6 py-16 text-center">
          <div className="flex h-12 w-12 items-center justify-center rounded-2xl bg-[var(--surface-muted)] text-[var(--fg-muted)]">
            <Trash2 className="h-6 w-6" />
          </div>
          <p className="mt-4 text-sm font-medium text-[var(--fg-muted)]">{t.trash.empty}</p>
        </div>
      )}

      <div className="space-y-2.5">
        {items?.map((task) => (
          <div
            key={task.id}
            className="flex flex-col gap-3 rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-4 sm:flex-row sm:items-center sm:justify-between"
          >
            <div className="min-w-0">
              <p className="truncate text-sm font-medium text-[var(--fg-muted)] line-through">{task.title}</p>
              <p className="mt-0.5 text-xs text-[var(--fg-muted)]">
                {task.deletedAtUtc
                  ? `${t.trash.deletedAt}: ${new Intl.DateTimeFormat(localeIntlTags[locale], {
                      dateStyle: 'medium',
                      timeStyle: 'short',
                    }).format(new Date(task.deletedAtUtc))}`
                  : ''}
              </p>
            </div>
            <button
              type="button"
              disabled={restoreMutation.isPending}
              onClick={() => restoreMutation.mutate(task.id)}
              className="inline-flex shrink-0 items-center justify-center gap-1.5 rounded-xl border border-[var(--border)] bg-[var(--surface-muted)] px-3.5 py-2 text-xs font-medium text-[var(--fg)] hover:bg-[var(--accent-soft)] hover:text-[var(--accent)] cursor-pointer"
            >
              <RotateCcw className="h-3.5 w-3.5" />
              {t.trash.restore}
            </button>
          </div>
        ))}
      </div>
    </div>
  );
}
