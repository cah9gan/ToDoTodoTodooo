import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { RotateCcw, Trash2 } from 'lucide-react';
import { api } from '../api/client';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { useToast } from '../components/ToastContext';
import { useI18n } from '../i18n/I18nContext';
import { localeIntlTags } from '../i18n/translations';

export function TrashPage() {
  const { t, locale } = useI18n();
  const { showToast } = useToast();
  const queryClient = useQueryClient();

  const [pendingDeleteId, setPendingDeleteId] = useState<string | null>(null);
  const [confirmPurgeAll, setConfirmPurgeAll] = useState(false);

  const { data: items, isLoading } = useQuery({
    queryKey: ['trash'],
    queryFn: () => api.tasks.getTrash(),
  });

  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: ['trash'] });
    void queryClient.invalidateQueries({ queryKey: ['today'] });
    void queryClient.invalidateQueries({ queryKey: ['calendar'] });
    void queryClient.invalidateQueries({ queryKey: ['tasks'] });
  };

  const restoreMutation = useMutation({
    mutationFn: (id: string) => api.tasks.restore(id),
    onSuccess: invalidate,
  });

  const permanentDeleteMutation = useMutation({
    mutationFn: (id: string) => api.tasks.permanentDelete(id),
    onSuccess: () => {
      setPendingDeleteId(null);
      invalidate();
      showToast({ message: t.common.delete, kind: 'success' });
    },
  });

  const purgeTrashMutation = useMutation({
    mutationFn: () => api.tasks.purgeTrash(),
    onSuccess: () => {
      setConfirmPurgeAll(false);
      invalidate();
      showToast({ message: t.trash.purgedToast, kind: 'success' });
    },
  });

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight">{t.trash.title}</h1>
          <p className="mt-1 text-sm text-[var(--fg-muted)]">{t.trash.subtitle}</p>
        </div>
        {items && items.length > 0 && (
          <button
            type="button"
            onClick={() => setConfirmPurgeAll(true)}
            className="inline-flex items-center gap-1.5 rounded-xl bg-[var(--danger-soft)] px-4 py-2 text-xs font-semibold text-[var(--danger)] hover:opacity-90 cursor-pointer"
          >
            <Trash2 className="h-3.5 w-3.5" />
            {t.trash.emptyTrash}
          </button>
        )}
      </div>

      {isLoading && (
        <div className="space-y-2.5">
          <div className="skeleton h-16 rounded-2xl" />
          <div className="skeleton h-16 rounded-2xl" />
        </div>
      )}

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
            <div className="flex shrink-0 items-center gap-2">
              <button
                type="button"
                disabled={restoreMutation.isPending}
                onClick={() => restoreMutation.mutate(task.id)}
                className="inline-flex items-center justify-center gap-1.5 rounded-xl border border-[var(--border)] bg-[var(--surface-muted)] px-3.5 py-2 text-xs font-medium text-[var(--fg)] hover:bg-[var(--accent-soft)] hover:text-[var(--accent)] cursor-pointer"
              >
                <RotateCcw className="h-3.5 w-3.5" />
                {t.trash.restore}
              </button>
              <button
                type="button"
                onClick={() => setPendingDeleteId(task.id)}
                className="inline-flex items-center justify-center gap-1.5 rounded-xl px-3 py-2 text-xs font-medium text-[var(--danger)] hover:bg-[var(--danger-soft)] cursor-pointer"
              >
                <Trash2 className="h-3.5 w-3.5" />
                {t.trash.deletePermanent}
              </button>
            </div>
          </div>
        ))}
      </div>

      <ConfirmDialog
        open={Boolean(pendingDeleteId)}
        title={t.trash.deletePermanent}
        description={t.trash.deletePermanentConfirm}
        confirmLabel={t.trash.deletePermanent}
        busy={permanentDeleteMutation.isPending}
        onCancel={() => setPendingDeleteId(null)}
        onConfirm={() => {
          if (pendingDeleteId) permanentDeleteMutation.mutate(pendingDeleteId);
        }}
      />

      <ConfirmDialog
        open={confirmPurgeAll}
        title={t.trash.emptyTrash}
        description={t.trash.emptyTrashConfirm}
        confirmLabel={t.trash.emptyTrash}
        busy={purgeTrashMutation.isPending}
        onCancel={() => setConfirmPurgeAll(false)}
        onConfirm={() => purgeTrashMutation.mutate()}
      />
    </div>
  );
}
