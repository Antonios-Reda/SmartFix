import { useCallback } from 'react';
import type { FieldValues, Path, UseFormSetError } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { normalizeField, toApiError } from '@/api/errors';

/** Translates validation codes (zod messages or API field codes) into localized helper texts. */
export function useFieldMessage() {
  const { t } = useTranslation();
  return useCallback((code?: string) => (code ? t(`validation.${code}`, { defaultValue: t('validation.INVALID') }) : undefined), [t]);
}

/** Applies API field-level validation errors (400 VALIDATION_FAILED) to react-hook-form fields. */
export function useApplyApiErrors<T extends FieldValues>(setError: UseFormSetError<T>) {
  return useCallback(
    (error: unknown): boolean => {
      const apiError = toApiError(error);
      const fields = apiError.fieldErrors();
      const entries = Object.entries(fields);
      for (const [field, code] of entries) setError(normalizeField(field) as Path<T>, { type: 'server', message: code });
      return entries.length > 0;
    },
    [setError],
  );
}
