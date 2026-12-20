import { useState } from 'react';
import { NavLink, Outlet, useLocation } from 'react-router-dom';
import {
  BarChart3,
  CalendarDays,
  CheckCircle2,
  ListTodo,
  LogOut,
  MoreHorizontal,
  Plus,
  Tags,
  Trash2,
  User,
  X,
} from 'lucide-react';
import { useAuth } from '../auth/AuthContext';
import { useI18n } from '../i18n/I18nContext';
import { ToolbarControls } from './ToolbarControls';

interface LayoutProps {
  onNewTask: () => void;
}

export function Layout({ onNewTask }: LayoutProps) {
  const { user, logout } = useAuth();
  const { t } = useI18n();
  const location = useLocation();
  const isFullWidth = location.pathname.startsWith('/calendar');
  const [moreOpen, setMoreOpen] = useState(false);

  const primaryNav = [
    { to: '/today', label: t.nav.today, icon: CheckCircle2 },
    { to: '/calendar', label: t.nav.calendar, icon: CalendarDays },
    { to: '/tasks', label: t.nav.tasks, icon: ListTodo },
    { to: '/stats', label: t.nav.stats, icon: BarChart3 },
  ];

  const secondaryNav = [
    { to: '/categories', label: t.nav.categories, icon: Tags },
    { to: '/trash', label: t.nav.trash, icon: Trash2 },
    { to: '/profile', label: t.nav.profile, icon: User },
  ];

  const allNav = [...primaryNav, ...secondaryNav];
  const isSecondaryActive = secondaryNav.some((item) => location.pathname.startsWith(item.to));

  return (
    <div className="flex h-full min-h-screen bg-[var(--bg)] text-[var(--fg)]">
      {/* Desktop Sidebar */}
      <aside className="hidden md:flex md:w-64 md:flex-col md:border-r md:border-[var(--border)] md:bg-[var(--surface)]">
        <div className="flex h-16 items-center gap-2.5 border-b border-[var(--border)] px-5">
          <div className="flex h-8 w-8 items-center justify-center rounded-xl bg-[var(--accent)] text-white shadow-sm">
            <CalendarDays className="h-4.5 w-4.5" />
          </div>
          <span className="text-base font-semibold tracking-tight">{t.appName}</span>
        </div>

        <div className="p-4">
          <button
            type="button"
            onClick={onNewTask}
            className="flex w-full items-center justify-center gap-2 rounded-xl bg-[var(--accent)] px-4 py-2.5 text-sm font-medium text-white shadow-sm transition-colors hover:bg-[var(--accent-hover)] cursor-pointer"
          >
            <Plus className="h-4 w-4" />
            {t.nav.newTask}
          </button>
        </div>

        <nav className="flex-1 space-y-1 px-3">
          {allNav.map(({ to, label, icon: Icon }) => (
            <NavLink
              key={to}
              to={to}
              className={({ isActive }) =>
                `flex items-center gap-3 rounded-xl px-3 py-2.5 text-sm font-medium transition-colors ${
                  isActive
                    ? 'bg-[var(--accent-soft)] text-[var(--accent)]'
                    : 'text-[var(--fg-muted)] hover:bg-[var(--surface-muted)] hover:text-[var(--fg)]'
                }`
              }
            >
              <Icon className="h-4.5 w-4.5" />
              {label}
            </NavLink>
          ))}
        </nav>

        <div className="space-y-3 border-t border-[var(--border)] p-4">
          <ToolbarControls compact />
          <div className="flex items-center justify-between gap-2 rounded-xl bg-[var(--surface-muted)] px-3 py-2">
            <div className="min-w-0">
              <p className="truncate text-sm font-medium">{user?.displayName}</p>
              <p className="truncate text-xs text-[var(--fg-muted)]">{user?.email}</p>
            </div>
            <button
              type="button"
              onClick={() => void logout()}
              title={t.nav.logout}
              aria-label={t.nav.logout}
              className="rounded-lg p-1.5 text-[var(--fg-muted)] transition-colors hover:bg-[var(--surface)] hover:text-[var(--danger)] cursor-pointer"
            >
              <LogOut className="h-4 w-4" />
            </button>
          </div>
        </div>
      </aside>

      {/* Main Content */}
      <div className="flex min-w-0 flex-1 flex-col">
        {/* Mobile Header */}
        <header className="flex h-14 items-center justify-between border-b border-[var(--border)] bg-[var(--surface)] px-4 md:hidden">
          <div className="flex items-center gap-2">
            <div className="flex h-7 w-7 items-center justify-center rounded-lg bg-[var(--accent)] text-white">
              <CalendarDays className="h-4 w-4" />
            </div>
            <span className="text-sm font-semibold">{t.appName}</span>
          </div>
          <div className="flex items-center gap-2">
            <ToolbarControls compact />
            <button
              type="button"
              onClick={onNewTask}
              aria-label={t.nav.newTask}
              className="flex h-8 w-8 items-center justify-center rounded-lg bg-[var(--accent)] text-white cursor-pointer"
            >
              <Plus className="h-4 w-4" />
            </button>
          </div>
        </header>

        <main
          className={`flex-1 overflow-y-auto ${
            isFullWidth
              ? 'px-3 py-4 pb-20 md:px-5 md:py-4 md:pb-4'
              : 'px-4 py-6 pb-24 md:px-8 md:py-8 md:pb-8'
          }`}
        >
          <div className={isFullWidth ? 'flex min-h-full w-full flex-col' : 'mx-auto max-w-6xl'}>
            <Outlet />
          </div>
        </main>

        {/* Mobile "More" Drawer */}
        {moreOpen && (
          <div
            className="fixed inset-0 z-30 flex items-end bg-black/40 md:hidden"
            onClick={() => setMoreOpen(false)}
          >
            <div
              className="w-full rounded-t-3xl border-t border-[var(--border)] bg-[var(--surface)] p-4 pb-20 shadow-xl"
              onClick={(e) => e.stopPropagation()}
            >
              <div className="mb-3 flex items-center justify-between px-2">
                <span className="text-sm font-semibold">{t.nav.more}</span>
                <button
                  type="button"
                  onClick={() => setMoreOpen(false)}
                  className="rounded-lg p-1 text-[var(--fg-muted)] hover:bg-[var(--surface-muted)] cursor-pointer"
                >
                  <X className="h-4 w-4" />
                </button>
              </div>
              <div className="space-y-1">
                {secondaryNav.map(({ to, label, icon: Icon }) => (
                  <NavLink
                    key={to}
                    to={to}
                    onClick={() => setMoreOpen(false)}
                    className={({ isActive }) =>
                      `flex items-center gap-3 rounded-xl px-3 py-3 text-sm font-medium ${
                        isActive
                          ? 'bg-[var(--accent-soft)] text-[var(--accent)]'
                          : 'text-[var(--fg)] hover:bg-[var(--surface-muted)]'
                      }`
                    }
                  >
                    <Icon className="h-4.5 w-4.5" />
                    {label}
                  </NavLink>
                ))}
                <button
                  type="button"
                  onClick={() => {
                    setMoreOpen(false);
                    void logout();
                  }}
                  className="flex w-full items-center gap-3 rounded-xl px-3 py-3 text-left text-sm font-medium text-[var(--danger)] hover:bg-[var(--danger-soft)] cursor-pointer"
                >
                  <LogOut className="h-4.5 w-4.5" />
                  {t.nav.logout}
                </button>
              </div>
            </div>
          </div>
        )}

        {/* Mobile Bottom Tab Bar (4 primary + More) */}
        <nav className="fixed inset-x-0 bottom-0 z-20 flex border-t border-[var(--border)] bg-[var(--surface)] md:hidden">
          {primaryNav.map(({ to, label, icon: Icon }) => (
            <NavLink
              key={to}
              to={to}
              onClick={() => setMoreOpen(false)}
              className={({ isActive }) =>
                `flex flex-1 flex-col items-center gap-1 py-2.5 text-[10px] font-medium ${
                  isActive ? 'text-[var(--accent)]' : 'text-[var(--fg-muted)]'
                }`
              }
            >
              <Icon className="h-4.5 w-4.5" />
              <span className="truncate">{label}</span>
            </NavLink>
          ))}
          <button
            type="button"
            onClick={() => setMoreOpen((v) => !v)}
            className={`flex flex-1 flex-col items-center gap-1 py-2.5 text-[10px] font-medium cursor-pointer ${
              moreOpen || isSecondaryActive ? 'text-[var(--accent)]' : 'text-[var(--fg-muted)]'
            }`}
          >
            <MoreHorizontal className="h-4.5 w-4.5" />
            <span className="truncate">{t.nav.more}</span>
          </button>
        </nav>
      </div>
    </div>
  );
}
