import { useSyncExternalStore } from "react";

const STORAGE_KEY: string = "area.session";

type StoredSession = { token: string; expiresAt: string };

const listeners: Set<() => void> = new Set<() => void>();

function notify() {
  listeners.forEach((listener) => listener());
}

function parseSession(raw: string): StoredSession | null {
  try {
    return JSON.parse(raw) as StoredSession | null;
  } catch {
    return null;
  }
}

export function getToken(): string | null {
  const raw: string | null = localStorage.getItem(STORAGE_KEY);
  if (!raw) return null;
  const session: StoredSession | null = parseSession(raw);
  if (session && new Date(session.expiresAt) > new Date()) return session.token;
  localStorage.removeItem(STORAGE_KEY);
  return null;
}

export function saveSession(session: StoredSession) {
  localStorage.setItem(STORAGE_KEY, JSON.stringify(session));
  notify();
}

export function clearSession() {
  localStorage.removeItem(STORAGE_KEY);
  notify();
}

function subscribe(listener: () => void) {
  listeners.add(listener);
  const onStorage = (event: StorageEvent) => event.key === STORAGE_KEY && listener();
  window.addEventListener("storage", onStorage);
  return () => {
    listeners.delete(listener);
    window.removeEventListener("storage", onStorage);
  };
}

export function useToken() {
  return useSyncExternalStore(subscribe, getToken);
}
