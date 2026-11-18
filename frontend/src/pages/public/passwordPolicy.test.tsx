import { fireEvent, screen } from '@testing-library/react';
import { beforeEach, describe, expect, it } from 'vitest';
import i18n from '@/i18n';
import { renderWithProviders } from '@/test/utils';
import { PasswordRequirements } from '@/components/PasswordRequirements';
import { missingPasswordRules, passwordSchema, registerCustomerSchema } from './authSchemas';

describe('password policy (frontend mirror of PasswordPolicy)', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en');
  });

  it('reports each missing rule with the same stable codes as the API', () => {
    expect(missingPasswordRules('')).toEqual(['minLength', 'uppercase', 'lowercase', 'digit', 'special']);
    expect(missingPasswordRules('abcdefghij')).toEqual(['uppercase', 'digit', 'special']);
    expect(missingPasswordRules('Abcdefghi1')).toEqual(['special']);
    expect(missingPasswordRules('Abcdefgh1!')).toEqual([]);
    expect(passwordSchema.safeParse('Short1!').success).toBe(false);
    expect(passwordSchema.safeParse('Short1!').error?.issues[0]?.message).toBe('PASSWORD_TOO_SHORT');
    expect(passwordSchema.safeParse('alllowercase1!').error?.issues[0]?.message).toBe('PASSWORD_NEEDS_UPPERCASE');
    expect(passwordSchema.safeParse('ALLUPPERCASE1!').error?.issues[0]?.message).toBe('PASSWORD_NEEDS_LOWERCASE');
    expect(passwordSchema.safeParse('NoDigitsHere!').error?.issues[0]?.message).toBe('PASSWORD_NEEDS_DIGIT');
    expect(passwordSchema.safeParse('NoSpecial123').error?.issues[0]?.message).toBe('PASSWORD_NEEDS_SPECIAL');
    expect(passwordSchema.safeParse('Customer-Pass-12345').success).toBe(true);
  });

  it('blocks registration with a weak password before any request is made', () => {
    const base = { fullName: 'Test User', email: 'user@example.com', phone: '01012345678', confirmPassword: 'weakpassword', preferredLanguage: 'en' as const, acceptTerms: true as const };
    const weak = registerCustomerSchema.safeParse({ ...base, password: 'weakpassword' });
    expect(weak.success).toBe(false);
    const strong = registerCustomerSchema.safeParse({ ...base, password: 'Strong-Pass-123', confirmPassword: 'Strong-Pass-123' });
    expect(strong.success).toBe(true);
  });

  it('renders the live checklist and strength indicator in English and Arabic', async () => {
    const { rerender } = renderWithProviders(<PasswordRequirements password="abc" />);
    expect(screen.getByText('Password requirements')).toBeInTheDocument();
    expect(screen.getByTestId('password-rule-lowercase')).toHaveAttribute('data-ok', 'true');
    expect(screen.getByTestId('password-rule-minLength')).toHaveAttribute('data-ok', 'false');
    expect(screen.getByTestId('password-strength')).toHaveTextContent(/weak/i);
    rerender(<PasswordRequirements password="Strong-Pass-123" />);
    expect(screen.getByTestId('password-rule-special')).toHaveAttribute('data-ok', 'true');
    expect(screen.getByTestId('password-strength')).toHaveTextContent(/strong/i);
    await i18n.changeLanguage('ar');
    rerender(<PasswordRequirements password="abc" />);
    expect(screen.getByText('متطلبات كلمة المرور')).toBeInTheDocument();
    expect(screen.getByText('10 أحرف على الأقل')).toBeInTheDocument();
    fireEvent.click(screen.getByText('متطلبات كلمة المرور')); // no-op; the component is purely presentational
  });
});
