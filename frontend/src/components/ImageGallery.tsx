import { Dialog, Grid2 as Grid, IconButton } from '@mui/material';
import CloseIcon from '@mui/icons-material/Close';
import { useState } from 'react';
import { ProtectedImage } from './ProtectedImage';

export function ImageGallery({ urls, altPrefix, thumbHeight = 110 }: { urls: string[]; altPrefix: string; thumbHeight?: number }) {
  const [open, setOpen] = useState<string | null>(null);
  if (urls.length === 0) return null;
  return (
    <>
      <Grid container spacing={1}>
        {urls.map((u, i) => (
          <Grid key={u} size={{ xs: 6, sm: 4, md: 3 }}>
            <ProtectedImage url={u} alt={`${altPrefix} ${i + 1}`} height={thumbHeight} onClick={() => setOpen(u)} />
          </Grid>
        ))}
      </Grid>
      <Dialog open={Boolean(open)} onClose={() => setOpen(null)} maxWidth="md">
        <IconButton onClick={() => setOpen(null)} sx={{ position: 'absolute', top: 8, insetInlineEnd: 8, bgcolor: 'background.paper' }} aria-label="close">
          <CloseIcon />
        </IconButton>
        {open && <ProtectedImage url={open} alt={altPrefix} height="auto" width="100%" />}
      </Dialog>
    </>
  );
}
