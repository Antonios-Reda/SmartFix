import axios, { type AxiosInstance, type AxiosRequestConfig, type InternalAxiosRequestConfig } from 'axios';
import i18n from '@/i18n';
import { toApiError } from './errors';

export const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL ?? '').replace(/\/$/, '');
const CSRF_HEADER = 'X-CSRF-Token';
const CSRF_COOKIE = 'XSRF-TOKEN';
const UNSAFE_METHODS = new Set(['post', 'put', 'patch', 'delete']);

/** Fired when the session cannot be restored (refresh failed); the AuthProvider listens and clears the user. */
export const SESSION_EXPIRED_EVENT = 'smartfix:session-expired';

function readCookie(name: string): string | null {
  const match = document.cookie.split('; ').find((row) => row.startsWith(`${name}=`));
  return match ? decodeURIComponent(match.substring(name.length + 1)) : null;
}

let csrfPromise: Promise<void> | null = null;

/** Ensures a CSRF cookie exists (double-submit pattern). Idempotent and shared between concurrent callers. */
export async function ensureCsrfToken(force = false): Promise<void> {
  if (!force && readCookie(CSRF_COOKIE)) return;
  if (!csrfPromise) {
    csrfPromise = axios
      .get(`${API_BASE_URL}/api/auth/csrf`, { withCredentials: true })
      .then(() => undefined)
      .finally(() => {
        csrfPromise = null;
      });
  }
  return csrfPromise;
}

export function newIdempotencyKey(): string {
  if (typeof crypto !== 'undefined' && 'randomUUID' in crypto) return crypto.randomUUID();
  return `${Date.now()}-${Math.random().toString(16).slice(2)}-${Math.random().toString(16).slice(2)}`;
}

export const http: AxiosInstance = axios.create({
  baseURL: API_BASE_URL,
  withCredentials: true, // HttpOnly auth cookies – tokens are never readable by JavaScript.
  timeout: 30_000,
  headers: { Accept: 'application/json' },
});

http.interceptors.request.use(async (config: InternalAxiosRequestConfig) => {
  config.headers = config.headers ?? {};
  config.headers['Accept-Language'] = i18n.resolvedLanguage ?? i18n.language ?? 'ar';
  const method = (config.method ?? 'get').toLowerCase();
  if (UNSAFE_METHODS.has(method)) {
    await ensureCsrfToken();
    const token = readCookie(CSRF_COOKIE);
    if (token) config.headers[CSRF_HEADER] = token;
  }
  return config;
});

let refreshPromise: Promise<boolean> | null = null;

/** Rotates the refresh token (cookie based). Concurrent 401s share one refresh call. */
export async function refreshSession(): Promise<boolean> {
  if (!refreshPromise) {
    refreshPromise = (async () => {
      try {
        await ensureCsrfToken();
        const token = readCookie(CSRF_COOKIE);
        await axios.post(`${API_BASE_URL}/api/auth/refresh`, null, {
          withCredentials: true,
          headers: token ? { [CSRF_HEADER]: token } : undefined,
        });
        return true;
      } catch {
        return false;
      } finally {
        refreshPromise = null;
      }
    })();
  }
  return refreshPromise;
}

interface RetriableConfig extends AxiosRequestConfig {
  _retried?: boolean;
  _csrfRetried?: boolean;
  skipAuthRefresh?: boolean;
}

http.interceptors.response.use(
  (response) => response,
  async (error) => {
    const config = (error?.config ?? {}) as RetriableConfig;
    const status: number | undefined = error?.response?.status;
    const code: string | undefined = error?.response?.data?.code;
    const url = config.url ?? '';
    const isAuthRoute = url.includes('/api/auth/login') || url.includes('/api/auth/refresh') || url.includes('/api/auth/logout') || url.includes('/api/auth/register');

    // Expired access token → one silent refresh, then replay the original request.
    if (status === 401 && !config._retried && !config.skipAuthRefresh && !isAuthRoute) {
      config._retried = true;
      const refreshed = await refreshSession();
      if (refreshed) return http(config);
      window.dispatchEvent(new CustomEvent(SESSION_EXPIRED_EVENT, { detail: { code } }));
    }
    if (status === 403 && code === 'ACCOUNT_BLOCKED') {
      window.dispatchEvent(new CustomEvent(SESSION_EXPIRED_EVENT, { detail: { code } }));
    }
    // Stale CSRF cookie (e.g. after a server restart) → fetch a new token once and replay.
    if (status === 403 && code === 'CSRF_VALIDATION_FAILED' && !config._csrfRetried) {
      config._csrfRetried = true;
      await ensureCsrfToken(true);
      return http(config);
    }
    return Promise.reject(toApiError(error));
  },
);

/** Shorthand helpers – every call returns the parsed body and throws ApiError on failure. */
export async function get<T>(url: string, params?: Record<string, unknown>, config?: AxiosRequestConfig): Promise<T> {
  const response = await http.get<T>(url, { params, ...config });
  return response.data;
}

export async function post<T>(url: string, body?: unknown, config?: AxiosRequestConfig): Promise<T> {
  const response = await http.post<T>(url, body ?? null, config);
  return response.data;
}

export async function put<T>(url: string, body?: unknown, config?: AxiosRequestConfig): Promise<T> {
  const response = await http.put<T>(url, body ?? null, config);
  return response.data;
}

export async function del<T>(url: string, body?: unknown, config?: AxiosRequestConfig): Promise<T> {
  const response = await http.delete<T>(url, { data: body, ...config });
  return response.data;
}

/** POST with an Idempotency-Key header (required by the API for bookings, payments, reviews, complaints). */
export async function postIdempotent<T>(url: string, body?: unknown, key: string = newIdempotencyKey(), config?: AxiosRequestConfig): Promise<T> {
  const response = await http.post<T>(url, body ?? null, { ...config, headers: { ...(config?.headers ?? {}), 'Idempotency-Key': key } });
  return response.data;
}

export async function postForm<T>(url: string, form: FormData, config?: AxiosRequestConfig & { idempotencyKey?: string }): Promise<T> {
  const headers: Record<string, string> = { ...(config?.headers as Record<string, string> | undefined) };
  if (config?.idempotencyKey) headers['Idempotency-Key'] = config.idempotencyKey;
  // Let the browser set the multipart boundary.
  const response = await http.post<T>(url, form, { ...config, headers, timeout: 120_000 });
  return response.data;
}

/** Fetches a protected file (cookie auth) as an object URL for <img>/<a> usage. Caller revokes it. */
export async function fetchProtectedBlobUrl(url: string): Promise<string> {
  const response = await http.get<Blob>(url, { responseType: 'blob' });
  return URL.createObjectURL(response.data);
}
