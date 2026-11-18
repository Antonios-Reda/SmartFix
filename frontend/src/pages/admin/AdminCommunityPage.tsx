import { Box, Button, Card, CardContent, Checkbox, Divider, FormControlLabel, InputAdornment, Stack, TextField, Typography } from '@mui/material';
import SearchIcon from '@mui/icons-material/Search';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate, useParams } from 'react-router-dom';
import { communityApi } from '@/api/endpoints';
import type { ContentStatus } from '@/api/types';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { EmptyState } from '@/components/EmptyState';
import { PaginationBar } from '@/components/PaginationBar';
import { StatusChip } from '@/components/StatusChip';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { formatRelative } from '@/i18n/format';
import { PostCard } from '@/pages/technician/CommunityPage';
import { ReasonDialog } from './adminShared';

type Target = { kind: 'post' | 'comment'; id: number; status: ContentStatus };

function useModeration() {
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const [target, setTarget] = useState<Target | null>(null);
  const mutation = useMutation({
    mutationFn: ({ kind, id, status, reason }: Target & { reason: string }) => (kind === 'post' ? communityApi.moderatePost(id, status, reason) : communityApi.moderateComment(id, status, reason)),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['community'] });
      setTarget(null);
    },
    onError: handleError,
  });
  return { target, setTarget, mutation };
}

function ModerationButtons({ kind, id, status, onPick }: { kind: 'post' | 'comment'; id: number; status: ContentStatus; onPick: (t: Target) => void }) {
  const { t } = useTranslation();
  return (
    <Stack direction="row" spacing={0.5}>
      {status !== 'Visible' && <Button size="small" onClick={() => onPick({ kind, id, status: 'Visible' })}>{t('moderation.restore')}</Button>}
      {status !== 'Hidden' && <Button size="small" color="warning" onClick={() => onPick({ kind, id, status: 'Hidden' })}>{t('moderation.hide')}</Button>}
      {status !== 'Deleted' && <Button size="small" color="error" onClick={() => onPick({ kind, id, status: 'Deleted' })}>{t('moderation.delete')}</Button>}
    </Stack>
  );
}

export function AdminCommunityPostPage() {
  const { id } = useParams();
  const postId = Number(id);
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { target, setTarget, mutation } = useModeration();
  const query = useQuery({ queryKey: ['community', 'post', postId, 'admin'], queryFn: () => communityApi.post(postId), enabled: Number.isFinite(postId) });
  if (query.isLoading) return <LoadingState />;
  if (query.isError || !query.data) return <ErrorState error={query.error} onRetry={() => query.refetch()} />;
  const { post, comments = [] } = query.data;
  return (
    <Box>
      <PageHeader title={t('nav.community')} actions={<Button onClick={() => navigate('/admin/community')}>{t('common.back')}</Button>} />
      <Stack spacing={2}>
        <PostCard post={post} linkBase="/admin/community" full />
        <ModerationButtons kind="post" id={post.id} status={post.status} onPick={setTarget} />
        <Card>
          <CardContent>
            <Typography variant="h5" sx={{ mb: 2 }}>{t('community.comments', { count: (comments ?? []).length })}</Typography>
            <Stack spacing={2} divider={<Divider flexItem />}>
              {(comments ?? []).map((c) => (
                <Box key={c.id}>
                  <Stack direction="row" justifyContent="space-between" alignItems="center">
                    <Typography variant="subtitle2">{c.author?.displayName} · <Typography component="span" variant="caption" color="text.secondary">{formatRelative(c.createdAt)}</Typography></Typography>
                    <Stack direction="row" spacing={1} alignItems="center">
                      <StatusChip kind="content" value={c.status} />
                      <ModerationButtons kind="comment" id={c.id} status={c.status} onPick={setTarget} />
                    </Stack>
                  </Stack>
                  <Typography variant="body2" sx={{ whiteSpace: 'pre-wrap' }}>{c.content}</Typography>
                </Box>
              ))}
            </Stack>
          </CardContent>
        </Card>
      </Stack>
      <ReasonDialog open={target != null} title={t('moderation.title')} label={t('bookings.reason')} description={target ? t(`moderation.confirm.${target.status}`) : undefined} destructive={target?.status === 'Deleted'} onClose={() => setTarget(null)} onConfirm={(reason) => mutation.mutateAsync({ ...target!, reason })} />
    </Box>
  );
}

/** Community moderation: list including hidden/deleted content, hide/restore/delete posts and comments with a reason (audited). */
export function AdminCommunityPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const [searchInput, setSearchInput] = useState('');
  const [search, setSearch] = useState('');
  const [includeHidden, setIncludeHidden] = useState(true);
  const [page, setPage] = useState(1);
  const { target, setTarget, mutation } = useModeration();
  const query = useQuery({ queryKey: ['community', 'posts', 'admin', search, includeHidden, page], queryFn: () => communityApi.posts({ search: search || undefined, includeHidden, page, pageSize: 10 }) });
  return (
    <Box>
      <PageHeader title={t('nav.community')} subtitle={t('admin.communitySubtitle')} />
      <Stack direction={{ xs: 'column', md: 'row' }} spacing={1} sx={{ mb: 2 }} component="form" onSubmit={(e) => { e.preventDefault(); setPage(1); setSearch(searchInput.trim()); }}>
        <TextField size="small" placeholder={t('common.search')} value={searchInput} onChange={(e) => setSearchInput(e.target.value)} InputProps={{ startAdornment: <InputAdornment position="start"><SearchIcon fontSize="small" /></InputAdornment> }} sx={{ flex: 1 }} />
        <FormControlLabel control={<Checkbox size="small" checked={includeHidden} onChange={(e) => { setPage(1); setIncludeHidden(e.target.checked); }} />} label={t('moderation.includeHidden')} />
        <Button type="submit" variant="outlined">{t('common.search')}</Button>
      </Stack>
      {query.isLoading && <LoadingState />}
      {query.isError && <ErrorState error={query.error} onRetry={() => query.refetch()} />}
      {query.data && (
        <Stack spacing={2}>
          {(query.data.items ?? []).length === 0 && <EmptyState title={t('common.noResults')} />}
          {(query.data.items ?? []).map((p) => (
            <Box key={p.id}>
              <Box onClick={() => navigate(`/admin/community/${p.id}`)} sx={{ cursor: 'pointer' }}>
                <PostCard post={p} linkBase="/admin/community" />
              </Box>
              <Box sx={{ mt: 0.5 }}>
                <ModerationButtons kind="post" id={p.id} status={p.status} onPick={setTarget} />
              </Box>
            </Box>
          ))}
          <PaginationBar page={page} totalPages={query.data.totalPages} totalCount={query.data.totalCount} onChange={setPage} />
        </Stack>
      )}
      <ReasonDialog open={target != null} title={t('moderation.title')} label={t('bookings.reason')} description={target ? t(`moderation.confirm.${target.status}`) : undefined} destructive={target?.status === 'Deleted'} onClose={() => setTarget(null)} onConfirm={(reason) => mutation.mutateAsync({ ...target!, reason })} />
    </Box>
  );
}

export default AdminCommunityPage;
