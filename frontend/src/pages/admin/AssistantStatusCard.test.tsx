import { fireEvent, screen } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { AssistantStatusDto } from '@/api/types';
import i18n from '@/i18n';
import { renderWithProviders } from '@/test/utils';
import { AssistantStatusCard } from './AssistantStatusCard';

const mocks = vi.hoisted(() => ({ assistantStatus: vi.fn(), assistantProbe: vi.fn() }));
vi.mock('@/api/endpoints', () => ({ adminApi: { assistantStatus: mocks.assistantStatus, assistantProbe: mocks.assistantProbe } }));

const status: AssistantStatusDto = { configured: true, model: 'gemini-3.5-flash-lite', baseUrlHost: 'generativelanguage.googleapis.com', timeoutSeconds: 25, maxRetries: 3, thinkingLevel: 'minimal', maxOutputTokens: 1024, historyWindow: 12, maxMessagesPerHour: 20, maxInputLength: 1000 };

describe('AssistantStatusCard', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en');
    mocks.assistantStatus.mockReset();
    mocks.assistantProbe.mockReset();
  });

  it('shows the configured model without any key material and reports a successful probe', async () => {
    mocks.assistantStatus.mockResolvedValue(status);
    mocks.assistantProbe.mockResolvedValue({ ok: true, model: 'gemini-3.5-flash-lite', failure: 'None', failureCode: null, httpStatus: 200, latencyMs: 412, detail: null, sampleReply: 'OK', checkedAt: '2026-11-09T10:00:00Z' });
    const { container } = renderWithProviders(<AssistantStatusCard />);
    expect(await screen.findByText('gemini-3.5-flash-lite')).toBeInTheDocument();
    expect(screen.getByText('API key configured')).toBeInTheDocument();
    expect(container.textContent).not.toMatch(/AIza/);
    fireEvent.click(screen.getByRole('button', { name: /test connection/i }));
    expect(await screen.findByTestId('assistant-probe-result')).toHaveTextContent('Connected — gemini-3.5-flash-lite answered in 412 ms.');
    expect(mocks.assistantProbe).toHaveBeenCalledTimes(1);
  });

  it('explains a failed probe with the translated reason, HTTP status and sanitized detail', async () => {
    mocks.assistantStatus.mockResolvedValue({ ...status, configured: false });
    mocks.assistantProbe.mockResolvedValue({ ok: false, model: 'gemini-9-ultra', failure: 'ModelNotFound', failureCode: 'ASSISTANT_MODEL_NOT_FOUND', httpStatus: 404, latencyMs: 90, detail: 'NOT_FOUND models/gemini-9-ultra is not found for API version v1beta', sampleReply: null, checkedAt: '2026-11-09T10:00:00Z' });
    renderWithProviders(<AssistantStatusCard />);
    expect(await screen.findByText('No API key — fallback mode')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: /test connection/i }));
    const result = await screen.findByTestId('assistant-probe-result');
    expect(result).toHaveTextContent('Connection failed: The configured AI model is not available (server configuration).');
    expect(result).toHaveTextContent('ASSISTANT_MODEL_NOT_FOUND · HTTP 404 · NOT_FOUND models/gemini-9-ultra is not found');
  });
});
