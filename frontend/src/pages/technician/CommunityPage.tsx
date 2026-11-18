import { Box, Button, Card, CardContent, Chip, Dialog, DialogActions, DialogContent, DialogTitle, Divider, InputAdornment, Stack, TextField, Typography } from '@mui/material';
import SearchIcon from '@mui/icons-material/Search';
import ChatBubbleOutlineIcon from '@mui/icons-material/ChatBubbleOutline';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link as RouterLink, useNavigate, useParams } from 'react-router-dom';
import { communityApi } from '@/api/endpoints';
import type { CommunityPostDto } from '@/api/types';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { EmptyState } from '@/components/EmptyState';
import { PaginationBar } from '@/components/PaginationBar';
import { CooldownButton } from '@/components/CooldownButton';
import { StatusChip } from '@/components/StatusChip';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { formatRelative } from '@/i18n/format';

function PostCard({ post, linkBase, full = false }: { post: CommunityPostDto; linkBase: string; full?: boolean }) {
  const { t } = useTranslation();
  return (
    <Card>
      <CardContent>
        <Stack spacing={1}>
          <Stack direction="row" justifyContent="space-between" alignItems="flex-start" spacing={1}>
            <Typography variant="h5" component={full ? 'h2' : RouterLink} {...(!full ? { to: `${linkBase}/${post.id}` } : {})} sx={{ textDecoration: 'none', color: 'text.primary' }}>
              {post.title}
            </Typography>
            {post.status !== 'Visible' && <StatusChip kind="content" value={post.status} />}
          </Stack>
          <Typography variant="caption" color="text.secondary">
            {post.author?.displayName} · {formatRelative(post.createdAt)}
          </Typography>
          <Typography variant="body2" sx={{ whiteSpace: 'pre-wrap', ...(full ? {} : { display: '-webkit-box', WebkitLineClamp: 4, WebkitBoxOrient: 'vertical', overflow: 'hidden' }) }}>
            {post.content}
          </Typography>
          <Stack direction="row" spacing={1} alignItems="center" useFlexGap flexWrap="wrap">
            {(post.tags ?? []).map((tag) => (
              <Chip key={tag} size="small" label={tag} variant="outlined" />
            ))}
            <Box sx={{ flex: 1 }} />
            <Stack direction="row" spacing={0.5} alignItems="center" color="text.secondary">
              <ChatBubbleOutlineIcon fontSize="inherit" />
              <Typography variant="caption">{post.commentsCount}</Typography>
            </Stack>
          </Stack>
          {post.moderationReason && <Typography variant="caption" color="warning.main">{t('community.moderated', { reason: post.moderationReason })}</Typography>}
        </Stack>
      </CardContent>
    </Card>
  );
}

function NewPostDialog({ open, onClose }: { open: boolean; onClose: () => void }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const [title, setTitle] = useState('');
  const [content, setContent] = useState('');
  const [tags, setTags] = useState('');
  const create = useMutation({
    mutationFn: () => communityApi.create({ title: title.trim(), content: content.trim(), tags: tags.split(',').map((x) => x.trim()).filter(Boolean).slice(0, 5) }),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['community'] });
      setTitle(''); setContent(''); setTags('');
      onClose();
    },
    onError: handleError,
  });
  return (
    <Dialog open={open} onClose={onClose} fullWidth maxWidth="sm">
      <DialogTitle>{t('community.newPost')}</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ mt: 1 }}>
          <TextField label={t('community.postTitle')} value={title} onChange={(e) => setTitle(e.target.value)} inputProps={{ maxLength: 150 }} />
          <TextField label={t('community.postContent')} value={content} onChange={(e) => setContent(e.target.value)} multiline minRows={5} inputProps={{ maxLength: 5000 }} />
          <TextField label={t('community.tags')} value={tags} onChange={(e) => setTags(e.target.value)} helperText={t('community.tagsHint')} />
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>{t('common.cancel')}</Button>
        <CooldownButton variant="contained" disabled={title.trim().length < 3 || content.trim().length < 10} onAction={() => create.mutateAsync().catch(() => undefined)}>
          {t('community.publish')}
        </CooldownButton>
      </DialogActions>
    </Dialog>
  );
}

export function CommunityPostPage({ linkBase = '/technician/community', canComment = true }: { linkBase?: string; canComment?: boolean }) {
  const { id } = useParams();
  const postId = Number(id);
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const [comment, setComment] = useState('');
  const query = useQuery({ queryKey: ['community', 'post', postId], queryFn: () => communityApi.post(postId), enabled: Number.isFinite(postId) });
  const add = useMutation({
    mutationFn: () => communityApi.comment(postId, comment.trim()),
    onSuccess: () => {
      setComment('');
      void queryClient.invalidateQueries({ queryKey: ['community'] });
    },
    onError: handleError,
  });
  if (query.isLoading) return <LoadingState />;
  if (query.isError || !query.data) return <ErrorState error={query.error} onRetry={() => query.refetch()} />;
  const { post, comments = [] } = query.data;
  return (
    <Box>
      <PageHeader title={t('nav.community')} actions={<Button component={RouterLink} to={linkBase}>{t('common.back')}</Button>} />
      <Stack spacing={2}>
        <PostCard post={post} linkBase={linkBase} full />
        <Card>
          <CardContent>
            <Typography variant="h5" sx={{ mb: 2 }}>
              {t('community.comments', { count: (comments ?? []).length })}
            </Typography>
            <Stack spacing={2} divider={<Divider flexItem />}>
              {(comments ?? []).map((c) => (
                <Box key={c.id}>
                  <Stack direction="row" justifyContent="space-between">
                    <Typography variant="subtitle2">{c.author?.displayName}</Typography>
                    <Stack direction="row" spacing={1} alignItems="center">
                      {c.status !== 'Visible' && <StatusChip kind="content" value={c.status} />}
                      <Typography variant="caption" color="text.secondary">
                        {formatRelative(c.createdAt)}
                      </Typography>
                    </Stack>
                  </Stack>
                  <Typography variant="body2" sx={{ whiteSpace: 'pre-wrap' }}>
                    {c.content}
                  </Typography>
                </Box>
              ))}
            </Stack>
            {canComment && (
              <Stack direction="row" spacing={1} sx={{ mt: 3 }} alignItems="flex-start">
                <TextField fullWidth multiline minRows={2} placeholder={t('community.writeComment')} value={comment} onChange={(e) => setComment(e.target.value)} inputProps={{ maxLength: 2000 }} />
                <CooldownButton variant="contained" disabled={comment.trim().length < 2} onAction={() => add.mutateAsync().catch(() => undefined)}>
                  {t('community.comment')}
                </CooldownButton>
              </Stack>
            )}
          </CardContent>
        </Card>
      </Stack>
    </Box>
  );
}

/** Technician community feed (posts + comments). Admin moderation lives in the admin portal. */
export function CommunityPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const [search, setSearch] = useState('');
  const [applied, setApplied] = useState('');
  const [page, setPage] = useState(1);
  const [open, setOpen] = useState(false);
  const query = useQuery({ queryKey: ['community', 'posts', applied, page], queryFn: () => communityApi.posts({ search: applied || undefined, page, pageSize: 10 }) });
  return (
    <Box>
      <PageHeader
        title={t('nav.community')}
        subtitle={t('community.subtitle')}
        actions={
          <Button variant="contained" onClick={() => setOpen(true)}>
            {t('community.newPost')}
          </Button>
        }
      />
      <Stack component="form" direction="row" spacing={1} sx={{ mb: 2 }} onSubmit={(e) => { e.preventDefault(); setPage(1); setApplied(search.trim()); }}>
        <TextField size="small" fullWidth placeholder={t('common.search')} value={search} onChange={(e) => setSearch(e.target.value)} InputProps={{ startAdornment: <InputAdornment position="start"><SearchIcon fontSize="small" /></InputAdornment> }} />
        <Button type="submit" variant="outlined">{t('common.search')}</Button>
      </Stack>
      {query.isLoading && <LoadingState />}
      {query.isError && <ErrorState error={query.error} onRetry={() => query.refetch()} />}
      {query.data && (
        <Stack spacing={2}>
          {(query.data.items ?? []).length === 0 && <EmptyState title={t('community.empty')} action={<Button variant="outlined" onClick={() => setOpen(true)}>{t('community.newPost')}</Button>} />}
          {(query.data.items ?? []).map((p) => (
            <Box key={p.id} onClick={() => navigate(`/technician/community/${p.id}`)} sx={{ cursor: 'pointer' }}>
              <PostCard post={p} linkBase="/technician/community" />
            </Box>
          ))}
          <PaginationBar page={page} totalPages={query.data.totalPages} totalCount={query.data.totalCount} onChange={setPage} />
        </Stack>
      )}
      <NewPostDialog open={open} onClose={() => setOpen(false)} />
    </Box>
  );
}

export { PostCard };
export default CommunityPage;
