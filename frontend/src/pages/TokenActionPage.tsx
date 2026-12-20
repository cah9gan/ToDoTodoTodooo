import { useEffect, useState, type FormEvent } from 'react';
import { CheckCircle2, CalendarDays, Loader2, XCircle } from 'lucide-react';
import { Link, useSearchParams } from 'react-router-dom';
import { api, ApiError } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { ToolbarControls } from '../components/ToolbarControls';
import { useI18n } from '../i18n/I18nContext';

type TokenActionMode = 'verify-email' | 'reset-password' | 'confirm-email-change';

interface TokenActionPageProps {
  mode: TokenActionMode;
}

export function TokenActionPage({ mode }: TokenActionPageProps) {
  const [searchParams] = useSearchParams();
  const { user, refreshProfile } = useAuth();
  const { t } = useI18n();

  const token = searchParams.get('token')?.trim() ?? '';
  const [newPassword, setNewPassword] = useState('');
  const [state, setState] = useState<'idle' | 'loading' | 'success' | 'error'>(
    mode === 'reset-password' ? 'idle' : token ? 'loading' : 'error',
  );
  const [errorMsg, setErrorMsg] = useState<string | null>(
    token ? null : t.emailAction.missingToken,
  );

  useEffect(() => {
    if (mode === 'reset-password' || !token) return;

    let cancelled = false;
    setState('loading');
    setErrorMsg(null);

    const run = async () => {
      try {
        if (mode === 'verify-email') {
          await api.auth.verifyEmail(token);
        } else {
          await api.auth.confirmEmailChange(token);
        }
        if (user) {
          await refreshProfile().catch(() => undefined);
        }
        if (!cancelled) setState('success');
      } catch (err) {
        if (!cancelled) {
          setErrorMsg(err instanceof ApiError ? err.message : t.common.error);
          setState('error');
        }
      }
    };

    void run();
    return () => {
      cancelled = true;
    };
  }, [mode, token]); // eslint-disable-line react-hooks/exhaustive-deps

  const handleResetSubmit = async (e: FormEvent) => {
    e.preventDefault();
    if (!token) {
      setErrorMsg(t.emailAction.missingToken);
      setState('error');
      return;
    }

    setState('loading');
    setErrorMsg(null);
    try {
      await api.auth.resetPassword(token, newPassword);
      setState('success');
    } catch (err) {
      setErrorMsg(err instanceof ApiError ? err.message : t.common.error);
      setState('error');
    }
  };

  const title =
    mode === 'verify-email'
      ? t.emailAction.verifyTitle
      : mode === 'confirm-email-change'
        ? t.emailAction.changeEmailTitle
        : t.auth.resetTitle;

  const successText =
    mode === 'verify-email'
      ? t.profile.verifySuccess
      : mode === 'confirm-email-change'
        ? t.emailAction.changeEmailSuccess
        : t.auth.resetDone;

  return (
    <div className="flex min-h-screen flex-col bg-[var(--bg)] text-[var(--fg)]">
      <div className="flex items-center justify-between px-6 py-4">
        <div className="flex items-center gap-2.5">
          <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-[var(--accent)] text-white shadow-sm">
            <CalendarDays className="h-5 w-5" />
          </div>
          <span className="text-sm font-semibold">{t.appName}</span>
        </div>
        <ToolbarControls compact />
      </div>

      <div className="flex flex-1 items-center justify-center px-4 pb-16">
        <div className="w-full max-w-md rounded-3xl border border-[var(--border)] bg-[var(--surface)] p-8 shadow-sm">
          <h1 className="text-xl font-semibold tracking-tight">{title}</h1>

          {mode === 'reset-password' && state !== 'success' && (
            <form onSubmit={handleResetSubmit} className="mt-5 space-y-4">
              {errorMsg && (
                <div className="rounded-xl bg-[var(--danger-soft)] px-3.5 py-2.5 text-xs font-medium text-[var(--danger)]">
                  {errorMsg}
                </div>
              )}
              <div>
                <label className="mb-1.5 block text-xs font-medium text-[var(--fg-muted)]">
                  {t.auth.newPassword}
                </label>
                <input
                  type="password"
                  required
                  minLength={8}
                  value={newPassword}
                  onChange={(e) => setNewPassword(e.target.value)}
                  placeholder={t.auth.minPasswordHint}
                  className="w-full rounded-xl border border-[var(--border)] bg-[var(--surface-muted)] px-3.5 py-2.5 text-sm focus:border-[var(--accent)] focus:bg-[var(--surface)] focus:outline-none"
                />
              </div>
              <button
                type="submit"
                disabled={state === 'loading' || !token}
                className="w-full rounded-xl bg-[var(--accent)] px-4 py-2.5 text-sm font-medium text-white hover:bg-[var(--accent-hover)] disabled:opacity-60 cursor-pointer"
              >
                {state === 'loading' ? t.common.loading : t.auth.saveNewPassword}
              </button>
            </form>
          )}

          {mode !== 'reset-password' && state === 'loading' && (
            <div className="mt-6 flex items-center gap-3 text-sm text-[var(--fg-muted)]">
              <Loader2 className="h-5 w-5 animate-spin text-[var(--accent)]" />
              <span>{t.common.loading}</span>
            </div>
          )}

          {state === 'success' && (
            <div className="mt-6 space-y-4">
              <div className="flex items-start gap-2.5 rounded-xl bg-[var(--success-soft)] p-3.5 text-sm text-[var(--success)]">
                <CheckCircle2 className="mt-0.5 h-5 w-5 shrink-0" />
                <span>{successText}</span>
              </div>
              <Link
                to={user ? '/today' : '/auth'}
                className="inline-flex w-full items-center justify-center rounded-xl bg-[var(--accent)] px-4 py-2.5 text-sm font-medium text-white hover:bg-[var(--accent-hover)]"
              >
                {user ? t.nav.today : t.auth.backToLogin}
              </Link>
            </div>
          )}

          {mode !== 'reset-password' && state === 'error' && (
            <div className="mt-6 space-y-4">
              <div className="flex items-start gap-2.5 rounded-xl bg-[var(--danger-soft)] p-3.5 text-sm text-[var(--danger)]">
                <XCircle className="mt-0.5 h-5 w-5 shrink-0" />
                <span>{errorMsg ?? t.common.error}</span>
              </div>
              <Link
                to={user ? '/profile' : '/auth'}
                className="inline-flex w-full items-center justify-center rounded-xl border border-[var(--border)] bg-[var(--surface-muted)] px-4 py-2.5 text-sm font-medium hover:opacity-90"
              >
                {user ? t.nav.profile : t.auth.backToLogin}
              </Link>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
