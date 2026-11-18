import { useCallback } from 'react';
import { useSnackbar } from 'notistack';
import { useTranslation } from 'react-i18next';
import { toApiError } from '@/api/errors';

/** Translates stable API error codes into user-facing messages. */
export function useErrorMessage() {
  const { t } = useTranslation();
  return useCallback(
    (error: unknown): string => {
      const apiError = toApiError(error);
      const key = `errors.${apiError.code}`;
      const translated = t(key, { defaultValue: '' , seconds: apiError.retryAfterSeconds ?? 60 });
      if (translated) return translated;
      return apiError.status >= 500 || apiError.status === 0 ? t('errors.SERVER_ERROR') : apiError.message || t('errors.UNKNOWN');
    },
    [t],
  );
}

export function useApiErrorHandler() {
  const { enqueueSnackbar } = useSnackbar();
  const message = useErrorMessage();
  return useCallback(
    (error: unknown) => {
      enqueueSnackbar(message(error), { variant: 'error' });
    },
    [enqueueSnackbar, message],
  );
}
