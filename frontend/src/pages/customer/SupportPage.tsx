import { Box, Card, CardContent, Grid, Stack, Typography } from '@mui/material';
import { useTranslation } from 'react-i18next';
import { PageHeader } from '@/components/PageHeader';
import { SupportChatWidget } from '@/components/chat/SupportChatWidget';

/** Plain support assistant page: catalog-backed Gemini chatbot with graceful fallback when unavailable. */
export function SupportPage() {
  const { t } = useTranslation();
  return (
    <Box>
      <PageHeader title={t('nav.support')} subtitle={t('support.subtitle')} />
      <Grid container spacing={3}>
        <Grid item xs={12} md={8}>
          <SupportChatWidget />
        </Grid>
        <Grid item xs={12} md={4}>
          <Card>
            <CardContent>
              <Stack spacing={1}>
                <Typography variant="subtitle1" fontWeight={700}>
                  {t('support.howItWorksTitle')}
                </Typography>
                <Typography variant="body2" color="text.secondary">
                  {t('support.howItWorks1')}
                </Typography>
                <Typography variant="body2" color="text.secondary">
                  {t('support.howItWorks2')}
                </Typography>
                <Typography variant="body2" color="text.secondary">
                  {t('support.howItWorks3')}
                </Typography>
              </Stack>
            </CardContent>
          </Card>
        </Grid>
      </Grid>
    </Box>
  );
}

export default SupportPage;
