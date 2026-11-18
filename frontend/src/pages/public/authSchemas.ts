import { z } from 'zod';

/** Password policy — mirrors `PasswordPolicy` on the server (≥10 chars, upper, lower, digit, special). */
export const PASSWORD_MIN_LENGTH = 10;
export const PASSWORD_MAX_LENGTH = 128;
export type PasswordRuleId = 'minLength' | 'uppercase' | 'lowercase' | 'digit' | 'special';
export const passwordRules: { id: PasswordRuleId; code: string; test: (p: string) => boolean }[] = [
  { id: 'minLength', code: 'PASSWORD_TOO_SHORT', test: (p) => p.length >= PASSWORD_MIN_LENGTH },
  { id: 'uppercase', code: 'PASSWORD_NEEDS_UPPERCASE', test: (p) => /\p{Lu}/u.test(p) },
  { id: 'lowercase', code: 'PASSWORD_NEEDS_LOWERCASE', test: (p) => /\p{Ll}/u.test(p) },
  { id: 'digit', code: 'PASSWORD_NEEDS_DIGIT', test: (p) => /\p{Nd}/u.test(p) },
  // Same definition as the server: any non-letter, non-digit, non-whitespace character.
  { id: 'special', code: 'PASSWORD_NEEDS_SPECIAL', test: (p) => /[^\p{L}\p{N}\s]/u.test(p) },
];
/** Rule ids the given password still fails (empty when it satisfies the policy). */
export function missingPasswordRules(password: string): PasswordRuleId[] {
  return passwordRules.filter((r) => !r.test(password)).map((r) => r.id);
}
export const passwordSchema = z
  .string()
  .max(PASSWORD_MAX_LENGTH, 'PASSWORD_TOO_LONG')
  .superRefine((p, ctx) => {
    // Report the first failing rule with the same stable code the API would return.
    const failing = passwordRules.find((r) => !r.test(p));
    if (failing) ctx.addIssue({ code: z.ZodIssueCode.custom, message: failing.code });
  });
/** Egyptian mobile numbers (010/011/012/015 + 8 digits). */
export const egyptianPhoneSchema = z.string().regex(/^01[0125]\d{8}$/, 'INVALID_PHONE');
export const emailSchema = z.string().trim().email('INVALID_EMAIL').max(256);

export const loginSchema = z.object({
  email: emailSchema,
  password: z.string().min(1, 'REQUIRED'),
  role: z.enum(['Customer', 'Technician', 'Admin']),
});
export type LoginForm = z.infer<typeof loginSchema>;

export const registerCustomerSchema = z
  .object({
    fullName: z.string().trim().min(3, 'NAME_TOO_SHORT').max(120),
    email: emailSchema,
    phone: egyptianPhoneSchema,
    password: passwordSchema,
    confirmPassword: z.string(),
    preferredLanguage: z.enum(['ar', 'en']),
    acceptTerms: z.literal(true, { errorMap: () => ({ message: 'TERMS_REQUIRED' }) }),
  })
  .refine((v) => v.password === v.confirmPassword, { path: ['confirmPassword'], message: 'PASSWORDS_DO_NOT_MATCH' });
export type RegisterCustomerForm = z.infer<typeof registerCustomerSchema>;

export const registerTechnicianSchema = z
  .object({
    fullName: z.string().trim().min(3, 'NAME_TOO_SHORT').max(120),
    nickname: z.string().trim().min(2, 'NICKNAME_TOO_SHORT').max(40),
    email: emailSchema,
    phone: egyptianPhoneSchema,
    password: passwordSchema,
    confirmPassword: z.string(),
    preferredLanguage: z.enum(['ar', 'en']),
    bio: z.string().trim().max(1000).optional(),
    yearsOfExperience: z.coerce.number().int().min(0).max(60),
    skillCategoryIds: z.array(z.number()).min(1, 'SKILL_REQUIRED'),
    governorateId: z.coerce.number().int().positive('REQUIRED'),
    areaIds: z.array(z.number()).min(1, 'AREA_REQUIRED'),
    acceptTerms: z.literal(true, { errorMap: () => ({ message: 'TERMS_REQUIRED' }) }),
  })
  .refine((v) => v.password === v.confirmPassword, { path: ['confirmPassword'], message: 'PASSWORDS_DO_NOT_MATCH' });
export type RegisterTechnicianForm = z.infer<typeof registerTechnicianSchema>;

export const forgotPasswordSchema = z.object({ email: emailSchema, role: z.enum(['Customer', 'Technician', 'Admin']) });
export const resetPasswordSchema = z
  .object({ token: z.string().min(10, 'INVALID_TOKEN'), newPassword: passwordSchema, confirmPassword: z.string() })
  .refine((v) => v.newPassword === v.confirmPassword, { path: ['confirmPassword'], message: 'PASSWORDS_DO_NOT_MATCH' });
export const changePasswordSchema = z
  .object({ currentPassword: z.string().min(1, 'REQUIRED'), newPassword: passwordSchema, confirmPassword: z.string() })
  .refine((v) => v.newPassword === v.confirmPassword, { path: ['confirmPassword'], message: 'PASSWORDS_DO_NOT_MATCH' });
