import { Alert, Avatar, Box, Button, Card, CardContent, CardHeader, Chip, Grid2 as Grid, Link, Stack, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate, useParams } from 'react-router-dom';
import { adminApi } from '@/api/endpoints';
import type { AdminTechnicianDetailDto, VerificationDocType } from '@/api/types';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { StatusChip } from '@/components/StatusChip';
import { RatingStars } from '@/components/RatingStars';
import { ProtectedImage } from '@/components/ProtectedImage';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { CooldownButton } from '@/components/CooldownButton';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { useProtectedImage } from '@/hooks/useProtectedImage';
import { formatDateTime, formatNumber, localized } from '@/i18n/format';
import { BookingsTable } from '@/pages/shared/BookingsTable';
import { ReasonDialog } from './adminShared';

const DOC_TYPES: VerificationDocType[] = ['PROFILE_PHOTO', 'NATIONAL_ID_FRONT', 'NATIONAL_ID_BACK', 'CERTIFICATE'];

function Header({ detail }: { detail: AdminTechnicianDetailDto }) {
  const { t, i18n } = useTranslation();
  const p = detail.profile;
  const { src } = useProtectedImage(p.photoUrl ?? null);
  return (
    <Stack direction="row" spacing={2} alignItems="center">
      <Avatar src={src ?? undefined} sx={{ width: 72, height: 72 }}>{(p.fullName ?? '?').slice(0, 1)}</Avatar>
      <Box sx={{ flex: 1 }}>
        <Typography variant="h4">{p.fullName}</Typography>
        <Typography variant="body2" color="text.secondary">
          {p.nickname} · {p.email} · <span style={{ direction: 'ltr', display: 'inline-block' }}>{p.phone}</span>
        </Typography>
        <Stack direction="row" spacing={1} sx={{ mt: 1 }} useFlexGap flexWrap="wrap">
          <StatusChip kind="verification" value={p.verificationStatus} />
          {detail.deletedAt ? <StatusChip kind="content" value="Deleted" /> : <StatusChip kind="account" value={p.status} />}
          <Chip size="small" label={p.isAvailable ? t('technician.availableNow') : t('technician.unavailable')} variant="outlined" />
          <RatingStars value={p.averageRating} count={p.ratingCount} />
        </Stack>
        <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 0.5 }}>
          {t('technician.skills')}: {(p.skills ?? []).map((s) => localized(s.nameAr, s.nameEn, i18n.language)).join(', ') || '—'} · {t('technician.serviceAreas')}: {(p.areas ?? []).map((a) => localized(a.nameAr, a.nameEn, i18n.language)).join(', ') || '—'}
        </Typography>
      </Box>
    </Stack>
  );
}

/** Admin review of one technician: verification decision, block/unblock, soft delete, documents, recent bookings. */
export function AdminTechnicianDetailPage() {
  const { id } = useParams();
  const technicianId = Number(id);
  const { t } = useTranslation();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const [dialog, setDialog] = useState<null | 'approve' | 'reject' | 'block' | 'delete' | 'unblock'>(null);
  const query = useQuery({ queryKey: ['admin', 'technician', technicianId], queryFn: () => adminApi.technician(technicianId), enabled: Number.isFinite(technicianId) });
  const done = (data?: AdminTechnicianDetailDto) => {
    if (data) queryClient.setQueryData(['admin', 'technician', technicianId], data);
    void queryClient.invalidateQueries({ queryKey: ['admin'] });
    setDialog(null);
  };
  const approve = useMutation({ mutationFn: (note: string) => adminApi.approveTechnician(technicianId, note || null), onSuccess: done, onError: handleError });
  const reject = useMutation({ mutationFn: (note: string) => adminApi.rejectTechnician(technicianId, note), onSuccess: done, onError: handleError });
  const block = useMutation({ mutationFn: (reason: string) => adminApi.blockTechnician(technicianId, reason), onSuccess: done, onError: handleError });
  const unblock = useMutation({ mutationFn: () => adminApi.unblockTechnician(technicianId), onSuccess: done, onError: handleError });
  const remove = useMutation({ mutationFn: (reason: string) => adminApi.deleteTechnician(technicianId, reason), onSuccess: () => { done(); navigate('/admin/technicians'); }, onError: handleError });

  if (query.isLoading) return <LoadingState />;
  if (query.isError || !query.data) return <ErrorState error={query.error} onRetry={() => query.refetch()} />;
  const detail = query.data;
  const p = detail.profile;
  const docs = p.documents ?? [];
  const deleted = Boolean(detail.deletedAt);
  return (
    <Box>
      <PageHeader title={`${t('roles.Technician')} #${p.id}`} actions={<Button onClick={() => navigate('/admin/technicians')}>{t('common.back')}</Button>} />
      <Card sx={{ mb: 3 }}>
        <CardContent>
          <Header detail={detail} />
          {detail.blockReason && <Alert severity="error" sx={{ mt: 2 }}>{t('admin.blockedReason', { reason: detail.blockReason, when: formatDateTime(detail.blockedAt) })}</Alert>}
          {deleted && <Alert severity="warning" sx={{ mt: 2 }}>{t('admin.deletedAt', { when: formatDateTime(detail.deletedAt), reason: detail.deleteReason ?? '' })}</Alert>}
          {p.verificationNote && <Alert severity="info" sx={{ mt: 2 }}>{t('verification.note')}: {p.verificationNote}</Alert>}
          {!deleted && (
            <Stack direction="row" spacing={1} sx={{ mt: 2 }} useFlexGap flexWrap="wrap">
              {p.verificationStatus !== 'Verified' && (
                <CooldownButton variant="contained" color="success" onAction={async () => setDialog('approve')}>
                  {t('verification.approve')}
                </CooldownButton>
              )}
              {p.verificationStatus !== 'Rejected' && (
                <Button variant="outlined" color="warning" onClick={() => setDialog('reject')}>
                  {t('verification.reject')}
                </Button>
              )}
              {p.status === 'Blocked' ? (
                <Button variant="outlined" onClick={() => setDialog('unblock')}>{t('admin.unblock')}</Button>
              ) : (
                <Button variant="outlined" color="error" onClick={() => setDialog('block')}>{t('admin.block')}</Button>
              )}
              <Button variant="text" color="error" onClick={() => setDialog('delete')}>{t('admin.softDelete')}</Button>
            </Stack>
          )}
        </CardContent>
      </Card>
      <Grid container spacing={3}>
        <Grid size={{ xs: 12, md: 5 }}>
          <Card>
            <CardHeader title={t('verification.documents')} subheader={t('admin.documentsPrivacy')} />
            <CardContent>
              {docs.length === 0 && <Typography variant="body2" color="text.secondary">{t('verification.noDocs')}</Typography>}
              <Stack spacing={2}>
                {DOC_TYPES.filter((type) => docs.some((d) => d.docType === type)).map((type) => (
                  <Box key={type}>
                    <Typography variant="subtitle2" sx={{ mb: 1 }}>{t(`verification.docs.${type}`)}</Typography>
                    <Stack direction="row" spacing={1} useFlexGap flexWrap="wrap">
                      {docs.filter((d) => d.docType === type).map((d) => (
                        <Box key={d.id}>
                          {(d.fileName ?? '').toLowerCase().endsWith('.pdf') ? (
                            <Chip component={Link} href={d.url ?? '#'} target="_blank" rel="noopener" clickable label={d.fileName} variant="outlined" />
                          ) : (
                            <ProtectedImage url={d.url} alt={t(`verification.docs.${type}`)} height={120} width={170} onClick={() => window.open(d.url ?? '#', '_blank', 'noopener')} />
                          )}
                          <Typography variant="caption" color="text.secondary" display="block">{formatDateTime(d.uploadedAt)}</Typography>
                        </Box>
                      ))}
                    </Stack>
                  </Box>
                ))}
              </Stack>
            </CardContent>
          </Card>
        </Grid>
        <Grid size={{ xs: 12, md: 7 }}>
          <Stack spacing={3}>
            <Card>
              <CardHeader title={t('admin.summary')} />
              <CardContent>
                <Grid container spacing={2}>
                  <Grid size={{ xs: 6, sm: 3 }}><Typography variant="caption" color="text.secondary">{t('dashboard.activeBookings')}</Typography><Typography variant="h5">{formatNumber(detail.activeBookings)}</Typography></Grid>
                  <Grid size={{ xs: 6, sm: 3 }}><Typography variant="caption" color="text.secondary">{t('dashboard.completedBookings')}</Typography><Typography variant="h5">{formatNumber(detail.completedBookings)}</Typography></Grid>
                  <Grid size={{ xs: 6, sm: 3 }}><Typography variant="caption" color="text.secondary">{t('admin.penaltyPoints')}</Typography><Typography variant="h5">{formatNumber(detail.penaltyPoints)}</Typography></Grid>
                  <Grid size={{ xs: 6, sm: 3 }}><Typography variant="caption" color="text.secondary">{t('technician.yearsOfExperience')}</Typography><Typography variant="h5">{formatNumber(p.yearsOfExperience)}</Typography></Grid>
                </Grid>
                {p.bio && <Typography variant="body2" sx={{ mt: 2, whiteSpace: 'pre-wrap' }}>{p.bio}</Typography>}
                <Typography variant="caption" color="text.secondary" display="block" sx={{ mt: 1 }}>
                  {t('common.createdAt')}: {formatDateTime(p.createdAt)}{detail.verifiedAt ? ` · ${t('verification.verifiedAt')}: ${formatDateTime(detail.verifiedAt)}` : ''}
                </Typography>
              </CardContent>
            </Card>
            <Card>
              <CardHeader title={t('dashboard.recentBookings')} />
              <BookingsTable items={detail.recentBookings ?? []} role="Admin" />
            </Card>
          </Stack>
        </Grid>
      </Grid>
      <ReasonDialog open={dialog === 'approve'} title={t('verification.approveTitle')} label={t('common.note')} required={false} confirmLabel={t('verification.approve')} onClose={() => setDialog(null)} onConfirm={(v) => approve.mutateAsync(v)} />
      <ReasonDialog open={dialog === 'reject'} title={t('verification.rejectTitle')} label={t('verification.rejectReason')} destructive confirmLabel={t('verification.reject')} onClose={() => setDialog(null)} onConfirm={(v) => reject.mutateAsync(v)} />
      <ReasonDialog open={dialog === 'block'} title={t('admin.blockTitle')} label={t('bookings.reason')} description={t('admin.blockDescription')} destructive confirmLabel={t('admin.block')} onClose={() => setDialog(null)} onConfirm={(v) => block.mutateAsync(v)} />
      <ReasonDialog open={dialog === 'delete'} title={t('admin.deleteTitle')} label={t('bookings.reason')} description={t('admin.deleteDescription')} destructive confirmLabel={t('admin.softDelete')} onClose={() => setDialog(null)} onConfirm={(v) => remove.mutateAsync(v)} />
      <ConfirmDialog open={dialog === 'unblock'} title={t('admin.unblockTitle')} description={t('admin.unblockDescription')} confirmLabel={t('admin.unblock')} onClose={() => setDialog(null)} onConfirm={() => unblock.mutateAsync().catch(() => undefined)} />
    </Box>
  );
}

export default AdminTechnicianDetailPage;
