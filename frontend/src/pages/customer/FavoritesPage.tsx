import { Box, Button, Card, CardContent, Grid, Stack, Typography, Avatar } from '@mui/material';
import FavoriteIcon from '@mui/icons-material/Favorite';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { customersApi } from '@/api/endpoints';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { EmptyState } from '@/components/EmptyState';
import { RatingStars } from '@/components/RatingStars';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { useProtectedImage } from '@/hooks/useProtectedImage';
import { localized } from '@/i18n/format';

function TechAvatar({ url, name }: { url?: string | null; name?: string | null }) {
  const { src } = useProtectedImage(url ?? null);
  return <Avatar src={src ?? undefined} sx={{ width: 56, height: 56 }}>{(name ?? '?').slice(0, 1)}</Avatar>;
}

export function FavoritesPage() {
  const { t, i18n } = useTranslation();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const query = useQuery({ queryKey: ['favorites'], queryFn: customersApi.favorites });
  const remove = useMutation({ mutationFn: (id: number) => customersApi.removeFavorite(id), onSuccess: () => queryClient.invalidateQueries({ queryKey: ['favorites'] }), onError: handleError });
  return (
    <Box>
      <PageHeader title={t('nav.favorites')} subtitle={t('favorites.subtitle')} />
      {query.isLoading && <LoadingState />}
      {query.isError && <ErrorState error={query.error} onRetry={() => query.refetch()} />}
      {query.data && query.data.length === 0 && <EmptyState title={t('favorites.empty')} />}
      <Grid container spacing={2}>
        {(query.data ?? []).map((f) => (
          <Grid item xs={12} sm={6} md={4} key={f.technicianId}>
            <Card>
              <CardContent>
                <Stack direction="row" spacing={2} alignItems="center">
                  <TechAvatar url={f.photoUrl} name={f.displayName} />
                  <Box sx={{ flex: 1, minWidth: 0 }}>
                    <Typography variant="subtitle1" fontWeight={700} noWrap>
                      {f.displayName}
                    </Typography>
                    <RatingStars value={f.averageRating ?? 0} count={f.ratingCount} />
                    <Typography variant="caption" color="text.secondary" noWrap display="block">
                      {localized(f.skillsAr?.join('، '), f.skillsEn?.join(', '), i18n.language)}
                    </Typography>
                  </Box>
                </Stack>
                <Button size="small" color="error" startIcon={<FavoriteIcon />} sx={{ mt: 1.5 }} onClick={() => remove.mutate(f.technicianId)} disabled={remove.isPending}>
                  {t('favorites.remove')}
                </Button>
              </CardContent>
            </Card>
          </Grid>
        ))}
      </Grid>
    </Box>
  );
}

export default FavoritesPage;
