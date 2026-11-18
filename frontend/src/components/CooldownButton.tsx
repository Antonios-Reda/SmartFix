import { Button, CircularProgress, type ButtonProps } from '@mui/material';
import { useCooldownAction } from '@/hooks/useCooldownAction';

interface CooldownButtonProps extends Omit<ButtonProps, 'onClick'> {
  onAction: () => Promise<unknown> | unknown;
  cooldownMs?: number;
}

/**
 * Button for critical actions: disabled while running and for a 5s cooldown with a visible countdown.
 * When used as `type="submit"` inside a form, the click runs `onAction` exactly once and suppresses the native
 * submit event (otherwise the form's onSubmit would run the same action a second time). Keyboard submits (Enter in a
 * field) still go through the form's own onSubmit.
 */
export function CooldownButton({ onAction, cooldownMs = 5000, children, disabled, ...rest }: CooldownButtonProps) {
  const { run, busy, remaining, disabled: cooling } = useCooldownAction(onAction, cooldownMs);
  return (
    <Button
      {...rest}
      disabled={disabled || cooling}
      onClick={(e) => {
        if (rest.type === 'submit') e.preventDefault();
        void run();
      }}
      startIcon={busy ? <CircularProgress size={16} color="inherit" /> : rest.startIcon}
      aria-busy={busy}
    >
      {children}
      {!busy && remaining > 0 ? ` (${remaining})` : ''}
    </Button>
  );
}
