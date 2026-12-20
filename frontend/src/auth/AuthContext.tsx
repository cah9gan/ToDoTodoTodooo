import { createContext, useContext, useEffect, useState, type ReactNode } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  api,
  clearTokens,
  getAccessToken,
  getRefreshToken,
  saveTokens,
  setSessionExpiredListener,
} from '../api/client';
import type { UserProfile } from '../types';

interface AuthContextValue {
  user: UserProfile | null;
  loading: boolean;
  login: (email: string, password: string) => Promise<void>;
  register: (email: string, password: string, displayName: string, timeZoneId: string) => Promise<void>;
  logout: () => Promise<void>;
  logoutAll: () => Promise<void>;
  refreshProfile: () => Promise<void>;
  setUser: (user: UserProfile | null) => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<UserProfile | null>(null);
  const [loading, setLoading] = useState<boolean>(true);
  const queryClient = useQueryClient();

  useEffect(() => {
    setSessionExpiredListener(() => {
      setUser(null);
      queryClient.clear();
    });
    return () => setSessionExpiredListener(null);
  }, [queryClient]);

  useEffect(() => {
    const token = getAccessToken();
    if (!token && !getRefreshToken()) {
      setLoading(false);
      return;
    }

    api.profile
      .get()
      .then((profile) => setUser(profile))
      .catch(() => {
        clearTokens();
        setUser(null);
      })
      .finally(() => setLoading(false));
  }, []);

  const login = async (email: string, password: string) => {
    const data = await api.auth.login({ email, password });
    saveTokens(data.accessToken, data.refreshToken);
    setUser(data.user);
    queryClient.clear();
  };

  const register = async (email: string, password: string, displayName: string, timeZoneId: string) => {
    const data = await api.auth.register({ email, password, displayName, timeZoneId });
    saveTokens(data.accessToken, data.refreshToken);
    setUser(data.user);
    queryClient.clear();
  };

  const logout = async () => {
    const refresh = getRefreshToken();
    try {
      if (refresh) await api.auth.logout(refresh);
    } finally {
      clearTokens();
      setUser(null);
      queryClient.clear();
    }
  };

  const logoutAll = async () => {
    try {
      await api.auth.logoutAll();
    } finally {
      clearTokens();
      setUser(null);
      queryClient.clear();
    }
  };

  const refreshProfile = async () => {
    const profile = await api.profile.get();
    setUser(profile);
  };

  return (
    <AuthContext.Provider value={{ user, loading, login, register, logout, logoutAll, refreshProfile, setUser }}>
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}
