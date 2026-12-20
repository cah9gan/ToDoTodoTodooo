import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Bell,
  Calendar,
  CheckCircle2,
  Copy,
  Download,
  Laptop,
  LogOut,
  Mail,
  RefreshCw,
  ShieldAlert,
  Trash2,
} from 'lucide-react';
import { api, ApiError } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { useToast } from '../components/ToastContext';
import { ToolbarControls } from '../components/ToolbarControls';
import { useI18n } from '../i18n/I18nContext';
import { localeIntlTags } from '../i18n/translations';
import type { CalendarFeedTokenResponse } from '../types';
import { COMMON_TIME_ZONES } from '../utils/dates';

function urlBase64ToUint8Array(base64String: string): ArrayBuffer {
  const padding = '='.repeat((4 - (base64String.length % 4)) % 4);
  const base64 = (base64String + padding).replace(/-/g, '+').replace(/_/g, '/');
  const rawData = window.atob(base64);
  const outputArray = new Uint8Array(rawData.length);
  for (let i = 0; i < rawData.length; ++i) {
    outputArray[i] = rawData.charCodeAt(i);
  }
  return outputArray.buffer;
}

export function ProfilePage() {
  const { user, refreshProfile, logoutAll, logout } = useAuth();
  const { t, locale } = useI18n();
  const { showToast } = useToast();
  const queryClient = useQueryClient();

  const tzOptions =
    user && !COMMON_TIME_ZONES.includes(user.timeZoneId)
      ? [user.timeZoneId, ...COMMON_TIME_ZONES]
      : COMMON_TIME_ZONES;

  const [displayName, setDisplayName] = useState(user?.displayName ?? '');
  const [timeZoneId, setTimeZoneId] = useState(user?.timeZoneId ?? 'UTC');
  const [profileMsg, setProfileMsg] = useState<string | null>(null);
  const [profileErr, setProfileErr] = useState<string | null>(null);

  const [verifyToken, setVerifyToken] = useState('');
  const [verifyMsg, setVerifyMsg] = useState<string | null>(null);
  const [verifyErr, setVerifyErr] = useState<string | null>(null);

  const [emailPwd, setEmailPwd] = useState('');
  const [newEmail, setNewEmail] = useState('');
  const [emailMsg, setEmailMsg] = useState<string | null>(null);
  const [emailErr, setEmailErr] = useState<string | null>(null);

  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [pwdMsg, setPwdMsg] = useState<string | null>(null);
  const [pwdErr, setPwdErr] = useState<string | null>(null);

  const [feedInfo, setFeedInfo] = useState<CalendarFeedTokenResponse | null>(null);
  const [confirmRevokeId, setConfirmRevokeId] = useState<string | null>(null);
  const [confirmLogoutAll, setConfirmLogoutAll] = useState(false);
  const [confirmDeleteAccount, setConfirmDeleteAccount] = useState(false);
  const [pushBusy, setPushBusy] = useState(false);

  const { data: sessions = [], refetch: refetchSessions } = useQuery({
    queryKey: ['sessions'],
    queryFn: () => api.auth.getSessions(),
  });

  const { data: vapidKey } = useQuery({
    queryKey: ['vapid-public-key'],
    queryFn: () => api.push.getPublicKey(),
  });

  const { data: pushSubs = [], refetch: refetchPushSubs } = useQuery({
    queryKey: ['push-subscriptions'],
    queryFn: () => api.push.getAll(),
  });

  const revokeSessionMutation = useMutation({
    mutationFn: (id: string) => api.auth.revokeSession(id),
    onSuccess: () => {
      setConfirmRevokeId(null);
      void refetchSessions();
      showToast({ message: t.profile.sessionRevoked, kind: 'success' });
    },
  });

  const pushSupported =
    typeof window !== 'undefined' && 'serviceWorker' in navigator && 'PushManager' in window;

  const handleSaveProfile = async (e: FormEvent) => {
    e.preventDefault();
    setProfileMsg(null);
    setProfileErr(null);
    try {
      await api.profile.update({ displayName: displayName.trim(), timeZoneId });
      await refreshProfile();
      void queryClient.invalidateQueries({ queryKey: ['today'] });
      void queryClient.invalidateQueries({ queryKey: ['calendar'] });
      setProfileMsg(t.profile.profileSaved);
    } catch (err) {
      setProfileErr(err instanceof ApiError ? err.message : t.common.error);
    }
  };

  const handleResendVerify = async () => {
    if (!user) return;
    setVerifyMsg(null);
    setVerifyErr(null);
    try {
      await api.auth.resendVerification(user.email);
      setVerifyMsg(t.profile.verifySent);
    } catch (err) {
      setVerifyErr(err instanceof ApiError ? err.message : t.common.error);
    }
  };

  const handleVerifyEmail = async (e: FormEvent) => {
    e.preventDefault();
    setVerifyMsg(null);
    setVerifyErr(null);
    try {
      await api.auth.verifyEmail(verifyToken.trim());
      await refreshProfile();
      setVerifyToken('');
      setVerifyMsg(t.profile.verifySuccess);
    } catch (err) {
      setVerifyErr(err instanceof ApiError ? err.message : t.common.error);
    }
  };

  const handleChangeEmail = async (e: FormEvent) => {
    e.preventDefault();
    setEmailMsg(null);
    setEmailErr(null);
    try {
      await api.profile.changeEmail({ currentPassword: emailPwd, newEmail: newEmail.trim() });
      await refreshProfile();
      setEmailPwd('');
      setNewEmail('');
      setEmailMsg(t.profile.changeEmailSent);
    } catch (err) {
      setEmailErr(err instanceof ApiError ? err.message : t.common.error);
    }
  };

  const handleChangePassword = async (e: FormEvent) => {
    e.preventDefault();
    setPwdMsg(null);
    setPwdErr(null);
    try {
      await api.profile.changePassword({ currentPassword, newPassword });
      setCurrentPassword('');
      setNewPassword('');
      setPwdMsg(t.profile.passwordChanged);
      void refetchSessions();
    } catch (err) {
      setPwdErr(err instanceof ApiError ? err.message : t.common.error);
    }
  };

  const handleEnablePush = async () => {
    if (!pushSupported || !vapidKey?.isConfigured) return;
    setPushBusy(true);
    try {
      const reg = await navigator.serviceWorker.register('/sw.js');
      const permission = await Notification.requestPermission();
      if (permission !== 'granted') return;

      const sub = await reg.pushManager.subscribe({
        userVisibleOnly: true,
        applicationServerKey: urlBase64ToUint8Array(vapidKey.publicKey),
      });
      const json = sub.toJSON();
      await api.push.subscribe({
        endpoint: json.endpoint ?? '',
        p256dh: json.keys?.p256dh ?? '',
        auth: json.keys?.auth ?? '',
      });
      await refetchPushSubs();
      showToast({ message: t.profile.webPushSubscribedToast, kind: 'success' });
    } catch (err) {
      showToast({ message: err instanceof Error ? err.message : t.common.error, kind: 'error' });
    } finally {
      setPushBusy(false);
    }
  };

  const handleRemovePush = async (id: string) => {
    await api.push.remove(id);
    await refetchPushSubs();
    showToast({ message: t.profile.webPushRemovedToast, kind: 'info' });
  };

  const handleGenerateFeed = async () => {
    try {
      const info = await api.calendar.generateFeedToken();
      setFeedInfo(info);
    } catch (err) {
      showToast({ message: err instanceof ApiError ? err.message : t.common.error, kind: 'error' });
    }
  };

  const handleRevokeFeed = async () => {
    await api.calendar.revokeFeedToken();
    setFeedInfo(null);
    showToast({ message: t.profile.feedRevoke, kind: 'info' });
  };

  const handleCopyFeed = async (text: string) => {
    await navigator.clipboard.writeText(text);
    showToast({ message: t.profile.feedCopied, kind: 'success' });
  };

  const formatDateTime = (iso: string | null) => {
    if (!iso) return '—';
    return new Intl.DateTimeFormat(localeIntlTags[locale], {
      dateStyle: 'medium',
      timeStyle: 'short',
    }).format(new Date(iso));
  };

  const inputCls =
    'w-full rounded-xl border border-[var(--border)] bg-[var(--surface-muted)] px-3 py-2 text-sm text-[var(--fg)] focus:border-[var(--accent)] focus:bg-[var(--surface)] focus:outline-none';
  const labelCls = 'mb-1 block text-xs font-medium text-[var(--fg-muted)]';

  return (
    <div className="max-w-3xl space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight">{t.profile.title}</h1>
          <p className="mt-1 text-sm text-[var(--fg-muted)]">{t.profile.subtitle}</p>
        </div>
        <ToolbarControls />
      </div>

      {/* Main profile */}
      <form
        onSubmit={handleSaveProfile}
        className="space-y-4 rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6"
      >
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div>
            <p className="text-sm font-medium">{user?.email}</p>
            {user?.pendingEmail && (
              <p className="text-xs text-[var(--warning)]">
                {t.profile.pendingEmailHint}: {user.pendingEmail}
              </p>
            )}
          </div>
          {user?.isEmailConfirmed ? (
            <span className="inline-flex items-center gap-1 rounded-full bg-[var(--success-soft)] px-2.5 py-0.5 text-xs font-medium text-[var(--success)]">
              <CheckCircle2 className="h-3.5 w-3.5" />
              {t.profile.emailVerified}
            </span>
          ) : (
            <span className="rounded-full bg-[var(--warning-soft)] px-2.5 py-0.5 text-xs font-medium text-[var(--warning)]">
              {t.profile.emailNotVerified}
            </span>
          )}
        </div>

        {profileErr && <p className="rounded-xl bg-[var(--danger-soft)] px-3 py-2 text-xs text-[var(--danger)]">{profileErr}</p>}
        {profileMsg && <p className="rounded-xl bg-[var(--success-soft)] px-3 py-2 text-xs text-[var(--success)]">{profileMsg}</p>}

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <div>
            <label className={labelCls}>{t.auth.displayName}</label>
            <input required value={displayName} onChange={(e) => setDisplayName(e.target.value)} className={inputCls} />
          </div>
          <div>
            <label className={labelCls}>{t.auth.timeZone}</label>
            <select value={timeZoneId} onChange={(e) => setTimeZoneId(e.target.value)} className={inputCls}>
              {tzOptions.map((tz) => (
                <option key={tz} value={tz}>
                  {tz}
                </option>
              ))}
            </select>
          </div>
        </div>

        <button
          type="submit"
          className="rounded-xl bg-[var(--accent)] px-4 py-2 text-sm font-medium text-white hover:bg-[var(--accent-hover)] cursor-pointer"
        >
          {t.profile.saveProfile}
        </button>
      </form>

      {/* Email verification */}
      {!user?.isEmailConfirmed && (
        <form
          onSubmit={handleVerifyEmail}
          className="space-y-3 rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6"
        >
          {verifyErr && <p className="rounded-xl bg-[var(--danger-soft)] px-3 py-2 text-xs text-[var(--danger)]">{verifyErr}</p>}
          {verifyMsg && <p className="rounded-xl bg-[var(--success-soft)] px-3 py-2 text-xs text-[var(--success)]">{verifyMsg}</p>}
          <div className="flex flex-col gap-2 sm:flex-row">
            <input
              required
              value={verifyToken}
              onChange={(e) => setVerifyToken(e.target.value)}
              placeholder={t.profile.verifyTokenPlaceholder}
              className={inputCls}
            />
            <button
              type="submit"
              className="shrink-0 rounded-xl bg-[var(--accent)] px-4 py-2 text-sm font-medium text-white hover:bg-[var(--accent-hover)] cursor-pointer"
            >
              {t.profile.verifyConfirm}
            </button>
            <button
              type="button"
              onClick={() => void handleResendVerify()}
              className="shrink-0 rounded-xl border border-[var(--border)] px-4 py-2 text-sm font-medium hover:bg-[var(--surface-muted)] cursor-pointer"
            >
              {t.profile.resendVerify}
            </button>
          </div>
        </form>
      )}

      {/* Change Email */}
      <form
        onSubmit={handleChangeEmail}
        className="space-y-4 rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6"
      >
        <div className="flex items-center gap-2">
          <Mail className="h-4 w-4 text-[var(--accent)]" />
          <h2 className="text-sm font-semibold">{t.profile.changeEmailSection}</h2>
        </div>
        {emailErr && <p className="rounded-xl bg-[var(--danger-soft)] px-3 py-2 text-xs text-[var(--danger)]">{emailErr}</p>}
        {emailMsg && <p className="rounded-xl bg-[var(--success-soft)] px-3 py-2 text-xs text-[var(--success)]">{emailMsg}</p>}
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <div>
            <label className={labelCls}>{t.profile.newEmail}</label>
            <input
              type="email"
              required
              value={newEmail}
              onChange={(e) => setNewEmail(e.target.value)}
              className={inputCls}
            />
          </div>
          <div>
            <label className={labelCls}>{t.auth.currentPassword}</label>
            <input
              type="password"
              required
              value={emailPwd}
              onChange={(e) => setEmailPwd(e.target.value)}
              className={inputCls}
            />
          </div>
        </div>
        <button
          type="submit"
          className="rounded-xl border border-[var(--border)] bg-[var(--surface-muted)] px-4 py-2 text-sm font-medium hover:bg-[var(--accent-soft)] hover:text-[var(--accent)] cursor-pointer"
        >
          {t.profile.changeEmailBtn}
        </button>
      </form>

      {/* Change password */}
      <form
        onSubmit={handleChangePassword}
        className="space-y-4 rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6"
      >
        <h2 className="text-sm font-semibold">{t.profile.passwordSection}</h2>
        {pwdErr && <p className="rounded-xl bg-[var(--danger-soft)] px-3 py-2 text-xs text-[var(--danger)]">{pwdErr}</p>}
        {pwdMsg && <p className="rounded-xl bg-[var(--success-soft)] px-3 py-2 text-xs text-[var(--success)]">{pwdMsg}</p>}
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <div>
            <label className={labelCls}>{t.auth.currentPassword}</label>
            <input
              type="password"
              required
              value={currentPassword}
              onChange={(e) => setCurrentPassword(e.target.value)}
              className={inputCls}
            />
          </div>
          <div>
            <label className={labelCls}>{t.auth.newPassword}</label>
            <input
              type="password"
              required
              minLength={8}
              value={newPassword}
              onChange={(e) => setNewPassword(e.target.value)}
              className={inputCls}
            />
          </div>
        </div>
        <button
          type="submit"
          className="rounded-xl border border-[var(--border)] bg-[var(--surface-muted)] px-4 py-2 text-sm font-medium hover:bg-[var(--accent-soft)] hover:text-[var(--accent)] cursor-pointer"
        >
          {t.profile.changePassword}
        </button>
      </form>

      {/* Active Sessions */}
      <div className="space-y-4 rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div className="flex items-center gap-2">
            <Laptop className="h-4 w-4 text-[var(--accent)]" />
            <h2 className="text-sm font-semibold">{t.profile.sessionsSection}</h2>
          </div>
          <button
            type="button"
            onClick={() => setConfirmLogoutAll(true)}
            className="inline-flex items-center gap-1.5 rounded-xl border border-[var(--border)] px-3 py-1.5 text-xs font-medium hover:bg-[var(--surface-muted)] cursor-pointer"
          >
            <LogOut className="h-3.5 w-3.5" />
            {t.profile.logoutAll}
          </button>
        </div>

        <div className="space-y-2">
          {sessions.map((s) => (
            <div
              key={s.id}
              className="flex flex-col gap-2 rounded-xl border border-[var(--border)] bg-[var(--surface-muted)]/45 p-3 sm:flex-row sm:items-center sm:justify-between"
            >
              <div className="min-w-0">
                <div className="flex items-center gap-2">
                  <p className="truncate text-xs font-semibold">{s.userAgent || 'Browser / API'}</p>
                  {s.isCurrent && (
                    <span className="rounded-full bg-[var(--success-soft)] px-2 py-0.5 text-[10px] font-medium text-[var(--success)]">
                      {t.profile.currentSession}
                    </span>
                  )}
                </div>
                <p className="mt-0.5 text-[11px] text-[var(--fg-muted)]">
                  {s.ipAddress || '—'} · {t.profile.lastUsed}: {formatDateTime(s.lastUsedAtUtc ?? s.createdAtUtc)}
                </p>
              </div>
              {!s.isCurrent && (
                <button
                  type="button"
                  onClick={() => setConfirmRevokeId(s.id)}
                  className="shrink-0 rounded-lg px-2.5 py-1 text-xs font-medium text-[var(--danger)] hover:bg-[var(--danger-soft)] cursor-pointer"
                >
                  {t.profile.revokeSession}
                </button>
              )}
            </div>
          ))}
        </div>
      </div>

      {/* Web Push */}
      <div className="space-y-3 rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6">
        <div className="flex items-center gap-2">
          <Bell className="h-4 w-4 text-[var(--accent)]" />
          <h2 className="text-sm font-semibold">{t.profile.webPushSection}</h2>
        </div>

        {!pushSupported ? (
          <p className="text-xs text-[var(--fg-muted)]">{t.profile.webPushUnsupported}</p>
        ) : !vapidKey?.isConfigured ? (
          <p className="text-xs text-[var(--fg-muted)]">{t.profile.webPushNotConfigured}</p>
        ) : (
          <div className="space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <p className="text-xs text-[var(--fg-muted)]">{t.profile.webPushSupported}</p>
              <button
                type="button"
                disabled={pushBusy}
                onClick={() => void handleEnablePush()}
                className="rounded-xl bg-[var(--accent)] px-3.5 py-2 text-xs font-medium text-white hover:bg-[var(--accent-hover)] disabled:opacity-60 cursor-pointer"
              >
                {t.profile.webPushEnable}
              </button>
            </div>
            {pushSubs.map((sub) => (
              <div
                key={sub.id}
                className="flex items-center justify-between gap-2 rounded-xl bg-[var(--surface-muted)]/60 px-3 py-2 text-xs"
              >
                <span className="truncate text-[var(--fg-muted)]">{sub.userAgent || sub.endpoint}</span>
                <button
                  type="button"
                  onClick={() => void handleRemovePush(sub.id)}
                  className="shrink-0 rounded p-1 text-[var(--danger)] hover:bg-[var(--danger-soft)] cursor-pointer"
                >
                  <Trash2 className="h-3.5 w-3.5" />
                </button>
              </div>
            ))}
          </div>
        )}
      </div>

      {/* Export & Webcal */}
      <div className="space-y-4 rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6">
        <div className="flex items-center gap-2">
          <Calendar className="h-4 w-4 text-[var(--accent)]" />
          <h2 className="text-sm font-semibold">{t.profile.exportSection}</h2>
        </div>

        <div className="flex flex-wrap gap-2">
          <button
            type="button"
            onClick={() => void api.export.downloadJson()}
            className="inline-flex items-center gap-1.5 rounded-xl border border-[var(--border)] bg-[var(--surface-muted)] px-3.5 py-2 text-xs font-medium hover:bg-[var(--accent-soft)] hover:text-[var(--accent)] cursor-pointer"
          >
            <Download className="h-3.5 w-3.5" />
            {t.profile.exportJson}
          </button>
          <button
            type="button"
            onClick={() => void api.export.downloadIcs()}
            className="inline-flex items-center gap-1.5 rounded-xl border border-[var(--border)] bg-[var(--surface-muted)] px-3.5 py-2 text-xs font-medium hover:bg-[var(--accent-soft)] hover:text-[var(--accent)] cursor-pointer"
          >
            <Download className="h-3.5 w-3.5" />
            {t.profile.exportIcs}
          </button>
          <button
            type="button"
            onClick={() => void handleGenerateFeed()}
            className="inline-flex items-center gap-1.5 rounded-xl bg-[var(--accent)] px-3.5 py-2 text-xs font-medium text-white hover:bg-[var(--accent-hover)] cursor-pointer"
          >
            <RefreshCw className="h-3.5 w-3.5" />
            {feedInfo ? t.profile.feedRotate : t.profile.feedGenerate}
          </button>
          <button
            type="button"
            onClick={() => void handleRevokeFeed()}
            className="inline-flex items-center gap-1.5 rounded-xl px-3 py-2 text-xs font-medium text-[var(--danger)] hover:bg-[var(--danger-soft)] cursor-pointer"
          >
            {t.profile.feedRevoke}
          </button>
        </div>

        {feedInfo && (
          <div className="space-y-2 rounded-xl border border-[var(--accent)]/40 bg-[var(--accent-soft)] p-3 text-xs">
            <p className="font-medium text-[var(--accent)]">{t.profile.feedWarning}</p>
            <div className="flex items-center gap-2">
              <code className="min-w-0 flex-1 truncate rounded-lg bg-[var(--surface)] px-2.5 py-1.5 text-[11px]">
                {feedInfo.webcalUrl}
              </code>
              <button
                type="button"
                onClick={() => void handleCopyFeed(feedInfo.webcalUrl)}
                className="inline-flex shrink-0 items-center gap-1 rounded-lg bg-[var(--surface)] px-2.5 py-1.5 font-medium hover:opacity-90 cursor-pointer"
              >
                <Copy className="h-3 w-3" />
                {t.profile.feedCopy}
              </button>
            </div>
          </div>
        )}
      </div>

      {/* Danger zone */}
      <div className="space-y-3 rounded-2xl border border-[var(--danger)]/35 bg-[var(--danger-soft)] p-6">
        <div className="flex items-center gap-2 text-[var(--danger)]">
          <ShieldAlert className="h-4.5 w-4.5" />
          <h2 className="text-sm font-semibold">{t.profile.dangerZone}</h2>
        </div>
        <p className="text-xs text-[var(--fg-muted)]">{t.profile.deleteAccountHint}</p>
        <button
          type="button"
          onClick={() => setConfirmDeleteAccount(true)}
          className="rounded-xl bg-[var(--danger)] px-4 py-2 text-sm font-medium text-white hover:opacity-90 cursor-pointer"
        >
          {t.profile.deleteAccount}
        </button>
      </div>

      <ConfirmDialog
        open={Boolean(confirmRevokeId)}
        title={t.profile.revokeSession}
        description={t.profile.revokeSessionConfirm}
        confirmLabel={t.profile.revokeSession}
        busy={revokeSessionMutation.isPending}
        onCancel={() => setConfirmRevokeId(null)}
        onConfirm={() => {
          if (confirmRevokeId) revokeSessionMutation.mutate(confirmRevokeId);
        }}
      />

      <ConfirmDialog
        open={confirmLogoutAll}
        title={t.profile.logoutAll}
        description={t.profile.logoutAllConfirm}
        confirmLabel={t.profile.logoutAll}
        onCancel={() => setConfirmLogoutAll(false)}
        onConfirm={() => {
          setConfirmLogoutAll(false);
          void logoutAll();
        }}
      />

      <ConfirmDialog
        open={confirmDeleteAccount}
        title={t.profile.deleteAccount}
        description={t.profile.deleteAccountConfirm}
        confirmLabel={t.profile.deleteAccount}
        onCancel={() => setConfirmDeleteAccount(false)}
        onConfirm={() => {
          setConfirmDeleteAccount(false);
          void api.profile.delete().then(() => logout());
        }}
      />
    </div>
  );
}
