import { Box, CircularProgress } from '@mui/material';

/** Inline loading indicator for page sections (the full-screen variant is `LoadingScreen`). */
export function LoadingState({ minHeight = 200 }: { minHeight?: number }) {
  return (
    <Box sx={{ minHeight, display: 'grid', placeItems: 'center' }} role="status" aria-live="polite">
      <CircularProgress size={28} />
    </Box>
  );
}
