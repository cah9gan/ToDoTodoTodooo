import type {
  AuthResponse,
  CalendarFeedTokenResponse,
  CalendarRangeResponse,
  Category,
  CreateTaskPayload,
  OccurrenceOverrideResponse,
  PagedResult,
  ProblemDetails,
  PushSubscriptionItem,
  Reminder,
  ReminderChannel,
  SessionItem,
  StatsResponse,
  Subtask,
  TaskFilterParams,
  TaskItem,
  TaskItemStatus,
  TodayResponse,
  UpdateTaskPayload,
  UpsertOccurrenceOverridePayload,
  UserProfile,
  VapidPublicKeyResponse,
} from '../types';

const ACCESS_KEY = 'tm_access_token';
const REFRESH_KEY = 'tm_refresh_token';

const API_BASE = (import.meta.env.VITE_API_URL as string | undefined)?.replace(/\/$/, '') ?? '';

export class ApiError extends Error {
  status: number;
  code?: string;
  errors?: Record<string, string[]>;

  constructor(status: number, message: string, code?: string, errors?: Record<string, string[]>) {
    super(message);
    this.status = status;
    this.code = code;
    this.errors = errors;
  }
}

export function getAccessToken(): string | null {
  return localStorage.getItem(ACCESS_KEY);
}

export function getRefreshToken(): string | null {
  return localStorage.getItem(REFRESH_KEY);
}

export function saveTokens(accessToken: string, refreshToken: string): void {
  localStorage.setItem(ACCESS_KEY, accessToken);
  localStorage.setItem(REFRESH_KEY, refreshToken);
}

export function clearTokens(): void {
  localStorage.removeItem(ACCESS_KEY);
  localStorage.removeItem(REFRESH_KEY);
}

type SessionExpiredListener = () => void;
let onSessionExpired: SessionExpiredListener | null = null;
export function setSessionExpiredListener(fn: SessionExpiredListener | null): void {
  onSessionExpired = fn;
}

let refreshInFlight: Promise<boolean> | null = null;

async function tryRefreshTokens(): Promise<boolean> {
  const refreshToken = getRefreshToken();
  if (!refreshToken) return false;

  if (!refreshInFlight) {
    refreshInFlight = (async () => {
      try {
        const res = await fetch(`${API_BASE}/api/auth/refresh`, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ refreshToken }),
        });

        if (!res.ok) {
          clearTokens();
          return false;
        }

        const data = (await res.json()) as AuthResponse;
        saveTokens(data.accessToken, data.refreshToken);
        return true;
      } catch {
        return false;
      } finally {
        refreshInFlight = null;
      }
    })();
  }

  return refreshInFlight;
}

async function request<T>(
  path: string,
  options: RequestInit = {},
  { auth = true, retryOn401 = true } = {},
): Promise<T> {
  const headers = new Headers(options.headers);
  if (options.body && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }

  if (auth) {
    const token = getAccessToken();
    if (token) {
      headers.set('Authorization', `Bearer ${token}`);
    }
  }

  const res = await fetch(`${API_BASE}${path}`, { ...options, headers });

  if (res.status === 401 && auth && retryOn401) {
    const refreshed = await tryRefreshTokens();
    if (refreshed) {
      return request<T>(path, options, { auth, retryOn401: false });
    }

    clearTokens();
    onSessionExpired?.();
  }

  if (!res.ok) {
    let message = `HTTP ${res.status}`;
    let code: string | undefined;
    let errors: Record<string, string[]> | undefined;
    try {
      const problem = (await res.json()) as ProblemDetails;
      message = problem.detail || problem.title || message;
      code = problem.code;
      errors = problem.errors;
    } catch {
      // ignore empty error bodies
    }
    throw new ApiError(res.status, message, code, errors);
  }

  if (res.status === 204 || res.status === 202) {
    return undefined as T;
  }

  return (await res.json()) as T;
}

function buildFilterQuery(filters?: TaskFilterParams): string {
  const params = new URLSearchParams();
  if (filters?.status) params.set('status', filters.status);
  if (filters?.priority) params.set('priority', filters.priority);
  if (filters?.categoryId) params.set('categoryId', filters.categoryId);
  if (filters?.search?.trim()) params.set('search', filters.search.trim());
  if (filters?.page) params.set('page', String(filters.page));
  if (filters?.pageSize) params.set('pageSize', String(filters.pageSize));
  if (filters?.from) params.set('from', filters.from);
  if (filters?.to) params.set('to', filters.to);
  if (filters?.overdueOnly) params.set('overdueOnly', 'true');
  if (filters?.sortBy) params.set('sortBy', filters.sortBy);
  if (filters?.sortDir) params.set('sortDir', filters.sortDir);
  const str = params.toString();
  return str ? `?${str}` : '';
}

async function downloadBlob(path: string, filename: string): Promise<void> {
  const headers = new Headers();
  const token = getAccessToken();
  if (token) {
    headers.set('Authorization', `Bearer ${token}`);
  }
  const res = await fetch(`${API_BASE}${path}`, { headers });
  if (!res.ok) {
    throw new ApiError(res.status, `HTTP ${res.status}`);
  }
  const blob = await res.blob();
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = filename;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(url);
}

export const api = {
  auth: {
    register: (body: { email: string; password: string; displayName: string; timeZoneId: string }) =>
      request<AuthResponse>('/api/auth/register', { method: 'POST', body: JSON.stringify(body) }, { auth: false }),
    login: (body: { email: string; password: string }) =>
      request<AuthResponse>('/api/auth/login', { method: 'POST', body: JSON.stringify(body) }, { auth: false }),
    logout: (refreshToken: string) =>
      request<void>('/api/auth/logout', { method: 'POST', body: JSON.stringify({ refreshToken }) }, { auth: false }),
    logoutAll: () => request<void>('/api/auth/logout-all', { method: 'POST' }),
    getSessions: () => {
      const rt = getRefreshToken();
      return request<SessionItem[]>('/api/auth/sessions', {
        headers: rt ? { 'X-Refresh-Token': rt } : undefined,
      });
    },
    revokeSession: (id: string) => request<void>(`/api/auth/sessions/${id}`, { method: 'DELETE' }),
    forgotPassword: (email: string) =>
      request<void>('/api/auth/forgot-password', { method: 'POST', body: JSON.stringify({ email }) }, { auth: false }),
    resetPassword: (token: string, newPassword: string) =>
      request<void>('/api/auth/reset-password', { method: 'POST', body: JSON.stringify({ token, newPassword }) }, { auth: false }),
    verifyEmail: (token: string) =>
      request<void>('/api/auth/verify-email', { method: 'POST', body: JSON.stringify({ token }) }, { auth: false }),
    confirmEmailChange: (token: string) =>
      request<void>('/api/auth/confirm-email-change', { method: 'POST', body: JSON.stringify({ token }) }, { auth: false }),
    resendVerification: (email: string) =>
      request<void>('/api/auth/resend-verification', { method: 'POST', body: JSON.stringify({ email }) }, { auth: false }),
  },
  profile: {
    get: () => request<UserProfile>('/api/profile'),
    update: (body: { displayName: string; timeZoneId: string }) =>
      request<UserProfile>('/api/profile', { method: 'PUT', body: JSON.stringify(body) }),
    changePassword: (body: { currentPassword: string; newPassword: string }) =>
      request<void>('/api/profile/change-password', { method: 'POST', body: JSON.stringify(body) }),
    changeEmail: (body: { currentPassword: string; newEmail: string }) =>
      request<UserProfile>('/api/profile/change-email', { method: 'POST', body: JSON.stringify(body) }),
    delete: () => request<void>('/api/profile', { method: 'DELETE' }),
  },
  categories: {
    getAll: () => request<Category[]>('/api/categories'),
    create: (body: { name: string; colorHex: string }) =>
      request<Category>('/api/categories', { method: 'POST', body: JSON.stringify(body) }),
    update: (id: string, body: { name: string; colorHex: string }) =>
      request<Category>(`/api/categories/${id}`, { method: 'PUT', body: JSON.stringify(body) }),
    delete: (id: string) => request<void>(`/api/categories/${id}`, { method: 'DELETE' }),
  },
  tasks: {
    getList: (filters?: TaskFilterParams) =>
      request<PagedResult<TaskItem>>(`/api/tasks${buildFilterQuery(filters)}`),
    getById: (id: string) => request<TaskItem>(`/api/tasks/${id}`),
    getTrash: () => request<TaskItem[]>('/api/tasks/trash'),
    purgeTrash: () => request<{ deletedCount: number }>('/api/tasks/trash', { method: 'DELETE' }),
    permanentDelete: (id: string) => request<void>(`/api/tasks/${id}/permanent`, { method: 'DELETE' }),
    create: (body: CreateTaskPayload) =>
      request<TaskItem>('/api/tasks', { method: 'POST', body: JSON.stringify(body) }),
    update: (id: string, body: UpdateTaskPayload) =>
      request<TaskItem>(`/api/tasks/${id}`, { method: 'PUT', body: JSON.stringify(body) }),
    updateStatus: (id: string, status: TaskItemStatus, occurrenceDate?: string) =>
      request<TaskItem>(`/api/tasks/${id}/status`, {
        method: 'PATCH',
        body: JSON.stringify({ status, occurrenceDate: occurrenceDate ?? null }),
      }),
    upsertOccurrence: (id: string, occurrenceDate: string, body: UpsertOccurrenceOverridePayload) =>
      request<OccurrenceOverrideResponse>(`/api/tasks/${id}/occurrences/${occurrenceDate}`, {
        method: 'PUT',
        body: JSON.stringify(body),
      }),
    deleteOccurrence: (id: string, occurrenceDate: string) =>
      request<void>(`/api/tasks/${id}/occurrences/${occurrenceDate}`, {
        method: 'DELETE',
      }),
    bulkStatus: (taskIds: string[], status: TaskItemStatus) =>
      request<{ affectedCount: number }>('/api/tasks/bulk/status', {
        method: 'POST',
        body: JSON.stringify({ taskIds, status }),
      }),
    bulkReschedule: (taskIds: string[], newStartDate: string) =>
      request<{ affectedCount: number }>('/api/tasks/bulk/reschedule', {
        method: 'POST',
        body: JSON.stringify({ taskIds, newStartDate }),
      }),
    bulkDelete: (taskIds: string[]) =>
      request<{ affectedCount: number }>('/api/tasks/bulk/delete', {
        method: 'POST',
        body: JSON.stringify({ taskIds }),
      }),
    delete: (id: string) => request<void>(`/api/tasks/${id}`, { method: 'DELETE' }),
    restore: (id: string) => request<TaskItem>(`/api/tasks/${id}/restore`, { method: 'POST' }),
  },
  subtasks: {
    create: (taskId: string, title: string, sortOrder?: number) =>
      request<Subtask>(`/api/tasks/${taskId}/subtasks`, {
        method: 'POST',
        body: JSON.stringify({ title, sortOrder: sortOrder ?? null }),
      }),
    toggle: (taskId: string, subtaskId: string, occurrenceDate?: string) =>
      request<Subtask>(
        `/api/tasks/${taskId}/subtasks/${subtaskId}/toggle${occurrenceDate ? `?occurrenceDate=${occurrenceDate}` : ''}`,
        { method: 'PATCH' },
      ),
    reorder: (taskId: string, items: { subtaskId: string; sortOrder: number }[]) =>
      request<Subtask[]>(`/api/tasks/${taskId}/subtasks/reorder`, {
        method: 'PUT',
        body: JSON.stringify({ items }),
      }),
    delete: (taskId: string, subtaskId: string) =>
      request<void>(`/api/tasks/${taskId}/subtasks/${subtaskId}`, { method: 'DELETE' }),
  },
  reminders: {
    getByTask: (taskId: string) => request<Reminder[]>(`/api/tasks/${taskId}/reminders`),
    create: (
      taskId: string,
      body: { channel: ReminderChannel; offsetMinutesBefore?: number | null; localTimeOfDay?: string | null; isEnabled?: boolean },
    ) =>
      request<Reminder>(`/api/tasks/${taskId}/reminders`, {
        method: 'POST',
        body: JSON.stringify(body),
      }),
    delete: (taskId: string, reminderId: string) =>
      request<void>(`/api/tasks/${taskId}/reminders/${reminderId}`, { method: 'DELETE' }),
  },
  push: {
    getPublicKey: () => request<VapidPublicKeyResponse>('/api/push-subscriptions/public-key'),
    getAll: () => request<PushSubscriptionItem[]>('/api/push-subscriptions'),
    subscribe: (body: { endpoint: string; p256dh: string; auth: string }) =>
      request<PushSubscriptionItem>('/api/push-subscriptions', {
        method: 'POST',
        body: JSON.stringify(body),
      }),
    remove: (id: string) => request<void>(`/api/push-subscriptions/${id}`, { method: 'DELETE' }),
  },
  stats: {
    get: (from?: string, to?: string) => {
      const params = new URLSearchParams();
      if (from) params.set('from', from);
      if (to) params.set('to', to);
      const q = params.toString();
      return request<StatsResponse>(`/api/stats${q ? `?${q}` : ''}`);
    },
  },
  export: {
    downloadJson: () => downloadBlob('/api/export/json', 'timemanager-backup.json'),
    downloadIcs: (from?: string, to?: string) => {
      const params = new URLSearchParams();
      if (from) params.set('from', from);
      if (to) params.set('to', to);
      const q = params.toString();
      return downloadBlob(`/api/export/ics${q ? `?${q}` : ''}`, 'timemanager.ics');
    },
  },
  today: {
    get: (filters?: TaskFilterParams) => request<TodayResponse>(`/api/today${buildFilterQuery(filters)}`),
  },
  calendar: {
    getRange: (from: string, to: string, filters?: TaskFilterParams) => {
      const base = buildFilterQuery(filters);
      const sep = base ? '&' : '?';
      return request<CalendarRangeResponse>(`/api/calendar${base}${sep}from=${from}&to=${to}`);
    },
    generateFeedToken: () => request<CalendarFeedTokenResponse>('/api/calendar/feed-token', { method: 'POST' }),
    revokeFeedToken: () => request<void>('/api/calendar/feed-token', { method: 'DELETE' }),
  },
};
