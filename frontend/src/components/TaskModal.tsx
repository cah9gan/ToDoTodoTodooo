import { useEffect, useState, type FormEvent } from 'react';
import { ArrowDown, ArrowUp, Bell, CheckSquare, Plus, Square, Trash2, X } from 'lucide-react';
import { api, ApiError } from '../api/client';
import { ConfirmDialog } from './ConfirmDialog';
import { useToast } from './ToastContext';
import { useI18n } from '../i18n/I18nContext';
import type {
  Category,
  DayOfWeekName,
  RecurrenceFrequency,
  RecurrenceRule,
  Reminder,
  ReminderChannel,
  Subtask,
  TaskItem,
  TaskItemStatus,
  TaskPriority,
} from '../types';
import {
  formatDateIso,
  getDateInputInZone,
  localDateTimeToUtcIso,
  toLocalTimeInput,
  WEEK_DAYS_ORDERED,
} from '../utils/dates';

const STATUSES: TaskItemStatus[] = ['NotStarted', 'InProgress', 'Postponed', 'Completed', 'Cancelled'];
const PRIORITIES: TaskPriority[] = ['Low', 'Medium', 'High'];
const FREQUENCIES: RecurrenceFrequency[] = ['Daily', 'Weekdays', 'Weekly', 'Monthly', 'Yearly'];
const PRESET_COLORS = ['#4F46E5', '#3B82F6', '#0EA5E9', '#10B981', '#F59E0B', '#EF4444', '#EC4899', '#8B5CF6'];

export interface TaskModalProps {
  open: boolean;
  taskId: string | null;
  defaultDate?: string;
  defaultStartTime?: string;
  defaultEndTime?: string;
  timeZoneId: string;
  categories: Category[];
  onClose: () => void;
  onSaved: () => void;
}

export function TaskModal({
  open,
  taskId,
  defaultDate,
  defaultStartTime,
  defaultEndTime,
  timeZoneId,
  categories,
  onClose,
  onSaved,
}: TaskModalProps) {
  const { t } = useI18n();
  const { showToast } = useToast();
  const isEditing = Boolean(taskId);

  const [loadingTask, setLoadingTask] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [confirmDeleteOpen, setConfirmDeleteOpen] = useState(false);

  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [isAllDay, setIsAllDay] = useState(true);
  const [date, setDate] = useState(defaultDate ?? formatDateIso(new Date()));
  const [startTime, setStartTime] = useState('09:00');
  const [endTime, setEndTime] = useState('10:00');
  const [status, setStatus] = useState<TaskItemStatus>('NotStarted');
  const [priority, setPriority] = useState<TaskPriority>('Medium');
  const [categoryId, setCategoryId] = useState('');
  const [useCustomColor, setUseCustomColor] = useState(false);
  const [colorHex, setColorHex] = useState('#4F46E5');

  const [frequency, setFrequency] = useState<RecurrenceFrequency | ''>('');
  const [interval, setInterval] = useState(1);
  const [daysOfWeek, setDaysOfWeek] = useState<DayOfWeekName[]>(['Monday', 'Wednesday', 'Friday']);
  const [endDate, setEndDate] = useState('');
  const [maxOccurrences, setMaxOccurrences] = useState('');

  const [draftSubtasks, setDraftSubtasks] = useState<string[]>([]);
  const [existingSubtasks, setExistingSubtasks] = useState<Subtask[]>([]);
  const [newSubtaskTitle, setNewSubtaskTitle] = useState('');

  const [reminders, setReminders] = useState<Reminder[]>([]);
  const [newReminderChannel, setNewReminderChannel] = useState<ReminderChannel>('Email');
  const [newReminderOffset, setNewReminderOffset] = useState(15);
  const [newReminderTime, setNewReminderTime] = useState('09:00');

  useEffect(() => {
    if (!open) return;
    setError(null);
    setNewSubtaskTitle('');

    if (!taskId) {
      setTitle('');
      setDescription('');
      if (defaultStartTime) {
        const [hh, mm] = defaultStartTime.split(':').map(Number);
        const endTotal = Math.min(23 * 60 + 59, hh * 60 + mm + 60);
        const fallbackEndHm = `${String(Math.floor(endTotal / 60)).padStart(2, '0')}:${String(endTotal % 60).padStart(2, '0')}`;
        setIsAllDay(false);
        setStartTime(defaultStartTime);
        setEndTime(defaultEndTime ?? fallbackEndHm);
      } else {
        setIsAllDay(true);
        setStartTime('09:00');
        setEndTime('10:00');
      }
      setDate(defaultDate ?? formatDateIso(new Date()));
      setStatus('NotStarted');
      setPriority('Medium');
      setCategoryId('');
      setUseCustomColor(false);
      setColorHex('#4F46E5');
      setFrequency('');
      setInterval(1);
      setDaysOfWeek(['Monday', 'Wednesday', 'Friday']);
      setEndDate('');
      setMaxOccurrences('');
      setDraftSubtasks([]);
      setExistingSubtasks([]);
      setReminders([]);
      setConfirmDeleteOpen(false);
      return;
    }

    setLoadingTask(true);
    setConfirmDeleteOpen(false);
    Promise.all([api.tasks.getById(taskId), api.reminders.getByTask(taskId).catch(() => [])])
      .then(([task, loadedReminders]: [TaskItem, Reminder[]]) => {
        setTitle(task.title);
        setReminders(loadedReminders);
        setDescription(task.description ?? '');
        setIsAllDay(task.isAllDay);
        if (task.isAllDay || !task.startAtUtc || !task.endAtUtc) {
          setDate(task.startDate);
          setStartTime('09:00');
          setEndTime('10:00');
        } else {
          setDate(getDateInputInZone(task.startAtUtc, timeZoneId));
          setStartTime(toLocalTimeInput(task.startAtUtc, timeZoneId));
          setEndTime(toLocalTimeInput(task.endAtUtc, timeZoneId));
        }
        setStatus(task.status);
        setPriority(task.priority);
        setCategoryId(task.category?.id ?? '');
        setUseCustomColor(Boolean(task.colorHex));
        setColorHex(task.colorHex ?? task.category?.colorHex ?? '#4F46E5');
        if (task.recurrence) {
          setFrequency(task.recurrence.frequency);
          setInterval(task.recurrence.interval);
          setDaysOfWeek(task.recurrence.daysOfWeek.length ? task.recurrence.daysOfWeek : ['Monday']);
          setEndDate(task.recurrence.endDate ?? '');
          setMaxOccurrences(task.recurrence.maxOccurrences ? String(task.recurrence.maxOccurrences) : '');
        } else {
          setFrequency('');
          setInterval(1);
          setEndDate('');
          setMaxOccurrences('');
        }
        setExistingSubtasks(task.subtasks);
      })
      .catch((err) => {
        setError(err instanceof ApiError ? err.message : t.common.error);
      })
      .finally(() => setLoadingTask(false));
  }, [open, taskId, defaultDate, defaultStartTime, defaultEndTime, timeZoneId, t.common.error]);

  if (!open) return null;

  const toggleDay = (day: DayOfWeekName) => {
    setDaysOfWeek((prev) => (prev.includes(day) ? prev.filter((d) => d !== day) : [...prev, day]));
  };

  const handleAddSubtask = async () => {
    const trimmed = newSubtaskTitle.trim();
    if (!trimmed) return;

    if (!isEditing || !taskId) {
      setDraftSubtasks((prev) => [...prev, trimmed]);
      setNewSubtaskTitle('');
      return;
    }

    try {
      const created = await api.subtasks.create(taskId, trimmed, existingSubtasks.length);
      setExistingSubtasks((prev) => [...prev, created]);
      setNewSubtaskTitle('');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t.common.error);
    }
  };

  const handleToggleExistingSubtask = async (sub: Subtask) => {
    if (!taskId) return;
    try {
      const updated = await api.subtasks.toggle(taskId, sub.id);
      setExistingSubtasks((prev) => prev.map((s) => (s.id === sub.id ? updated : s)));
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t.common.error);
    }
  };

  const handleDeleteExistingSubtask = async (subId: string) => {
    if (!taskId) return;
    try {
      await api.subtasks.delete(taskId, subId);
      setExistingSubtasks((prev) => prev.filter((s) => s.id !== subId));
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t.common.error);
    }
  };

  const handleMoveSubtask = async (index: number, direction: -1 | 1) => {
    const targetIdx = index + direction;
    if (targetIdx < 0 || targetIdx >= existingSubtasks.length || !taskId) return;

    const next = [...existingSubtasks];
    const [moved] = next.splice(index, 1);
    next.splice(targetIdx, 0, moved);
    const withOrder = next.map((s, idx) => ({ ...s, sortOrder: idx }));
    setExistingSubtasks(withOrder);

    try {
      const saved = await api.subtasks.reorder(
        taskId,
        withOrder.map((s) => ({ subtaskId: s.id, sortOrder: s.sortOrder })),
      );
      setExistingSubtasks(saved);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t.common.error);
    }
  };

  const handleAddReminder = async () => {
    if (!taskId) return;
    try {
      const created = await api.reminders.create(taskId, {
        channel: newReminderChannel,
        offsetMinutesBefore: isAllDay ? null : Math.max(0, Number(newReminderOffset) || 0),
        localTimeOfDay: isAllDay ? `${newReminderTime}:00` : null,
        isEnabled: true,
      });
      setReminders((prev) => [...prev, created]);
      showToast({ message: t.reminders.addedToast, kind: 'success' });
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t.common.error);
    }
  };

  const handleDeleteReminder = async (reminderId: string) => {
    if (!taskId) return;
    try {
      await api.reminders.delete(taskId, reminderId);
      setReminders((prev) => prev.filter((r) => r.id !== reminderId));
      showToast({ message: t.reminders.deletedToast, kind: 'info' });
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t.common.error);
    }
  };

  const handleDeleteTask = async () => {
    if (!taskId) return;
    setSaving(true);
    try {
      await api.tasks.delete(taskId);
      const deletedId = taskId;
      setConfirmDeleteOpen(false);
      onSaved();
      onClose();
      showToast({
        message: t.task.delete,
        kind: 'info',
        onUndo: () => {
          void api.tasks.restore(deletedId).then(() => onSaved());
        },
      });
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t.common.error);
    } finally {
      setSaving(false);
    }
  };

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);

    const recurrence: RecurrenceRule | null = frequency
      ? {
          frequency,
          interval: Math.max(1, Number(interval) || 1),
          daysOfWeek: frequency === 'Weekly' ? daysOfWeek : [],
          endDate: endDate || null,
          maxOccurrences: maxOccurrences ? Number(maxOccurrences) : null,
        }
      : null;

    const startAtUtc = isAllDay ? null : localDateTimeToUtcIso(date, startTime, timeZoneId);
    const endAtUtc = isAllDay ? null : localDateTimeToUtcIso(date, endTime, timeZoneId);

    setSaving(true);
    try {
      if (isEditing && taskId) {
        await api.tasks.update(taskId, {
          title: title.trim(),
          description: description.trim() || null,
          isAllDay,
          startDate: isAllDay ? date : null,
          startAtUtc,
          endAtUtc,
          status,
          priority,
          categoryId: categoryId || null,
          colorHex: useCustomColor ? colorHex : null,
          recurrence,
        });
      } else {
        await api.tasks.create({
          title: title.trim(),
          description: description.trim() || null,
          isAllDay,
          startDate: isAllDay ? date : null,
          startAtUtc,
          endAtUtc,
          status,
          priority,
          categoryId: categoryId || null,
          colorHex: useCustomColor ? colorHex : null,
          recurrence,
          subtasks: draftSubtasks.length
            ? draftSubtasks.map((s, idx) => ({ title: s, sortOrder: idx }))
            : null,
        });
      }
      onSaved();
      onClose();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t.common.error);
    } finally {
      setSaving(false);
    }
  };

  const inputCls =
    'w-full rounded-xl border border-[var(--border)] bg-[var(--surface-muted)] px-3 py-2 text-sm text-[var(--fg)] focus:border-[var(--accent)] focus:bg-[var(--surface)] focus:outline-none';
  const labelCls = 'mb-1 block text-xs font-medium text-[var(--fg-muted)]';

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/45 p-4 backdrop-blur-[2px]">
      <div className="flex max-h-[90vh] w-full max-w-xl flex-col overflow-hidden rounded-2xl border border-[var(--border)] bg-[var(--surface)] shadow-xl">
        <div className="flex items-center justify-between border-b border-[var(--border)] px-6 py-4">
          <h2 className="text-base font-semibold">{isEditing ? t.task.editTitle : t.task.createTitle}</h2>
          <button
            type="button"
            onClick={onClose}
            aria-label={t.common.close}
            className="rounded-lg p-1.5 text-[var(--fg-muted)] hover:bg-[var(--surface-muted)] hover:text-[var(--fg)] cursor-pointer"
          >
            <X className="h-4.5 w-4.5" />
          </button>
        </div>

        {loadingTask ? (
          <div className="p-8 text-center text-sm text-[var(--fg-muted)]">{t.task.loading}</div>
        ) : (
          <form onSubmit={handleSubmit} className="flex-1 space-y-4 overflow-y-auto px-6 py-5">
            {error && (
              <div className="rounded-xl bg-[var(--danger-soft)] px-3.5 py-2.5 text-xs font-medium text-[var(--danger)]">
                {error}
              </div>
            )}

            <div>
              <label className={labelCls}>{t.task.title}</label>
              <input
                required
                maxLength={200}
                value={title}
                onChange={(e) => setTitle(e.target.value)}
                placeholder={t.task.titlePlaceholder}
                className={inputCls}
              />
            </div>

            <div>
              <label className={labelCls}>{t.task.description}</label>
              <textarea
                rows={2}
                maxLength={4000}
                value={description}
                onChange={(e) => setDescription(e.target.value)}
                placeholder={t.task.descriptionPlaceholder}
                className={inputCls}
              />
            </div>

            <div className="flex items-center gap-2">
              <input
                id="all-day-toggle"
                type="checkbox"
                checked={isAllDay}
                onChange={(e) => setIsAllDay(e.target.checked)}
                className="h-4 w-4 rounded accent-[var(--accent)]"
              />
              <label htmlFor="all-day-toggle" className="text-sm font-medium">
                {t.task.allDay}
              </label>
            </div>

            <div className={`grid gap-3 ${isAllDay ? 'grid-cols-1' : 'grid-cols-1 sm:grid-cols-3'}`}>
              <div>
                <label className={labelCls}>{t.task.date}</label>
                <input
                  type="date"
                  required
                  value={date}
                  onChange={(e) => setDate(e.target.value)}
                  className={inputCls}
                />
              </div>
              {!isAllDay && (
                <>
                  <div>
                    <label className={labelCls}>{t.task.startTime}</label>
                    <input
                      type="time"
                      required
                      value={startTime}
                      onChange={(e) => setStartTime(e.target.value)}
                      className={inputCls}
                    />
                  </div>
                  <div>
                    <label className={labelCls}>{t.task.endTime}</label>
                    <input
                      type="time"
                      required
                      value={endTime}
                      onChange={(e) => setEndTime(e.target.value)}
                      className={inputCls}
                    />
                  </div>
                </>
              )}
            </div>

            <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
              <div>
                <label className={labelCls}>{t.task.status}</label>
                <select
                  value={status}
                  onChange={(e) => setStatus(e.target.value as TaskItemStatus)}
                  className={inputCls}
                >
                  {STATUSES.map((s) => (
                    <option key={s} value={s}>
                      {t.status[s]}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label className={labelCls}>{t.task.priority}</label>
                <select
                  value={priority}
                  onChange={(e) => setPriority(e.target.value as TaskPriority)}
                  className={inputCls}
                >
                  {PRIORITIES.map((p) => (
                    <option key={p} value={p}>
                      {t.priority[p]}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label className={labelCls}>{t.task.category}</label>
                <select
                  value={categoryId}
                  onChange={(e) => setCategoryId(e.target.value)}
                  className={inputCls}
                >
                  <option value="">{t.task.noCategory}</option>
                  {categories.map((c) => (
                    <option key={c.id} value={c.id}>
                      {c.name}
                    </option>
                  ))}
                </select>
              </div>
            </div>

            {/* Color override */}
            <div className="space-y-2 rounded-xl border border-[var(--border)] bg-[var(--surface-muted)]/40 p-3">
              <div className="flex items-center justify-between">
                <label className="text-xs font-medium text-[var(--fg-muted)]">{t.task.color}</label>
                <label className="flex items-center gap-1.5 text-xs">
                  <input
                    type="checkbox"
                    checked={!useCustomColor}
                    onChange={(e) => setUseCustomColor(!e.target.checked)}
                    className="accent-[var(--accent)]"
                  />
                  {t.task.useCategoryColor}
                </label>
              </div>
              {useCustomColor && (
                <div className="flex flex-wrap items-center gap-2">
                  {PRESET_COLORS.map((c) => (
                    <button
                      key={c}
                      type="button"
                      onClick={() => setColorHex(c)}
                      className={`h-6 w-6 rounded-full transition-transform cursor-pointer ${
                        colorHex.toUpperCase() === c ? 'scale-110 ring-2 ring-[var(--fg)] ring-offset-2 ring-offset-[var(--surface)]' : ''
                      }`}
                      style={{ backgroundColor: c }}
                    />
                  ))}
                  <input
                    type="color"
                    value={colorHex}
                    onChange={(e) => setColorHex(e.target.value.toUpperCase())}
                    className="h-7 w-9 cursor-pointer rounded border-0 bg-transparent"
                  />
                </div>
              )}
            </div>

            {/* Recurrence */}
            <div className="space-y-3 rounded-xl border border-[var(--border)] bg-[var(--surface-muted)]/40 p-3">
              <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                <div>
                  <label className={labelCls}>{t.task.recurrence}</label>
                  <select
                    value={frequency}
                    onChange={(e) => setFrequency(e.target.value as RecurrenceFrequency | '')}
                    className={inputCls}
                  >
                    <option value="">{t.recurrence.none}</option>
                    {FREQUENCIES.map((f) => (
                      <option key={f} value={f}>
                        {t.recurrence[f]}
                      </option>
                    ))}
                  </select>
                </div>
                {frequency && frequency !== 'Weekdays' && (
                  <div>
                    <label className={labelCls}>{t.recurrence.interval}</label>
                    <input
                      type="number"
                      min={1}
                      max={365}
                      value={interval}
                      onChange={(e) => setInterval(Number(e.target.value))}
                      className={inputCls}
                    />
                  </div>
                )}
              </div>

              {frequency === 'Weekly' && (
                <div>
                  <label className={labelCls}>{t.recurrence.daysOfWeek}</label>
                  <div className="flex flex-wrap gap-1.5">
                    {WEEK_DAYS_ORDERED.map((d) => (
                      <button
                        key={d}
                        type="button"
                        onClick={() => toggleDay(d)}
                        className={`rounded-lg px-2.5 py-1 text-xs font-medium transition-colors cursor-pointer ${
                          daysOfWeek.includes(d)
                            ? 'bg-[var(--accent)] text-white'
                            : 'bg-[var(--surface)] text-[var(--fg-muted)] hover:text-[var(--fg)]'
                        }`}
                      >
                        {t.daysShort[d]}
                      </button>
                    ))}
                  </div>
                </div>
              )}

              {frequency && (
                <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                  <div>
                    <label className={labelCls}>{t.recurrence.endDate}</label>
                    <input
                      type="date"
                      value={endDate}
                      onChange={(e) => setEndDate(e.target.value)}
                      className={inputCls}
                    />
                  </div>
                  <div>
                    <label className={labelCls}>{t.recurrence.maxOccurrences}</label>
                    <input
                      type="number"
                      min={1}
                      value={maxOccurrences}
                      onChange={(e) => setMaxOccurrences(e.target.value)}
                      className={inputCls}
                    />
                  </div>
                </div>
              )}
            </div>

            {/* Subtasks */}
            <div className="space-y-2">
              <label className={labelCls}>{t.task.subtasks}</label>
              <div className="flex gap-2">
                <input
                  value={newSubtaskTitle}
                  onChange={(e) => setNewSubtaskTitle(e.target.value)}
                  onKeyDown={(e) => {
                    if (e.key === 'Enter') {
                      e.preventDefault();
                      void handleAddSubtask();
                    }
                  }}
                  placeholder={t.task.addSubtaskPlaceholder}
                  className={inputCls}
                />
                <button
                  type="button"
                  onClick={() => void handleAddSubtask()}
                  className="flex shrink-0 items-center gap-1 rounded-xl border border-[var(--border)] bg-[var(--surface)] px-3 text-xs font-medium hover:bg-[var(--surface-muted)] cursor-pointer"
                >
                  <Plus className="h-3.5 w-3.5" />
                  {t.task.addSubtask}
                </button>
              </div>

              <div className="space-y-1">
                {!isEditing &&
                  draftSubtasks.map((st, idx) => (
                    <div
                      key={`${st}-${idx}`}
                      className="flex items-center justify-between rounded-lg bg-[var(--surface-muted)] px-3 py-1.5 text-xs"
                    >
                      <span>{st}</span>
                      <button
                        type="button"
                        onClick={() => setDraftSubtasks((prev) => prev.filter((_, i) => i !== idx))}
                        className="text-[var(--fg-muted)] hover:text-[var(--danger)] cursor-pointer"
                      >
                        <X className="h-3.5 w-3.5" />
                      </button>
                    </div>
                  ))}

                {isEditing &&
                  existingSubtasks.map((sub, idx) => (
                    <div
                      key={sub.id}
                      className="flex items-center justify-between gap-2 rounded-lg bg-[var(--surface-muted)] px-3 py-1.5 text-xs"
                    >
                      <button
                        type="button"
                        onClick={() => void handleToggleExistingSubtask(sub)}
                        className="flex min-w-0 flex-1 items-center gap-2 text-left cursor-pointer"
                      >
                        {sub.isCompleted ? (
                          <CheckSquare className="h-4 w-4 shrink-0 text-[var(--success)]" />
                        ) : (
                          <Square className="h-4 w-4 shrink-0 text-[var(--fg-muted)]" />
                        )}
                        <span className={`truncate ${sub.isCompleted ? 'text-[var(--fg-muted)] line-through' : ''}`}>
                          {sub.title}
                        </span>
                      </button>
                      <div className="flex shrink-0 items-center gap-0.5">
                        <button
                          type="button"
                          disabled={idx === 0}
                          onClick={() => void handleMoveSubtask(idx, -1)}
                          className="rounded p-1 text-[var(--fg-muted)] hover:bg-[var(--surface)] disabled:opacity-30 cursor-pointer"
                        >
                          <ArrowUp className="h-3 w-3" />
                        </button>
                        <button
                          type="button"
                          disabled={idx === existingSubtasks.length - 1}
                          onClick={() => void handleMoveSubtask(idx, 1)}
                          className="rounded p-1 text-[var(--fg-muted)] hover:bg-[var(--surface)] disabled:opacity-30 cursor-pointer"
                        >
                          <ArrowDown className="h-3 w-3" />
                        </button>
                        <button
                          type="button"
                          onClick={() => void handleDeleteExistingSubtask(sub.id)}
                          className="rounded p-1 text-[var(--fg-muted)] hover:text-[var(--danger)] cursor-pointer"
                        >
                          <Trash2 className="h-3.5 w-3.5" />
                        </button>
                      </div>
                    </div>
                  ))}
              </div>
            </div>

            {/* Reminders */}
            <div className="space-y-2 rounded-xl border border-[var(--border)] bg-[var(--surface-muted)]/40 p-3.5">
              <div className="flex items-center gap-1.5 text-xs font-semibold text-[var(--fg)]">
                <Bell className="h-3.5 w-3.5 text-[var(--accent)]" />
                {t.reminders.title}
              </div>

              {!isEditing ? (
                <p className="text-[11px] text-[var(--fg-muted)]">{t.reminders.saveFirst}</p>
              ) : (
                <>
                  <div className="flex flex-wrap items-center gap-2">
                    <select
                      value={newReminderChannel}
                      onChange={(e) => setNewReminderChannel(e.target.value as ReminderChannel)}
                      className="rounded-lg border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5 text-xs"
                    >
                      <option value="Email">{t.reminders.email}</option>
                      <option value="WebPush">{t.reminders.webPush}</option>
                    </select>

                    {isAllDay ? (
                      <div className="flex items-center gap-1.5 text-xs text-[var(--fg-muted)]">
                        <span>{t.reminders.atTime}</span>
                        <input
                          type="time"
                          value={newReminderTime}
                          onChange={(e) => setNewReminderTime(e.target.value)}
                          className="rounded-lg border border-[var(--border)] bg-[var(--surface)] px-2 py-1 text-xs text-[var(--fg)]"
                        />
                      </div>
                    ) : (
                      <div className="flex items-center gap-1.5 text-xs text-[var(--fg-muted)]">
                        <input
                          type="number"
                          min={0}
                          max={10080}
                          value={newReminderOffset}
                          onChange={(e) => setNewReminderOffset(Number(e.target.value))}
                          className="w-20 rounded-lg border border-[var(--border)] bg-[var(--surface)] px-2 py-1 text-xs text-[var(--fg)]"
                        />
                        <span>{t.reminders.minutesBefore}</span>
                      </div>
                    )}

                    <button
                      type="button"
                      onClick={() => void handleAddReminder()}
                      className="inline-flex items-center gap-1 rounded-lg border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5 text-xs font-medium hover:bg-[var(--accent-soft)] hover:text-[var(--accent)] cursor-pointer"
                    >
                      <Plus className="h-3 w-3" />
                      {t.reminders.add}
                    </button>
                  </div>

                  {reminders.length === 0 ? (
                    <p className="text-[11px] text-[var(--fg-muted)]">{t.reminders.empty}</p>
                  ) : (
                    <div className="space-y-1">
                      {reminders.map((r) => (
                        <div
                          key={r.id}
                          className="flex items-center justify-between rounded-lg bg-[var(--surface)] px-2.5 py-1.5 text-xs"
                        >
                          <span>
                            <strong className="font-medium">
                              {r.channel === 'Email' ? t.reminders.email : t.reminders.webPush}
                            </strong>{' '}
                            ·{' '}
                            {r.offsetMinutesBefore !== null
                              ? `${r.offsetMinutesBefore} ${t.reminders.minutesBefore}`
                              : `${t.reminders.atTime} ${r.localTimeOfDay?.slice(0, 5) ?? '09:00'}`}
                          </span>
                          <button
                            type="button"
                            onClick={() => void handleDeleteReminder(r.id)}
                            className="rounded p-1 text-[var(--fg-muted)] hover:text-[var(--danger)] cursor-pointer"
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                          </button>
                        </div>
                      ))}
                    </div>
                  )}
                </>
              )}
            </div>

            <div className="flex items-center justify-between border-t border-[var(--border)] pt-4">
              <div>
                {isEditing && (
                  <button
                    type="button"
                    disabled={saving}
                    onClick={() => setConfirmDeleteOpen(true)}
                    className="flex items-center gap-1.5 rounded-xl px-3 py-2 text-xs font-medium text-[var(--danger)] hover:bg-[var(--danger-soft)] cursor-pointer"
                  >
                    <Trash2 className="h-3.5 w-3.5" />
                    {t.task.delete}
                  </button>
                )}
              </div>
              <div className="flex items-center gap-2">
                <button
                  type="button"
                  onClick={onClose}
                  className="rounded-xl border border-[var(--border)] px-4 py-2 text-sm font-medium text-[var(--fg-muted)] hover:bg-[var(--surface-muted)] cursor-pointer"
                >
                  {t.task.cancel}
                </button>
                <button
                  type="submit"
                  disabled={saving}
                  className="rounded-xl bg-[var(--accent)] px-4 py-2 text-sm font-medium text-white hover:bg-[var(--accent-hover)] disabled:opacity-60 cursor-pointer"
                >
                  {isEditing ? t.task.save : t.task.create}
                </button>
              </div>
            </div>
          </form>
        )}
      </div>

      <ConfirmDialog
        open={confirmDeleteOpen}
        title={t.task.delete}
        description={t.task.deleteConfirm}
        confirmLabel={t.task.delete}
        busy={saving}
        onCancel={() => setConfirmDeleteOpen(false)}
        onConfirm={() => void handleDeleteTask()}
      />
    </div>
  );
}
