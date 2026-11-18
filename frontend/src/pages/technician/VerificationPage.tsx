import { Alert, Box, Card, CardContent, CardHeader, Chip, Grid2 as Grid, Link, Stack, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSnackbar } from 'notistack';
import { techniciansApi } from '@/api/endpoints';
import type { VerificationDocType } from '@/api/types';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { StatusChip } from '@/components/StatusChip';
import { FilePicker } from '@/components/FilePicker';
import { CooldownButton } from '@/components/CooldownButton';
import { ProtectedImage } from '@/components/ProtectedImage';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { formatDateTime } from '@/i18n/format';

const DOC_TYPES: VerificationDocType[] = ['PROFILE_PHOTO', 'NATIONAL_ID_FRONT', 'NATIONAL_ID_BACK', 'CERTIFICATE'];

/** Verification documents: profile photo + national ID front/back (+ optional certificates). Reviewed by admins. */
export function VerificationPage() {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const { enqueueSnackbar } = useSnackbar();
  const handleError = useApiErrorHandler();
  const profile = useQuery({ queryKey: ['technician', 'profile'], queryFn: techniciansApi.me });
  const [profilePhoto, setProfilePhoto] = useState<File[]>([]);
  const [idFront, setIdFront] = useState<File[]>([]);
  const [idBack, setIdBack] = useState<File[]>([]);
  const [certificates, setCertificates] = useState<File[]>([]);
  const upload = useMutation({
    mutationFn: () => techniciansApi.uploadVerificationDocs({ profilePhoto: profilePhoto[0], nationalIdFront: idFront[0], nationalIdBack: idBack[0], certificates }),
    onSuccess: (data) => {
      queryClient.setQueryData(['technician', 'profile'], data);
      void queryClient.invalidateQueries({ queryKey: ['technician', 'dashboard'] });
      setProfilePhoto([]); setIdFront([]); setIdBack([]); setCertificates([]);
      enqueueSnackbar(t('verification.uploaded'), { variant: 'success' });
    },
    onError: handleError,
  });
  if (profile.isLoading) return <LoadingState />;
  if (profile.isError || !profile.data) return <ErrorState error={profile.error} onRetry={() => profile.refetch()} />;
  const docs = profile.data.documents ?? [];
  const has = (type: VerificationDocType) => docs.some((d) => d.docType === type);
  const anySelected = profilePhoto.length + idFront.length + idBack.length + certificates.length > 0;
  const status = profile.data.verificationStatus;
  return (
    <Box>
      <PageHeader title={t('nav.verification')} subtitle={t('verification.subtitle')} actions={<StatusChip kind="verification" value={status} size="medium" />} />
      <Alert severity={status === 'Verified' ? 'success' : status === 'Rejected' ? 'error' : 'info'} sx={{ mb: 3 }}>
        {t(`verification.banner.${status}`)}
        {profile.data.verificationNote && ` — ${profile.data.verificationNote}`}
      </Alert>
      <Grid container spacing={3}>
        <Grid size={{ xs: 12, md: 6 }}>
          <Card>
            <CardHeader title={t('verification.uploadTitle')} subheader={t('verification.privacyNote')} />
            <CardContent>
              <Stack spacing={2}>
                <FilePicker label={t('verification.docs.PROFILE_PHOTO')} files={profilePhoto} onChange={setProfilePhoto} maxFiles={1} maxSizeMb={5} helperText={has('PROFILE_PHOTO') ? t('verification.alreadyUploaded') : undefined} />
                <FilePicker label={t('verification.docs.NATIONAL_ID_FRONT')} files={idFront} onChange={setIdFront} maxFiles={1} maxSizeMb={10} accept="image/jpeg,image/png,image/webp,application/pdf" helperText={has('NATIONAL_ID_FRONT') ? t('verification.alreadyUploaded') : undefined} />
                <FilePicker label={t('verification.docs.NATIONAL_ID_BACK')} files={idBack} onChange={setIdBack} maxFiles={1} maxSizeMb={10} accept="image/jpeg,image/png,image/webp,application/pdf" helperText={has('NATIONAL_ID_BACK') ? t('verification.alreadyUploaded') : undefined} />
                <FilePicker label={t('verification.docs.CERTIFICATE')} files={certificates} onChange={setCertificates} multiple maxFiles={5} maxSizeMb={10} accept="image/jpeg,image/png,image/webp,application/pdf" helperText={t('verification.certificatesOptional')} />
                <CooldownButton variant="contained" disabled={!anySelected} onAction={() => upload.mutateAsync().catch(() => undefined)} sx={{ alignSelf: 'flex-start' }}>
                  {t('common.upload')}
                </CooldownButton>
              </Stack>
            </CardContent>
          </Card>
        </Grid>
        <Grid size={{ xs: 12, md: 6 }}>
          <Card>
            <CardHeader title={t('verification.submittedDocs')} />
            <CardContent>
              {docs.length === 0 && <Typography variant="body2" color="text.secondary">{t('verification.noDocs')}</Typography>}
              <Stack spacing={2}>
                {DOC_TYPES.filter((type) => docs.some((d) => d.docType === type)).map((type) => (
                  <Box key={type}>
                    <Typography variant="subtitle2" sx={{ mb: 1 }}>
                      {t(`verification.docs.${type}`)}
                    </Typography>
                    <Stack direction="row" spacing={1} useFlexGap flexWrap="wrap">
                      {docs.filter((d) => d.docType === type).map((d) => (
                        <Box key={d.id}>
                          {(d.fileName ?? '').toLowerCase().endsWith('.pdf') ? (
                            <Chip component={Link} href={d.url ?? '#'} target="_blank" rel="noopener" clickable label={d.fileName} variant="outlined" />
                          ) : (
                            <ProtectedImage url={d.url} alt={t(`verification.docs.${type}`)} height={100} width={140} />
                          )}
                          <Typography variant="caption" color="text.secondary" display="block">
                            {formatDateTime(d.uploadedAt)}
                          </Typography>
                        </Box>
                      ))}
                    </Stack>
                  </Box>
                ))}
              </Stack>
            </CardContent>
          </Card>
        </Grid>
      </Grid>
    </Box>
  );
}

export default VerificationPage;
