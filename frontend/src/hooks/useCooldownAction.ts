import { useCallback, useEffect, useRef, useState } from 'react';

export interface CooldownAction<TArgs extends unknown[]> {
  /** Runs the action unless a cooldown is active or a previous run is still in flight. */
  run: (...args: TArgs) => Promise<void>;
  /** True while the action promise is pending. */
  busy: boolean;
  /** Seconds left in the cooldown (0 when idle). */
  remaining: number;
  /** Convenience: disable the button while busy or cooling down. */
  disabled: boolean;
}

/**
 * Wraps a critical action (booking, payment confirmation, status change…) so the button is disabled
 * for `cooldownMs` after each click and a countdown can be rendered. Prevents double submits.
 */
export function useCooldownAction<TArgs extends unknown[]>(action: (...args: TArgs) => Promise<unknown> | unknown, cooldownMs = 5000): CooldownAction<TArgs> {
  const [busy, setBusy] = useState(false);
  const [remaining, setRemaining] = useState(0);
  const lockRef = useRef(false);
  const timerRef = useRef<number | null>(null);
  const mountedRef = useRef(true);

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
      if (timerRef.current) window.clearInterval(timerRef.current);
    };
  }, []);

  const startCooldown = useCallback(() => {
    const endsAt = Date.now() + cooldownMs;
    setRemaining(Math.ceil(cooldownMs / 1000));
    if (timerRef.current) window.clearInterval(timerRef.current);
    timerRef.current = window.setInterval(() => {
      const left = Math.max(0, Math.ceil((endsAt - Date.now()) / 1000));
      if (!mountedRef.current) return;
      setRemaining(left);
      if (left <= 0) {
        lockRef.current = false;
        if (timerRef.current) window.clearInterval(timerRef.current);
        timerRef.current = null;
      }
    }, 250);
  }, [cooldownMs]);

  const run = useCallback(
    async (...args: TArgs) => {
      if (lockRef.current) return;
      lockRef.current = true;
      setBusy(true);
      try {
        await action(...args);
      } finally {
        if (mountedRef.current) {
          setBusy(false);
          startCooldown();
        } else {
          lockRef.current = false;
        }
      }
    },
    [action, startCooldown],
  );

  return { run, busy, remaining, disabled: busy || remaining > 0 };
}
