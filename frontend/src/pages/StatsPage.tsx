import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import {
  Bar,
  BarChart,
  CartesianGrid,
  Cell,
  Legend,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { api } from '../api/client';
import { useI18n } from '../i18n/I18nContext';
import { addDaysIso, formatDateIso, formatReadableDate } from '../utils/dates';

const PRIORITY_COLORS = {
  High: '#EF4444',
  Medium: '#F59E0B',
  Low: '#64748B',
};

export function StatsPage() {
  const { t, locale } = useI18n();
  const todayIso = formatDateIso(new Date());
  const firstOfMonth = `${todayIso.slice(0, 8)}01`;

  const [from, setFrom] = useState(addDaysIso(todayIso, -29));
  const [to, setTo] = useState(todayIso);

  const { data, isLoading } = useQuery({
    queryKey: ['stats', from, to],
    queryFn: () => api.stats.get(from, to),
  });

  const applyPreset = (days: number | 'month') => {
    if (days === 'month') {
      setFrom(firstOfMonth);
      setTo(todayIso);
    } else {
      setFrom(addDaysIso(todayIso, -(days - 1)));
      setTo(todayIso);
    }
  };

  const dailyData =
    data?.daily.map((d) => ({
      ...d,
      label: formatReadableDate(d.date, locale, { day: 'numeric', month: 'short' }),
    })) ?? [];

  const categoryData =
    data?.byCategory.map((c) => ({
      ...c,
      displayName: c.categoryId ? c.name : t.stats.uncategorized,
    })) ?? [];

  const priorityData =
    data?.byPriority.map((p) => ({
      ...p,
      label: t.priority[p.priority],
      fill: PRIORITY_COLORS[p.priority],
    })) ?? [];

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-4 lg:flex-row lg:items-end lg:justify-between">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight">{t.stats.title}</h1>
          <p className="mt-1 text-sm text-[var(--fg-muted)]">{t.stats.subtitle}</p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={() => applyPreset(7)}
            className="rounded-xl border border-[var(--border)] bg-[var(--surface)] px-3 py-1.5 text-xs font-medium hover:bg-[var(--surface-muted)] cursor-pointer"
          >
            {t.stats.preset7}
          </button>
          <button
            type="button"
            onClick={() => applyPreset(30)}
            className="rounded-xl border border-[var(--border)] bg-[var(--surface)] px-3 py-1.5 text-xs font-medium hover:bg-[var(--surface-muted)] cursor-pointer"
          >
            {t.stats.preset30}
          </button>
          <button
            type="button"
            onClick={() => applyPreset('month')}
            className="rounded-xl border border-[var(--border)] bg-[var(--surface)] px-3 py-1.5 text-xs font-medium hover:bg-[var(--surface-muted)] cursor-pointer"
          >
            {t.stats.presetMonth}
          </button>
          <input
            type="date"
            value={from}
            onChange={(e) => setFrom(e.target.value)}
            className="rounded-xl border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5 text-xs"
          />
          <span className="text-xs text-[var(--fg-muted)]">–</span>
          <input
            type="date"
            value={to}
            onChange={(e) => setTo(e.target.value)}
            className="rounded-xl border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5 text-xs"
          />
        </div>
      </div>

      {isLoading && (
        <div className="grid grid-cols-2 gap-3 sm:grid-cols-5">
          {Array.from({ length: 5 }).map((_, i) => (
            <div key={i} className="skeleton h-20 rounded-2xl" />
          ))}
        </div>
      )}

      {data && (
        <>
          <div className="grid grid-cols-2 gap-3 sm:grid-cols-5">
            <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-4">
              <p className="text-xs text-[var(--fg-muted)]">{t.stats.totalPlanned}</p>
              <p className="mt-1 text-2xl font-semibold">{data.summary.totalPlanned}</p>
            </div>
            <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-4">
              <p className="text-xs text-[var(--fg-muted)]">{t.stats.completed}</p>
              <p className="mt-1 text-2xl font-semibold text-[var(--success)]">{data.summary.completed}</p>
            </div>
            <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-4">
              <p className="text-xs text-[var(--fg-muted)]">{t.stats.overdue}</p>
              <p className="mt-1 text-2xl font-semibold text-[var(--danger)]">{data.summary.overdue}</p>
            </div>
            <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-4">
              <p className="text-xs text-[var(--fg-muted)]">{t.stats.cancelled}</p>
              <p className="mt-1 text-2xl font-semibold text-[var(--fg-muted)]">{data.summary.cancelled}</p>
            </div>
            <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-4">
              <p className="text-xs text-[var(--fg-muted)]">{t.stats.completionRate}</p>
              <p className="mt-1 text-2xl font-semibold text-[var(--accent)]">{data.summary.completionRate}%</p>
            </div>
          </div>

          {/* Daily Activity Chart */}
          <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-5">
            <h2 className="mb-4 text-sm font-semibold">{t.stats.dailyChart}</h2>
            {dailyData.length === 0 ? (
              <p className="py-10 text-center text-sm text-[var(--fg-muted)]">{t.stats.noData}</p>
            ) : (
              <div className="h-72 w-full">
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart data={dailyData}>
                    <CartesianGrid strokeDasharray="3 3" stroke="var(--border)" />
                    <XAxis dataKey="label" tick={{ fill: 'var(--fg-muted)', fontSize: 11 }} />
                    <YAxis allowDecimals={false} tick={{ fill: 'var(--fg-muted)', fontSize: 11 }} />
                    <Tooltip
                      contentStyle={{
                        backgroundColor: 'var(--surface)',
                        borderColor: 'var(--border)',
                        borderRadius: '12px',
                        color: 'var(--fg)',
                        fontSize: '12px',
                      }}
                    />
                    <Legend wrapperStyle={{ fontSize: '12px' }} />
                    <Bar dataKey="total" name={t.stats.totalPlanned} fill="var(--accent)" radius={[6, 6, 0, 0]} />
                    <Bar dataKey="completed" name={t.stats.completed} fill="var(--success)" radius={[6, 6, 0, 0]} />
                    <Bar dataKey="overdue" name={t.stats.overdue} fill="var(--danger)" radius={[6, 6, 0, 0]} />
                  </BarChart>
                </ResponsiveContainer>
              </div>
            )}
          </div>

          <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
            {/* By Category */}
            <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-5">
              <h2 className="mb-4 text-sm font-semibold">{t.stats.byCategory}</h2>
              {categoryData.length === 0 ? (
                <p className="py-8 text-center text-sm text-[var(--fg-muted)]">{t.stats.noData}</p>
              ) : (
                <div className="h-64 w-full">
                  <ResponsiveContainer width="100%" height="100%">
                    <BarChart data={categoryData} layout="vertical" margin={{ left: 20 }}>
                      <CartesianGrid strokeDasharray="3 3" stroke="var(--border)" />
                      <XAxis type="number" allowDecimals={false} tick={{ fill: 'var(--fg-muted)', fontSize: 11 }} />
                      <YAxis
                        type="category"
                        dataKey="displayName"
                        width={90}
                        tick={{ fill: 'var(--fg-muted)', fontSize: 11 }}
                      />
                      <Tooltip
                        contentStyle={{
                          backgroundColor: 'var(--surface)',
                          borderColor: 'var(--border)',
                          borderRadius: '12px',
                          color: 'var(--fg)',
                          fontSize: '12px',
                        }}
                      />
                      <Bar dataKey="total" name={t.stats.totalPlanned} radius={[0, 6, 6, 0]}>
                        {categoryData.map((entry, idx) => (
                          <Cell key={idx} fill={entry.colorHex} />
                        ))}
                      </Bar>
                    </BarChart>
                  </ResponsiveContainer>
                </div>
              )}
            </div>

            {/* By Priority */}
            <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-5">
              <h2 className="mb-4 text-sm font-semibold">{t.stats.byPriority}</h2>
              <div className="h-64 w-full">
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart data={priorityData}>
                    <CartesianGrid strokeDasharray="3 3" stroke="var(--border)" />
                    <XAxis dataKey="label" tick={{ fill: 'var(--fg-muted)', fontSize: 11 }} />
                    <YAxis allowDecimals={false} tick={{ fill: 'var(--fg-muted)', fontSize: 11 }} />
                    <Tooltip
                      contentStyle={{
                        backgroundColor: 'var(--surface)',
                        borderColor: 'var(--border)',
                        borderRadius: '12px',
                        color: 'var(--fg)',
                        fontSize: '12px',
                      }}
                    />
                    <Bar dataKey="total" name={t.stats.totalPlanned} radius={[6, 6, 0, 0]}>
                      {priorityData.map((entry, idx) => (
                        <Cell key={idx} fill={entry.fill} />
                      ))}
                    </Bar>
                    <Bar dataKey="completed" name={t.stats.completed} fill="var(--success)" radius={[6, 6, 0, 0]} />
                  </BarChart>
                </ResponsiveContainer>
              </div>
            </div>
          </div>
        </>
      )}
    </div>
  );
}
