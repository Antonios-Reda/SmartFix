import { Box, Button, Card, CardContent, Grid2 as Grid, Stack, Typography } from '@mui/material';
import HandymanOutlinedIcon from '@mui/icons-material/HandymanOutlined';
import VerifiedUserOutlinedIcon from '@mui/icons-material/VerifiedUserOutlined';
import LocationOnOutlinedIcon from '@mui/icons-material/LocationOnOutlined';
import PaymentsOutlinedIcon from '@mui/icons-material/PaymentsOutlined';
import { useQuery } from '@tanstack/react-query';
import { Link as RouterLink } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { catalogApi } from '@/api/endpoints';
import { formatMoney, pickName } from '@/i18n/format';

export function LandingPage() {
  const { t } = useTranslation();
  const { data: catalog } = useQuery({ queryKey: ['catalog', 'services'], queryFn: catalogApi.services });
  const features = [
    { icon: <VerifiedUserOutlinedIcon color="primary" />, title: t('landing.features.verified.title'), text: t('landing.features.verified.text') },
    { icon: <LocationOnOutlinedIcon color="primary" />, title: t('landing.features.tracking.title'), text: t('landing.features.tracking.text') },
    { icon: <PaymentsOutlinedIcon color="primary" />, title: t('landing.features.pricing.title'), text: t('landing.features.pricing.text') },
    { icon: <HandymanOutlinedIcon color="primary" />, title: t('landing.features.support.title'), text: t('landing.features.support.text') },
  ];
  return (
    <Box>
      <Box sx={{ py: { xs: 4, md: 8 }, textAlign: 'center', maxWidth: 760, mx: 'auto' }}>
        <Typography variant="h1" sx={{ mb: 2 }}>
          {t('landing.headline')}
        </Typography>
        <Typography variant="body1" color="text.secondary" sx={{ mb: 4 }}>
          {t('landing.subheadline')}
        </Typography>
        <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} justifyContent="center">
          <Button component={RouterLink} to="/register" variant="contained" size="large">
            {t('landing.ctaCustomer')}
          </Button>
          <Button component={RouterLink} to="/register/technician" variant="outlined" size="large">
            {t('landing.ctaTechnician')}
          </Button>
        </Stack>
      </Box>
      <Grid container spacing={2} sx={{ mb: 6 }}>
        {features.map((f) => (
          <Grid key={f.title} size={{ xs: 12, sm: 6, md: 3 }}>
            <Card sx={{ height: '100%' }}>
              <CardContent>
                {f.icon}
                <Typography variant="h5" sx={{ mt: 1 }}>
                  {f.title}
                </Typography>
                <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>
                  {f.text}
                </Typography>
              </CardContent>
            </Card>
          </Grid>
        ))}
      </Grid>
      {catalog && catalog.length > 0 && (
        <Box>
          <Typography variant="h2" sx={{ mb: 2 }}>
            {t('landing.services')}
          </Typography>
          <Grid container spacing={2}>
            {catalog.map((c) => (
              <Grid key={c.category.id} size={{ xs: 12, sm: 6, md: 4 }}>
                <Card sx={{ height: '100%' }}>
                  <CardContent>
                    <Typography variant="h5">{pickName(c.category.nameAr, c.category.nameEn)}</Typography>
                    <Stack spacing={0.5} sx={{ mt: 1 }}>
                      {(c.services ?? []).slice(0, 4).map((s) => (
                        <Stack key={s.id} direction="row" justifyContent="space-between">
                          <Typography variant="body2">{pickName(s.nameAr, s.nameEn)}</Typography>
                          <Typography variant="body2" color="text.secondary">
                            {formatMoney(s.basePrice, s.currency ?? 'EGP')} / {t(`pricingUnit.${s.pricingUnit}`)}
                          </Typography>
                        </Stack>
                      ))}
                    </Stack>
                  </CardContent>
                </Card>
              </Grid>
            ))}
          </Grid>
        </Box>
      )}
    </Box>
  );
}

export default LandingPage;
