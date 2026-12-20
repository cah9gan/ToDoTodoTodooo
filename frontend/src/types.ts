export type TaskItemStatus =
  | 'NotStarted'
  | 'InProgress'
  | 'Postponed'
  | 'Completed'
  | 'Cancelled';

export type TaskPriority = 'Low' | 'Medium' | 'High';

export type RecurrenceFrequency =
  | 'Daily'
  | 'Weekdays'
  | 'Weekly'
  | 'Monthly'
  | 'Yearly';

export type DayOfWeekName =
  | 'Sunday'
  | 'Monday'
  | 'Tuesday'
  | 'Wednesday'
  | 'Thursday'
  | 'Friday'
  | 'Saturday';

export interface UserProfile {
  id: string;
  email: string;
  displayName: string;
  timeZoneId: string;
  isEmailConfirmed: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAtUtc: string;
  refreshToken: string;
  refreshTokenExpiresAtUtc: string;
  user: UserProfile;
}

export interface Category {
  id: string;
  name: string;
  colorHex: string;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface TaskCategorySummary {
  id: string;
  name: string;
  colorHex: string;
}

export interface Subtask {
  id: string;
  title: string;
  isCompleted: boolean;
  sortOrder: number;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface RecurrenceRule {
  frequency: RecurrenceFrequency;
  interval: number;
  daysOfWeek: DayOfWeekName[];
  endDate: string | null;
  maxOccurrences: number | null;
}

export interface TaskItem {
  id: string;
  title: string;
  description: string | null;
  isAllDay: boolean;
  startDate: string; // YYYY-MM-DD
  startAtUtc: string | null;
  endAtUtc: string | null;
  status: TaskItemStatus;
  priority: TaskPriority;
  category: TaskCategorySummary | null;
  colorHex: string | null;
  effectiveColorHex: string | null;
  recurrence: RecurrenceRule | null;
  subtasks: Subtask[];
  isDeleted: boolean;
  deletedAtUtc: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface CalendarTaskItem {
  taskId: string;
  title: string;
  description: string | null;
  isAllDay: boolean;
  occurrenceDate: string; // YYYY-MM-DD
  startAtUtc: string | null;
  endAtUtc: string | null;
  status: TaskItemStatus;
  priority: TaskPriority;
  category: TaskCategorySummary | null;
  colorHex: string | null;
  effectiveColorHex: string | null;
  isRecurring: boolean;
  isOverdue: boolean;
  originalDate: string | null;
  hasConflict: boolean;
  isRescheduled?: boolean;
  subtasks: Subtask[];
}

export interface UpsertOccurrenceOverridePayload {
  status?: TaskItemStatus | null;
  isSkipped?: boolean;
  rescheduledStartDate?: string | null;
  rescheduledStartAtUtc?: string | null;
  rescheduledEndAtUtc?: string | null;
}

export interface OccurrenceOverrideResponse {
  id: string;
  taskItemId: string;
  occurrenceDate: string;
  status: TaskItemStatus | null;
  isSkipped: boolean;
  rescheduledStartDate: string | null;
  rescheduledStartAtUtc: string | null;
  rescheduledEndAtUtc: string | null;
  updatedAtUtc: string;
}

export interface TodayResponse {
  localDate: string;
  timeZoneId: string;
  totalCount: number;
  overdueCount: number;
  conflictCount: number;
  items: CalendarTaskItem[];
}

export interface CalendarRangeResponse {
  from: string;
  to: string;
  timeZoneId: string;
  totalCount: number;
  conflictCount: number;
  items: CalendarTaskItem[];
}

export interface CreateTaskPayload {
  title: string;
  description: string | null;
  isAllDay: boolean;
  startDate: string | null;
  startAtUtc: string | null;
  endAtUtc: string | null;
  status: TaskItemStatus;
  priority: TaskPriority;
  categoryId: string | null;
  colorHex: string | null;
  recurrence: RecurrenceRule | null;
  subtasks: { title: string; sortOrder: number }[] | null;
}

export interface UpdateTaskPayload {
  title: string;
  description: string | null;
  isAllDay: boolean;
  startDate: string | null;
  startAtUtc: string | null;
  endAtUtc: string | null;
  status: TaskItemStatus;
  priority: TaskPriority;
  categoryId: string | null;
  colorHex: string | null;
  recurrence: RecurrenceRule | null;
}

export interface TaskFilterParams {
  status?: TaskItemStatus | '';
  priority?: TaskPriority | '';
  categoryId?: string | '';
  search?: string;
}

export interface ProblemDetails {
  status?: number;
  title?: string;
  detail?: string;
  code?: string;
  errors?: Record<string, string[]>;
}
