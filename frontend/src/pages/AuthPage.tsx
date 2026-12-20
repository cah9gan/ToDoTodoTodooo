import { useState, type FormEvent } from 'react';
import { CalendarDays } from 'lucide-react';
import { Navigate } from 'react-router-dom';
import { api, ApiError } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { ToolbarControls } from '../components/ToolbarControls';
import { useI18n } from '../i18n/I18nContext';
import { COMMON_TIME_ZONES, detectBrowserTimeZone } from '../utils/dates';

type AuthMode = 'login' | 'register' | 'forgot' | 'reset';

export function AuthPage() {
  const { user, login, register } = useAuth();
  const { t } = useI18n();

  const browserTz = detectBrowserTimeZone();
  const timeZoneOptions = COMMON_TIME_ZONES.includes(browserTz)
    ? COMMON_TIME_ZONES
    : [browserTz, ...COMMON_TIME_ZONES];

  const [mode, setMode] = useState<AuthMode>('login');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [timeZoneId, setTimeZoneId] = useState(browserTz);
  const [resetToken, setResetToken] = useState('');
  const [newPassword, setNewPassword] = useState('');

  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [info, setInfo] = useState<string | null>(null);

  if (user) {
    return <Navigate to="/today" replace />;
  }

  const switchMode = (next: AuthMode) => {
    setMode(next);
    setError(null);
    setInfo(null);
  };

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    setInfo(null);
    setBusy(true);

    try {
      if (mode === 'login') {
        await login(email, password);
      } else if (mode === 'register') {
        await register(email, password, displayName, timeZoneId);
      } else if (mode === 'forgot') {
        await api.auth.forgotPassword(email);
        setInfo(t.auth.forgotSent);
      } else if (mode === 'reset') {
        await api.auth.resetPassword(resetToken, newPassword);
        setInfo(t.auth.resetDone);
        setMode('login');
        setPassword('');
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t.common.error);
    } finally {
      setBusy(false);
    }
  };

  const inputCls =
    'w-full rounded-xl border border-[var(--border)] bg-[var(--surface-muted)] px-3.5 py-2.5 text-sm text-[var(--fg)] focus:border-[var(--accent)] focus:bg-[var(--surface)] focus:outline-none';
  const labelCls = 'mb-1.5 block text-xs font-medium text-[var(--fg-muted)]';

  const heading =
    mode === 'login'
      ? [t.auth.loginTitle, t.auth.loginSubtitle]
      : mode === 'register'
        ? [t.auth.registerTitle, t.auth.registerSubtitle]
        : mode === 'forgot'
          ? [t.auth.forgotTitle, t.auth.forgotSubtitle]
          : [t.auth.resetTitle, t.auth.resetSubtitle];

  return (
    <div className="flex min-h-screen flex-col bg-[var(--bg)] text-[var(--fg)]">
      <div className="flex items-center justify-between px-6 py-4">
        <div className="flex items-center gap-2.5">
          <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-[var(--accent)] text-white shadow-sm">
            <CalendarDays className="h-5 w-5" />
          </div>
          <div>
            <p className="text-sm font-semibold leading-tight">{t.appName}</p>
            <p className="text-xs text-[var(--fg-muted)]">{t.tagline}</p>
          </div>
        </div>
        <ToolbarControls compact />
      </div>

      <div className="flex flex-1 items-center justify-center px-4 pb-16">
        <div className="w-full max-w-md rounded-3xl border border-[var(--border)] bg-[var(--surface)] p-8 shadow-sm">
          <h1 className="text-2xl font-semibold tracking-tight">{heading[0]}</h1>
          <p className="mt-1.5 text-sm text-[var(--fg-muted)]">{heading[1]}</p>

          <form onSubmit={handleSubmit} className="mt-6 space-y-4">
            {error && (
              <div className="rounded-xl bg-[var(--danger-soft)] px-3.5 py-2.5 text-xs font-medium text-[var(--danger)]">
                {error}
              </div>
            )}
            {info && (
              <div className="rounded-xl bg-[var(--success-soft)] px-3.5 py-2.5 text-xs font-medium text-[var(--success)]">
                {info}
              </div>
            )}

            {mode === 'register' && (
              <div>
                <label className={labelCls}>{t.auth.displayName}</label>
                <input
                  required
                  value={displayName}
                  onChange={(e) => setDisplayName(e.target.value)}
                  className={inputCls}
                />
              </div>
            )}

            {mode !== 'reset' && (
              <div>
                <label className={labelCls}>{t.auth.email}</label>
                <input
                  type="email"
                  required
                  autoComplete="email"
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  className={inputCls}
                />
              </div>
            )}

            {(mode === 'login' || mode === 'register') && (
              <div>
                <label className={labelCls}>{t.auth.password}</label>
                <input
                  type="password"
                  required
                  minLength={mode === 'register' ? 8 : undefined}
                  autoComplete={mode === 'login' ? 'current-password' : 'new-password'}
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  className={inputCls}
                />
                {mode === 'register' && (
                  <p className="mt-1 text-[11px] text-[var(--fg-muted)]">{t.auth.minPasswordHint}</p>
                )}
              </div>
            )}

            {mode === 'register' && (
              <div>
                <label className={labelCls}>{t.auth.timeZone}</label>
                <select
                  value={timeZoneId}
                  onChange={(e) => setTimeZoneId(e.target.value)}
                  className={inputCls}
                >
                  {timeZoneOptions.map((tz) => (
                    <option key={tz} value={tz}>
                      {tz}
                    </option>
                  ))}
                </select>
              </div>
            )}

            {mode === 'reset' && (
              <>
                <div>
                  <label className={labelCls}>{t.auth.token}</label>
                  <input
                    required
                    value={resetToken}
                    onChange={(e) => setResetToken(e.target.value)}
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
              </>
            )}

            <button
              type="submit"
              disabled={busy}
              className="w-full rounded-xl bg-[var(--accent)] px-4 py-2.5 text-sm font-medium text-white shadow-sm transition-colors hover:bg-[var(--accent-hover)] disabled:opacity-60 cursor-pointer"
            >
              {mode === 'login'
                ? t.auth.signIn
                : mode === 'register'
                  ? t.auth.signUp
                  : mode === 'forgot'
                    ? t.auth.sendReset
                    : t.auth.saveNewPassword}
            </button>
          </form>

          <div className="mt-6 flex flex-col gap-2 text-center text-xs text-[var(--fg-muted)]">
            {mode === 'login' && (
              <>
                <button
                  type="button"
                  onClick={() => switchMode('forgot')}
                  className="hover:text-[var(--accent)] cursor-pointer"
                >
                  {t.auth.forgotLink}
                </button>
                <p>
                  {t.auth.noAccount}{' '}
                  <button
                    type="button"
                    onClick={() => switchMode('register')}
                    className="font-medium text-[var(--accent)] hover:underline cursor-pointer"
                  >
                    {t.auth.signUp}
                  </button>
                </p>
              </>
            )}

            {mode === 'register' && (
              <p>
                {t.auth.haveAccount}{' '}
                <button
                  type="button"
                  onClick={() => switchMode('login')}
                  className="font-medium text-[var(--accent)] hover:underline cursor-pointer"
                >
                  {t.auth.signIn}
                </button>
              </p>
            )}

            {mode === 'forgot' && (
              <>
                <button
                  type="button"
                  onClick={() => switchMode('reset')}
                  className="font-medium text-[var(--accent)] hover:underline cursor-pointer"
                >
                  {t.auth.haveToken}
                </button>
                <button
                  type="button"
                  onClick={() => switchMode('login')}
                  className="hover:text-[var(--fg)] cursor-pointer"
                >
                  {t.auth.backToLogin}
                </button>
              </>
            )}

            {mode === 'reset' && (
              <button
                type="button"
                onClick={() => switchMode('login')}
                className="hover:text-[var(--fg)] cursor-pointer"
              >
                {t.auth.backToLogin}
              </button>
            )}
          </div>
        </div>
      </div>
    </div>
  );
}
