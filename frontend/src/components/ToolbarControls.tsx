import { Moon, Sun } from 'lucide-react';
import { useI18n } from '../i18n/I18nContext';
import { localeLabels, type Locale } from '../i18n/translations';
import { useTheme } from '../theme/ThemeContext';

const LOCALES: Locale[] = ['ru', 'en', 'fr'];

export function ToolbarControls({ compact = false }: { compact?: boolean }) {
  const { locale, setLocale, t } = useI18n();
  const { theme, toggleTheme } = useTheme();

  return (
    <div className="flex items-center gap-2">
      <div
        className="flex items-center rounded-lg border border-[var(--border)] bg-[var(--surface-muted)] p-0.5"
        role="group"
        aria-label="Language"
      >
        {LOCALES.map((code) => (
          <button
            key={code}
            type="button"
            onClick={() => setLocale(code)}
            className={`rounded-md px-2 py-1 text-xs font-medium transition-colors cursor-pointer ${
              locale === code
                ? 'bg-[var(--surface)] text-[var(--fg)] shadow-xs'
                : 'text-[var(--fg-muted)] hover:text-[var(--fg)]'
            }`}
          >
            {localeLabels[code]}
          </button>
        ))}
      </div>

      <button
        type="button"
        onClick={toggleTheme}
        title={t.theme.toggle}
        aria-label={t.theme.toggle}
        className={`flex items-center justify-center gap-1.5 rounded-lg border border-[var(--border)] bg-[var(--surface)] text-[var(--fg-muted)] transition-colors hover:bg-[var(--surface-muted)] hover:text-[var(--fg)] cursor-pointer ${
          compact ? 'h-8 w-8' : 'h-8 px-2.5 text-xs font-medium'
        }`}
      >
        {theme === 'dark' ? <Sun className="h-4 w-4" /> : <Moon className="h-4 w-4" />}
        {!compact && <span>{theme === 'dark' ? t.theme.light : t.theme.dark}</span>}
      </button>
    </div>
  );
}
