import axios, { type AxiosError } from 'axios';

export interface ApiErrorDetail {
  field?: string | null;
  code?: string | null;
  message?: string | null;
}

export interface ApiErrorBody {
  code?: string;
  message?: string;
  details?: ApiErrorDetail[] | Record<string, unknown> | null;
  correlationId?: string | null;
}

/** Normalized API error: stable `code` (translated by the UI), HTTP status and optional field details. */
export class ApiError extends Error {
  readonly status: number;
  readonly code: string;
  readonly details: ApiErrorDetail[];
  /** Raw, non-field details for business-rule errors (e.g. INVALID_SCHEDULE → { reason, nowLocal, nextAvailable }). */
  readonly data: Record<string, unknown>;
  readonly correlationId: string | null;
  readonly retryAfterSeconds: number | null;

  constructor(status: number, code: string, message: string, details: ApiErrorDetail[] = [], correlationId: string | null = null, retryAfterSeconds: number | null = null, data: Record<string, unknown> = {}) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
    this.details = details;
    this.data = data;
    this.correlationId = correlationId;
    this.retryAfterSeconds = retryAfterSeconds;
  }

  fieldErrors(): Record<string, string> {
    const map: Record<string, string> = {};
    for (const d of this.details) {
      if (d.field && !(d.field in map)) map[d.field] = d.code ?? d.message ?? 'VALIDATION_FAILED';
    }
    return map;
  }
}

function normalizeDetails(details: ApiErrorBody['details']): ApiErrorDetail[] {
  if (!details) return [];
  if (Array.isArray(details)) return details;
  // Field → codes dictionaries (validation). Scalar values are business-rule data, exposed via `ApiError.data` instead.
  return Object.entries(details).flatMap(([field, codes]) => (Array.isArray(codes) ? codes.map((code) => ({ field, code: String(code) })) : []));
}

function extractData(details: ApiErrorBody['details']): Record<string, unknown> {
  if (!details || Array.isArray(details)) return {};
  return Object.fromEntries(Object.entries(details).filter(([, v]) => !Array.isArray(v)));
}

export function toApiError(error: unknown): ApiError {
  if (error instanceof ApiError) return error;
  if (axios.isAxiosError(error)) {
    const axiosError = error as AxiosError<ApiErrorBody>;
    if (!axiosError.response) {
      return new ApiError(0, axiosError.code === 'ECONNABORTED' ? 'TIMEOUT' : 'NETWORK_ERROR', axiosError.message);
    }
    const { status, data, headers } = axiosError.response;
    const retryAfter = headers?.['retry-after'] ? Number(headers['retry-after']) : null;
    const body: ApiErrorBody = typeof data === 'object' && data !== null ? data : {};
    return new ApiError(status, body.code ?? `HTTP_${status}`, body.message ?? axiosError.message, normalizeDetails(body.details), body.correlationId ?? null, Number.isFinite(retryAfter) ? retryAfter : null, extractData(body.details));
  }
  if (error instanceof Error) return new ApiError(0, 'UNKNOWN', error.message);
  return new ApiError(0, 'UNKNOWN', 'Unknown error');
}

/** Lower camelCase field names coming from the API ("Email" → "email"). */
export function normalizeField(field: string): string {
  if (!field) return field;
  return field.charAt(0).toLowerCase() + field.slice(1);
}
