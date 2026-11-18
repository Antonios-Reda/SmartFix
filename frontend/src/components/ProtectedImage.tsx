import { Box, Skeleton } from '@mui/material';
import BrokenImageOutlinedIcon from '@mui/icons-material/BrokenImageOutlined';
import { useProtectedImage } from '@/hooks/useProtectedImage';

export function ProtectedImage({ url, alt, height = 120, width = '100%', onClick }: { url: string | null | undefined; alt: string; height?: number | string; width?: number | string; onClick?: () => void }) {
  const { src, loading, error } = useProtectedImage(url);
  if (loading) return <Skeleton variant="rounded" height={height} width={width} />;
  if (error || !src)
    return (
      <Box sx={{ height, width, display: 'grid', placeItems: 'center', bgcolor: 'action.hover', borderRadius: 1, color: 'text.disabled' }}>
        <BrokenImageOutlinedIcon />
      </Box>
    );
  return <Box component="img" src={src} alt={alt} onClick={onClick} sx={{ height, width, objectFit: 'cover', borderRadius: 1, display: 'block', cursor: onClick ? 'zoom-in' : 'default' }} />;
}
