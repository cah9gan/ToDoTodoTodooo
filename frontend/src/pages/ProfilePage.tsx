import { useState, type FormEvent } from 'react';
import { CheckCircle2, LogOut, ShieldAlert } from 'lucide-react';
import { api, ApiError } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { ToolbarControls } from '../components/ToolbarControls';
import { useI18n } from '../i18n/I18nContext';
import { COMMON_TIME_ZONES } from '../utils/dates';

export function ProfilePage() {
  const { user, refreshProfile, logoutAll, logout } = useAuth();
  const { t } = useI18n();

  const tzOptions = user && !COMMON_TIME_ZONES.includes(user.timeZoneId)
    ? [user.timeZoneId, ...COMMON_TIME_ZONES]
    : COMMON_TIME_ZONES;

  const [displayName, setDisplayName] = useState(user?.displayName ?? '');
  const [timeZoneId, setTimeZoneId] = useState(user?.timeZoneId ?? 'UTC');
  const [profileMsg, setProfileMsg] = useState<string | null>(null);
  const [profileErr, setProfileErr] = useState<string | null>(null);

  const [verifyToken, setVerifyToken] = useState('');
  const [verifyMsg, setVerifyMsg] = useState<string | null>(null);
  const [verifyErr, setVerifyErr] = useState<string | null>(null);

  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [pwdMsg, setPwdMsg] = useState<string | null>(null);
  const [pwdErr, setPwdErr] = useState<string | null>(null);

  const handleSaveProfile = async (e: FormEvent) => {
    e.preventDefault();
    setProfileMsg(null);
    setProfileErr(null);
    try {
      await api.profile.update({ displayName: displayName.trim(), timeZoneId });
      await refreshProfile();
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

  const handleChangePassword = async (e: FormEvent) => {
    e.preventDefault();
    setPwdMsg(null);
    setPwdErr(null);
    try {
      await api.profile.changePassword({ currentPassword, newPassword });
      setCurrentPassword('');
      setNewPassword('');
      setPwdMsg(t.profile.passwordChanged);
    } catch (err) {
      setPwdErr(err instanceof ApiError ? err.message : t.common.error);
    }
  };

  const handleDeleteAccount = async () => {
    if (!window.confirm(t.profile.deleteAccountConfirm)) return;
    await api.profile.delete();
    await logout();
  };

  const inputCls =
    'w-full rounded-xl border border-[var(--border)] bg-[var(--surface-muted)] px-3 py-2 text-sm text-[var(--fg)] focus:border-[var(--accent)] focus:bg-[var(--surface)] focus:outline-none';
  const labelCls = 'mb-1 block text-xs font-medium text-[var(--fg-muted)]';

  return (
    <div className="max-w-2xl space-y-6">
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
          <p className="text-sm font-medium">{user?.email}</p>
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
              className="shrink-0 rounded-xl border border-[var(--border)] px-3 py-2 text-xs font-medium hover:bg-[var(--surface-muted)] cursor-pointer"
            >
              {t.profile.resendVerify}
            </button>
          </div>
        </form>
      )}

      {/* Password change */}
      <form
        onSubmit={handleChangePassword}
        className="space-y-4 rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6"
      >
        <h2 className="text-base font-semibold">{t.profile.passwordSection}</h2>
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

      {/* Sessions */}
      <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6">
        <h2 className="text-base font-semibold">{t.profile.sessionsSection}</h2>
        <button
          type="button"
          onClick={() => void logoutAll()}
          className="inline-flex items-center gap-2 rounded-xl border border-[var(--border)] px-4 py-2 text-sm font-medium hover:bg-[var(--surface-muted)] cursor-pointer"
        >
          <LogOut className="h-4 w-4" />
          {t.profile.logoutAll}
        </button>
      </div>

      {/* Danger zone */}
      <div className="space-y-3 rounded-2xl border border-[var(--danger)]/30 bg-[var(--danger-soft)]/50 p-6">
        <div className="flex items-center gap-2 text-[var(--danger)]">
          <ShieldAlert className="h-4.5 w-4.5" />
          <h2 className="text-base font-semibold">{t.profile.dangerZone}</h2>
        </div>
        <p className="text-xs text-[var(--fg-muted)]">{t.profile.deleteAccountHint}</p>
        <button
          type="button"
          onClick={() => void handleDeleteAccount()}
          className="rounded-xl bg-[var(--danger)] px-4 py-2 text-sm font-medium text-white hover:opacity-90 cursor-pointer"
        >
          {t.profile.deleteAccount}
        </button>
      </div>
    </div>
  );
}
