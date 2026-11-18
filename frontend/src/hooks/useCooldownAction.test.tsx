import { act, fireEvent, render, renderHook, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { CooldownButton } from '@/components/CooldownButton';
import { useCooldownAction } from './useCooldownAction';

describe('useCooldownAction', () => {
  it('runs the action once and blocks re-entry during the cooldown', async () => {
    vi.useFakeTimers();
    const action = vi.fn().mockResolvedValue(undefined);
    const { result } = renderHook(() => useCooldownAction(action, 5000));

    await act(async () => {
      await result.current.run();
    });
    expect(action).toHaveBeenCalledTimes(1);
    expect(result.current.disabled).toBe(true);
    expect(result.current.remaining).toBe(5);

    await act(async () => {
      await result.current.run();
      await result.current.run();
    });
    expect(action).toHaveBeenCalledTimes(1);

    await act(async () => {
      vi.advanceTimersByTime(2600);
    });
    expect(result.current.remaining).toBeLessThanOrEqual(3);
    expect(result.current.disabled).toBe(true);

    await act(async () => {
      vi.advanceTimersByTime(3000);
    });
    expect(result.current.remaining).toBe(0);
    expect(result.current.disabled).toBe(false);

    await act(async () => {
      await result.current.run();
    });
    expect(action).toHaveBeenCalledTimes(2);
    vi.useRealTimers();
  });

  it('releases the lock even when the action throws', async () => {
    vi.useFakeTimers();
    const action = vi.fn().mockRejectedValue(new Error('boom'));
    const { result } = renderHook(() => useCooldownAction(action, 1000));
    await act(async () => {
      await result.current.run().catch(() => undefined);
    });
    expect(result.current.busy).toBe(false);
    expect(result.current.disabled).toBe(true);
    await act(async () => {
      vi.advanceTimersByTime(1500);
    });
    expect(result.current.disabled).toBe(false);
    vi.useRealTimers();
  });
});

describe('CooldownButton', () => {
  it('as a submit button runs the action exactly once (no second run through the native form submit)', async () => {
    const action = vi.fn().mockResolvedValue(undefined);
    const onSubmit = vi.fn((e: React.FormEvent) => { e.preventDefault(); void action(); });
    render(
      <form onSubmit={onSubmit}>
        <CooldownButton type="submit" onAction={action}>Save</CooldownButton>
      </form>,
    );
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Save' }));
    });
    expect(action).toHaveBeenCalledTimes(1);
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it('disables itself after a click and shows a countdown', async () => {
    vi.useFakeTimers();
    const onAction = vi.fn().mockResolvedValue(undefined);
    render(<CooldownButton onAction={onAction}>Book</CooldownButton>);
    const button = screen.getByRole('button', { name: /Book/ });
    expect(button).toBeEnabled();
    await act(async () => {
      fireEvent.click(button);
    });
    expect(onAction).toHaveBeenCalledTimes(1);
    expect(button).toBeDisabled();
    expect(button.textContent).toContain('(5)');
    await act(async () => {
      fireEvent.click(button);
    });
    expect(onAction).toHaveBeenCalledTimes(1);
    await act(async () => {
      vi.advanceTimersByTime(5500);
    });
    expect(button).toBeEnabled();
    expect(button.textContent).toBe('Book');
    vi.useRealTimers();
  });
});
