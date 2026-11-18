import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import ar from '@/i18n/locales/ar/common.json';
import en from '@/i18n/locales/en/common.json';
import { formatMoney } from '@/i18n/format';
import i18n, { isRtl } from '@/i18n';
import { AppProviders } from '@/app/AppProviders';
import { LanguageSwitcher } from '@/components/LanguageSwitcher';

// AppProviders bootstraps the session; keep the network out of this unit test.
const mocks = vi.hoisted(() => ({
  me: vi.fn().mockRejectedValue(Object.assign(new Error('Unauthorized'), { status: 401, code: 'UNAUTHORIZED' })),
  ensureCsrfToken: vi.fn().mockResolvedValue('token'),
}));
vi.mock('@/api/endpoints', () => ({
  authApi: { me: mocks.me, login: vi.fn(), logout: vi.fn(), registerCustomer: vi.fn(), registerTechnician: vi.fn() },
}));
vi.mock('@/api/client', async (importOriginal) => {
  const original = await importOriginal<typeof import('@/api/client')>();
  return { ...original, ensureCsrfToken: mocks.ensureCsrfToken };
});

function flatten(obj: Record<string, unknown>, prefix = ''): string[] {
  return Object.entries(obj).flatMap(([k, v]) => (v && typeof v === 'object' ? flatten(v as Record<string, unknown>, `${prefix}${k}.`) : [`${prefix}${k}`]));
}

describe('i18n', () => {
  it('has identical key sets for Arabic and English', () => {
    const arKeys = flatten(ar).sort();
    const enKeys = flatten(en).sort();
    expect(arKeys).toEqual(enKeys);
    expect(arKeys.length).toBeGreaterThan(500);
  });

  it('formats Egyptian pounds per language', async () => {
    await i18n.changeLanguage('en');
    expect(formatMoney(1234.5)).toMatch(/EGP|E£/);
    expect(formatMoney(1234.5)).toMatch(/1,234\.50/);
    await i18n.changeLanguage('ar');
    const arabic = formatMoney(1234.5);
    expect(arabic).toMatch(/ج\.م/);
  });

  it('detects direction from language', () => {
    expect(isRtl('ar')).toBe(true);
    expect(isRtl('ar-EG')).toBe(true);
    expect(isRtl('en')).toBe(false);
  });

  it('switches document direction and persists the choice', async () => {
    await i18n.changeLanguage('en');
    render(
      <AppProviders>
        <LanguageSwitcher />
      </AppProviders>,
    );
    await waitFor(() => expect(document.documentElement.getAttribute('dir')).toBe('ltr'));
    // While English is active the button offers ONLY the alternative language (Arabic).
    const button = screen.getByTestId('language-switcher');
    expect(button).toHaveTextContent('عربي');
    expect(button).toHaveAttribute('aria-label', 'التغيير إلى العربية');
    fireEvent.click(button);
    await waitFor(() => expect(document.documentElement.getAttribute('dir')).toBe('rtl'));
    expect(document.documentElement.getAttribute('lang')).toBe('ar');
    expect(window.localStorage.getItem('smartfix.language')).toBe('ar');
    await waitFor(() => expect(screen.getByTestId('language-switcher')).toHaveTextContent('EN'));
    expect(screen.getByTestId('language-switcher')).toHaveAttribute('aria-label', 'Switch to English');
  });
});
