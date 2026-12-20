import { describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { I18nProvider } from '../i18n/I18nContext';
import { ConfirmDialog } from './ConfirmDialog';
import { FilterBar } from './FilterBar';
import { ToastProvider, useToast } from './ToastContext';
import { WeekTimelineView } from './WeekTimelineView';
import type { CalendarTaskItem } from '../types';

function wrap(ui: React.ReactNode) {
  return render(
    <I18nProvider>
      <ToastProvider>{ui}</ToastProvider>
    </I18nProvider>,
  );
}

describe('ConfirmDialog', () => {
  it('renders nothing when closed and fires callbacks when open', () => {
    const onConfirm = vi.fn();
    const onCancel = vi.fn();

    const { rerender } = wrap(
      <ConfirmDialog
        open={false}
        title="Delete?"
        description="Are you sure?"
        onConfirm={onConfirm}
        onCancel={onCancel}
      />,
    );
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();

    rerender(
      <I18nProvider>
        <ToastProvider>
          <ConfirmDialog
            open
            title="Delete?"
            description="Are you sure?"
            confirmLabel="Yes"
            cancelLabel="No"
            onConfirm={onConfirm}
            onCancel={onCancel}
          />
        </ToastProvider>
      </I18nProvider>,
    );

    expect(screen.getByRole('dialog')).toBeInTheDocument();
    fireEvent.click(screen.getByText('Yes'));
    expect(onConfirm).toHaveBeenCalledTimes(1);
    fireEvent.click(screen.getByText('No'));
    expect(onCancel).toHaveBeenCalledTimes(1);
  });
});

describe('ToastProvider', () => {
  it('shows toast with Undo button and triggers undo handler', () => {
    const onUndo = vi.fn();
    function Trigger() {
      const { showToast } = useToast();
      return (
        <button type="button" onClick={() => showToast({ message: 'Task moved', kind: 'success', onUndo })}>
          Trigger
        </button>
      );
    }

    wrap(<Trigger />);
    fireEvent.click(screen.getByText('Trigger'));
    expect(screen.getByRole('status')).toHaveTextContent('Task moved');

    const undoBtn = screen.getByRole('button', { name: /Отменить|Undo|Annuler/i });
    fireEvent.click(undoBtn);
    expect(onUndo).toHaveBeenCalledTimes(1);
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });
});

describe('FilterBar', () => {
  it('updates search filter on input change', () => {
    const onChange = vi.fn();
    wrap(
      <FilterBar
        filters={{ search: '', status: '', priority: '', categoryId: '' }}
        categories={[{ id: 'c1', name: 'Work', colorHex: '#3B82F6', createdAtUtc: '', updatedAtUtc: '' }]}
        onChange={onChange}
      />,
    );

    const input = screen.getByRole('textbox');
    fireEvent.change(input, { target: { value: 'Sprint' } });
    expect(onChange).toHaveBeenCalledWith(expect.objectContaining({ search: 'Sprint' }));
  });
});

describe('WeekTimelineView', () => {
  it('renders 24-hour timeline, 7 days, rescheduled recurring event, and triggers reset/skip', () => {
    const dates = [
      '2026-12-21',
      '2026-12-22',
      '2026-12-23',
      '2026-12-24',
      '2026-12-25',
      '2026-12-26',
      '2026-12-27',
    ];
    const movedItem: CalendarTaskItem = {
      taskId: 't1',
      title: 'Weekly Sync',
      description: null,
      isAllDay: false,
      occurrenceDate: '2026-12-23',
      startAtUtc: '2026-12-23T14:00:00Z',
      endAtUtc: '2026-12-23T15:30:00Z',
      status: 'NotStarted',
      priority: 'High',
      category: { id: 'c1', name: 'Work', colorHex: '#3B82F6' },
      colorHex: null,
      effectiveColorHex: '#3B82F6',
      isRecurring: true,
      isOverdue: false,
      originalDate: '2026-12-21',
      hasConflict: false,
      isRescheduled: true,
      subtasks: [],
    };
    const itemsByDate = new Map<string, CalendarTaskItem[]>([['2026-12-23', [movedItem]]]);

    const onReset = vi.fn();
    const onSkip = vi.fn();

    wrap(
      <WeekTimelineView
        dates={dates}
        todayIso="2026-12-21"
        timeZoneId="UTC"
        itemsByDate={itemsByDate}
        onCreateTask={vi.fn()}
        onEditTask={vi.fn()}
        onMoveToSlot={vi.fn()}
        onMoveAllDay={vi.fn()}
        onResetOccurrence={onReset}
        onSkipOccurrence={onSkip}
        onSelectDay={vi.fn()}
      />,
    );

    expect(screen.getByText('09:00')).toBeInTheDocument();
    expect(screen.getByText('23:00')).toBeInTheDocument();
    expect(screen.getByText('Weekly Sync')).toBeInTheDocument();

    const resetBtn = screen.getByTitle(/Вернуть по расписанию|Reset to series schedule|Rétablir selon la série/i);
    fireEvent.click(resetBtn);
    expect(onReset).toHaveBeenCalledWith(movedItem);

    const skipBtn = screen.getByTitle(/Пропустить этот раз|Skip this occurrence|Ignorer cette occurrence/i);
    fireEvent.click(skipBtn);
    expect(onSkip).toHaveBeenCalledWith(movedItem);
  });
});
