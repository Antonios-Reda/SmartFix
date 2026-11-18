import { Box, Button, Card, CardContent, CardHeader, Chip, Dialog, DialogActions, DialogContent, DialogTitle, FormControlLabel, IconButton, MenuItem, Stack, Switch, Table, TableBody, TableCell, TableHead, TableRow, TextField, Tooltip, Typography } from '@mui/material';
import EditOutlinedIcon from '@mui/icons-material/EditOutlined';
import DeleteOutlineIcon from '@mui/icons-material/DeleteOutline';
import AddIcon from '@mui/icons-material/Add';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { adminApi } from '@/api/endpoints';
import { PricingUnitValues, type PricingUnit, type ServiceCategoryDto, type ServiceDto, type UpsertCategoryRequest, type UpsertServiceRequest } from '@/api/types';
import { PageHeader } from '@/components/PageHeader';
import { LoadingState } from '@/components/LoadingState';
import { ErrorState } from '@/components/ErrorState';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { CooldownButton } from '@/components/CooldownButton';
import { useApiErrorHandler } from '@/hooks/useApiErrorHandler';
import { formatMoney, localized } from '@/i18n/format';

type CategoryDraft = UpsertCategoryRequest & { id?: number };
type ServiceDraft = UpsertServiceRequest & { id?: number };

function CategoryDialog({ draft, onClose, onSave }: { draft: CategoryDraft | null; onClose: () => void; onSave: (d: CategoryDraft) => Promise<unknown> }) {
  const { t } = useTranslation();
  const [d, setD] = useState<CategoryDraft | null>(null);
  const value = d ?? draft;
  const set = (patch: Partial<CategoryDraft>) => setD({ ...(value as CategoryDraft), ...patch });
  const valid = Boolean(value?.nameAr?.trim() && value?.nameEn?.trim() && value?.slug?.trim());
  return (
    <Dialog open={draft != null} onClose={onClose} fullWidth maxWidth="sm" TransitionProps={{ onExited: () => setD(null) }}>
      <DialogTitle>{draft?.id ? t('catalog.editCategory') : t('catalog.newCategory')}</DialogTitle>
      <DialogContent>
        {value && (
          <Stack spacing={2} sx={{ mt: 1 }}>
            <TextField label={t('catalog.nameAr')} value={value.nameAr ?? ''} onChange={(e) => set({ nameAr: e.target.value })} inputProps={{ dir: 'rtl', maxLength: 120 }} required />
            <TextField label={t('catalog.nameEn')} value={value.nameEn ?? ''} onChange={(e) => set({ nameEn: e.target.value })} inputProps={{ dir: 'ltr', maxLength: 120 }} required />
            <TextField label={t('catalog.slug')} value={value.slug ?? ''} onChange={(e) => set({ slug: e.target.value.toLowerCase().replace(/[^a-z0-9-]/g, '-') })} inputProps={{ dir: 'ltr', maxLength: 60 }} helperText={t('catalog.slugHint')} required />
            <TextField label={t('catalog.descriptionAr')} value={value.descriptionAr ?? ''} onChange={(e) => set({ descriptionAr: e.target.value })} multiline inputProps={{ dir: 'rtl', maxLength: 500 }} />
            <TextField label={t('catalog.descriptionEn')} value={value.descriptionEn ?? ''} onChange={(e) => set({ descriptionEn: e.target.value })} multiline inputProps={{ dir: 'ltr', maxLength: 500 }} />
            <Stack direction="row" spacing={2}>
              <TextField label={t('catalog.iconKey')} value={value.iconKey ?? ''} onChange={(e) => set({ iconKey: e.target.value })} inputProps={{ dir: 'ltr', maxLength: 40 }} sx={{ flex: 1 }} />
              <TextField type="number" label={t('catalog.sortOrder')} value={value.sortOrder} onChange={(e) => set({ sortOrder: Number(e.target.value) })} sx={{ width: 140 }} />
            </Stack>
            <FormControlLabel control={<Switch checked={value.isActive} onChange={(e) => set({ isActive: e.target.checked })} />} label={t('catalog.active')} />
          </Stack>
        )}
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>{t('common.cancel')}</Button>
        <CooldownButton variant="contained" disabled={!valid} onAction={() => onSave(value as CategoryDraft).catch(() => undefined)}>{t('common.save')}</CooldownButton>
      </DialogActions>
    </Dialog>
  );
}

function ServiceDialog({ draft, categories, onClose, onSave }: { draft: ServiceDraft | null; categories: ServiceCategoryDto[]; onClose: () => void; onSave: (d: ServiceDraft) => Promise<unknown> }) {
  const { t, i18n } = useTranslation();
  const [d, setD] = useState<ServiceDraft | null>(null);
  const value = d ?? draft;
  const set = (patch: Partial<ServiceDraft>) => setD({ ...(value as ServiceDraft), ...patch });
  const valid = Boolean(value?.nameAr?.trim() && value?.nameEn?.trim() && value && value.categoryId > 0 && value.basePrice > 0);
  return (
    <Dialog open={draft != null} onClose={onClose} fullWidth maxWidth="sm" TransitionProps={{ onExited: () => setD(null) }}>
      <DialogTitle>{draft?.id ? t('catalog.editService') : t('catalog.newService')}</DialogTitle>
      <DialogContent>
        {value && (
          <Stack spacing={2} sx={{ mt: 1 }}>
            <TextField select label={t('requests.category')} value={value.categoryId || ''} onChange={(e) => set({ categoryId: Number(e.target.value) })} required>
              {categories.map((c) => (
                <MenuItem key={c.id} value={c.id}>{localized(c.nameAr, c.nameEn, i18n.language)}</MenuItem>
              ))}
            </TextField>
            <TextField label={t('catalog.nameAr')} value={value.nameAr ?? ''} onChange={(e) => set({ nameAr: e.target.value })} inputProps={{ dir: 'rtl', maxLength: 150 }} required />
            <TextField label={t('catalog.nameEn')} value={value.nameEn ?? ''} onChange={(e) => set({ nameEn: e.target.value })} inputProps={{ dir: 'ltr', maxLength: 150 }} required />
            <TextField label={t('catalog.descriptionAr')} value={value.descriptionAr ?? ''} onChange={(e) => set({ descriptionAr: e.target.value })} multiline inputProps={{ dir: 'rtl', maxLength: 1000 }} />
            <TextField label={t('catalog.descriptionEn')} value={value.descriptionEn ?? ''} onChange={(e) => set({ descriptionEn: e.target.value })} multiline inputProps={{ dir: 'ltr', maxLength: 1000 }} />
            <Stack direction="row" spacing={2}>
              <TextField select label={t('pricing.unit')} value={value.pricingUnit} onChange={(e) => set({ pricingUnit: e.target.value as PricingUnit })} sx={{ flex: 1 }}>
                {PricingUnitValues.map((u) => (
                  <MenuItem key={u} value={u}>{t(`pricingUnit.${u}`)}</MenuItem>
                ))}
              </TextField>
              <TextField type="number" label={`${t('pricing.unitPrice')} (EGP)`} value={value.basePrice} onChange={(e) => set({ basePrice: Number(e.target.value) })} inputProps={{ min: 0.01, step: 0.01 }} sx={{ flex: 1 }} required />
            </Stack>
            <FormControlLabel control={<Switch checked={value.isActive} onChange={(e) => set({ isActive: e.target.checked })} />} label={t('catalog.active')} />
          </Stack>
        )}
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>{t('common.cancel')}</Button>
        <CooldownButton variant="contained" disabled={!valid} onAction={() => onSave(value as ServiceDraft).catch(() => undefined)}>{t('common.save')}</CooldownButton>
      </DialogActions>
    </Dialog>
  );
}

/** Catalog management: categories and services (name_ar/name_en, pricing unit, base price, active flag). */
export function AdminCatalogPage() {
  const { t, i18n } = useTranslation();
  const queryClient = useQueryClient();
  const handleError = useApiErrorHandler();
  const query = useQuery({ queryKey: ['admin', 'catalog'], queryFn: adminApi.catalog });
  const [categoryDraft, setCategoryDraft] = useState<CategoryDraft | null>(null);
  const [serviceDraft, setServiceDraft] = useState<ServiceDraft | null>(null);
  const [deleting, setDeleting] = useState<{ kind: 'category' | 'service'; id: number; name: string } | null>(null);
  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: ['admin', 'catalog'] });
    void queryClient.invalidateQueries({ queryKey: ['catalog'] });
  };
  const saveCategory = useMutation({
    mutationFn: ({ id, ...body }: CategoryDraft) => (id ? adminApi.updateCategory(id, body) : adminApi.createCategory(body)),
    onSuccess: () => { invalidate(); setCategoryDraft(null); },
    onError: handleError,
  });
  const saveService = useMutation({
    mutationFn: ({ id, ...body }: ServiceDraft) => (id ? adminApi.updateService(id, body) : adminApi.createService(body)),
    onSuccess: () => { invalidate(); setServiceDraft(null); },
    onError: handleError,
  });
  const remove = useMutation({
    mutationFn: (target: { kind: 'category' | 'service'; id: number }) => (target.kind === 'category' ? adminApi.deleteCategory(target.id) : adminApi.deleteService(target.id)),
    onSuccess: () => { invalidate(); setDeleting(null); },
    onError: handleError,
  });
  if (query.isLoading) return <LoadingState />;
  if (query.isError || !query.data) return <ErrorState error={query.error} onRetry={() => query.refetch()} />;
  const groups = query.data;
  const categories = groups.map((g) => g.category);
  const newCategory = (): CategoryDraft => ({ slug: '', nameAr: '', nameEn: '', descriptionAr: '', descriptionEn: '', iconKey: '', sortOrder: categories.length + 1, isActive: true });
  const newService = (categoryId: number): ServiceDraft => ({ categoryId, nameAr: '', nameEn: '', descriptionAr: '', descriptionEn: '', pricingUnit: 'FIXED', basePrice: 0, currency: 'EGP', isActive: true });
  const editService = (s: ServiceDto): ServiceDraft => ({ id: s.id, categoryId: s.categoryId, nameAr: s.nameAr, nameEn: s.nameEn, descriptionAr: s.descriptionAr, descriptionEn: s.descriptionEn, pricingUnit: s.pricingUnit, basePrice: s.basePrice, currency: s.currency ?? 'EGP', isActive: s.isActive });
  const editCategory = (c: ServiceCategoryDto): CategoryDraft => ({ id: c.id, slug: c.slug, nameAr: c.nameAr, nameEn: c.nameEn, descriptionAr: c.descriptionAr, descriptionEn: c.descriptionEn, iconKey: c.iconKey, sortOrder: c.sortOrder, isActive: c.isActive });
  return (
    <Box>
      <PageHeader title={t('nav.catalog')} subtitle={t('admin.catalogSubtitle')} actions={<Button variant="contained" startIcon={<AddIcon />} onClick={() => setCategoryDraft(newCategory())}>{t('catalog.newCategory')}</Button>} />
      <Stack spacing={3}>
        {groups.map(({ category, services = [] }) => (
          <Card key={category.id}>
            <CardHeader
              title={
                <Stack direction="row" spacing={1} alignItems="center">
                  <Typography variant="h5">{localized(category.nameAr, category.nameEn, i18n.language)}</Typography>
                  <Chip size="small" label={category.slug} variant="outlined" sx={{ direction: 'ltr' }} />
                  {!category.isActive && <Chip size="small" color="warning" label={t('catalog.inactive')} />}
                </Stack>
              }
              subheader={localized(category.descriptionAr, category.descriptionEn, i18n.language)}
              action={
                <Stack direction="row" spacing={0.5}>
                  <Button size="small" startIcon={<AddIcon />} onClick={() => setServiceDraft(newService(category.id))}>{t('catalog.newService')}</Button>
                  <Tooltip title={t('common.edit')}><IconButton onClick={() => setCategoryDraft(editCategory(category))}><EditOutlinedIcon /></IconButton></Tooltip>
                  <Tooltip title={t('common.delete')}><IconButton color="error" onClick={() => setDeleting({ kind: 'category', id: category.id, name: localized(category.nameAr, category.nameEn, i18n.language) })}><DeleteOutlineIcon /></IconButton></Tooltip>
                </Stack>
              }
            />
            <CardContent sx={{ pt: 0 }}>
              {(services ?? []).length === 0 ? (
                <Typography variant="body2" color="text.secondary">{t('catalog.noServices')}</Typography>
              ) : (
                <Table size="small">
                  <TableHead>
                    <TableRow>
                      <TableCell>{t('catalog.nameAr')}</TableCell>
                      <TableCell>{t('catalog.nameEn')}</TableCell>
                      <TableCell>{t('pricing.unit')}</TableCell>
                      <TableCell align="right">{t('pricing.unitPrice')}</TableCell>
                      <TableCell>{t('common.status')}</TableCell>
                      <TableCell align="right">{t('common.actions')}</TableCell>
                    </TableRow>
                  </TableHead>
                  <TableBody>
                    {(services ?? []).map((s) => (
                      <TableRow key={s.id} hover>
                        <TableCell sx={{ direction: 'rtl', textAlign: 'start' }}>{s.nameAr}</TableCell>
                        <TableCell sx={{ direction: 'ltr', textAlign: 'start' }}>{s.nameEn}</TableCell>
                        <TableCell>{t(`pricingUnit.${s.pricingUnit}`)}</TableCell>
                        <TableCell align="right">{formatMoney(s.basePrice, s.currency ?? 'EGP')}</TableCell>
                        <TableCell>{s.isActive ? <Chip size="small" color="success" variant="outlined" label={t('catalog.active')} /> : <Chip size="small" color="warning" variant="outlined" label={t('catalog.inactive')} />}</TableCell>
                        <TableCell align="right">
                          <IconButton size="small" onClick={() => setServiceDraft(editService(s))}><EditOutlinedIcon fontSize="small" /></IconButton>
                          <IconButton size="small" color="error" onClick={() => setDeleting({ kind: 'service', id: s.id, name: localized(s.nameAr, s.nameEn, i18n.language) })}><DeleteOutlineIcon fontSize="small" /></IconButton>
                        </TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              )}
            </CardContent>
          </Card>
        ))}
      </Stack>
      <CategoryDialog draft={categoryDraft} onClose={() => setCategoryDraft(null)} onSave={(d) => saveCategory.mutateAsync(d)} />
      <ServiceDialog draft={serviceDraft} categories={categories} onClose={() => setServiceDraft(null)} onSave={(d) => saveService.mutateAsync(d)} />
      <ConfirmDialog open={deleting != null} title={t('catalog.deleteTitle')} description={t('catalog.deleteDescription', { name: deleting?.name ?? '' })} destructive confirmLabel={t('common.delete')} onClose={() => setDeleting(null)} onConfirm={() => remove.mutateAsync(deleting!).catch(() => undefined)} />
    </Box>
  );
}

export default AdminCatalogPage;
