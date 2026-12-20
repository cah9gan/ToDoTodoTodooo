import { useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { api } from './api/client';
import { useAuth } from './auth/AuthContext';
import { Layout } from './components/Layout';
import { TaskModal } from './components/TaskModal';
import { useI18n } from './i18n/I18nContext';
import { AuthPage } from './pages/AuthPage';
import { CalendarPage } from './pages/CalendarPage';
import { CategoriesPage } from './pages/CategoriesPage';
import { ProfilePage } from './pages/ProfilePage';
import { StatsPage } from './pages/StatsPage';
import { TasksPage } from './pages/TasksPage';
import { TodayPage } from './pages/TodayPage';
import { TokenActionPage } from './pages/TokenActionPage';
import { TrashPage } from './pages/TrashPage';

function ProtectedApp() {
  const { user, loading } = useAuth();
  const { t } = useI18n();
  const queryClient = useQueryClient();

  const [modalOpen, setModalOpen] = useState(false);
  const [editingTaskId, setEditingTaskId] = useState<string | null>(null);
  const [defaultDate, setDefaultDate] = useState<string | undefined>(undefined);
  const [defaultStartTime, setDefaultStartTime] = useState<string | undefined>(undefined);
  const [defaultEndTime, setDefaultEndTime] = useState<string | undefined>(undefined);

  const { data: categories = [] } = useQuery({
    queryKey: ['categories'],
    queryFn: () => api.categories.getAll(),
    enabled: Boolean(user),
  });

  if (loading) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-[var(--bg)] text-sm text-[var(--fg-muted)]">
        {t.common.loading}
      </div>
    );
  }

  if (!user) {
    return <Navigate to="/auth" replace />;
  }

  const openCreate = (date?: string, startTime?: string, endTime?: string) => {
    setEditingTaskId(null);
    setDefaultDate(date);
    setDefaultStartTime(startTime);
    setDefaultEndTime(endTime);
    setModalOpen(true);
  };

  const openEdit = (taskId: string) => {
    setEditingTaskId(taskId);
    setDefaultDate(undefined);
    setDefaultStartTime(undefined);
    setDefaultEndTime(undefined);
    setModalOpen(true);
  };

  const handleSaved = () => {
    void queryClient.invalidateQueries({ queryKey: ['today'] });
    void queryClient.invalidateQueries({ queryKey: ['calendar'] });
    void queryClient.invalidateQueries({ queryKey: ['tasks'] });
    void queryClient.invalidateQueries({ queryKey: ['stats'] });
    void queryClient.invalidateQueries({ queryKey: ['trash'] });
  };

  return (
    <>
      <Routes>
        <Route element={<Layout onNewTask={() => openCreate()} />}>
          <Route
            path="/today"
            element={
              <TodayPage categories={categories} onCreateTask={openCreate} onEditTask={openEdit} />
            }
          />
          <Route
            path="/calendar"
            element={
              <CalendarPage categories={categories} onCreateTask={openCreate} onEditTask={openEdit} />
            }
          />
          <Route
            path="/tasks"
            element={
              <TasksPage
                categories={categories}
                timeZoneId={user.timeZoneId}
                onCreateTask={() => openCreate()}
                onEditTask={openEdit}
              />
            }
          />
          <Route path="/stats" element={<StatsPage />} />
          <Route path="/categories" element={<CategoriesPage categories={categories} />} />
          <Route path="/trash" element={<TrashPage />} />
          <Route path="/profile" element={<ProfilePage />} />
          <Route path="*" element={<Navigate to="/today" replace />} />
        </Route>
      </Routes>

      <TaskModal
        open={modalOpen}
        taskId={editingTaskId}
        defaultDate={defaultDate}
        defaultStartTime={defaultStartTime}
        defaultEndTime={defaultEndTime}
        timeZoneId={user.timeZoneId}
        categories={categories}
        onClose={() => setModalOpen(false)}
        onSaved={handleSaved}
      />
    </>
  );
}

export default function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route path="/auth" element={<AuthPage />} />
        <Route path="/verify-email" element={<TokenActionPage mode="verify-email" />} />
        <Route path="/reset-password" element={<TokenActionPage mode="reset-password" />} />
        <Route path="/confirm-email-change" element={<TokenActionPage mode="confirm-email-change" />} />
        <Route path="/*" element={<ProtectedApp />} />
      </Routes>
    </BrowserRouter>
  );
}
