import { del, get, post, postForm, postIdempotent, put, newIdempotencyKey } from './client';
import type {
  AdminBookingLocationDto, AdminComplaintDetailDto, AdminCustomerDto, AdminDashboardDto, AdminPaymentListItemDto, AdminTechnicianDetailDto,
  AdminTechnicianListItemDto, AiAnalysisDto, AreaDto, AssistantProbeDto, AssistantStatusDto, AuditLogDto, AuthUserDto, BookingDetailDto, BookingStatus, BookingSummaryDto,
  CategoryWithServicesDto, ChangePasswordRequest, ChatReplyDto, ChatSessionDto, CommunityCommentDto, CommunityPostDetailDto, CommunityPostDto,
  ComplaintDto, ComplaintStatus, ContentStatus, CreatePostRequest, CustomerDashboardDto, CustomerProfileDto, FavoriteDto, GovernorateDto,
  LocationUpdateDto, MarkPayoutPaidRequest, MessageDto, AdminPayoutDetailDto, TechnicianPayoutDetailsDto, UpsertTechnicianPayoutDetailsRequest, NotificationDto, PagedResult, PaymentDto, PaymentInstructionsDto, PaymentMethod, PaymentStatus, PayoutDto,
  CommissionAccountDto, CommissionSettlementDto, SubmitSettlementRequest, VerifySettlementRequest, AdminTechnicianCommissionDto, SettlementStatus, ScheduleInfoDto,
  PayoutStatus, PlatformSettingsDto, PriceQuoteDto, PublicPricingDto, RegisterCustomerRequest, RegisterTechnicianRequest, ResolveComplaintRequest,
  ReviewDto, ServiceCategoryDto, ServiceDto, ServiceRequestDetailDto, ServiceRequestStatus, ServiceRequestSummaryDto, TechnicianDashboardDto,
  TechnicianPayoutsDto, TechnicianProfileDto, TechnicianPublicProfileDto, TechnicianSuggestionDto, TrackingSnapshotDto, UpdateAvailabilityRequest,
  UpdateCustomerProfileRequest, UpdatePlatformSettingsRequest, UpdateTechnicianProfileRequest, UpsertCategoryRequest, UpsertServiceRequest,
  UserRole, VerificationStatus, WorkPhotoDto, WorkPhotoType, AccountStatus,
} from './types';

export type Paging = { page?: number; pageSize?: number };

// ---------------- auth
export const authApi = {
  me: () => get<AuthUserDto>('/api/auth/me', undefined, { skipAuthRefresh: false } as never),
  login: (email: string, password: string, role: UserRole) => post<AuthUserDto>('/api/auth/login', { email, password, role }),
  registerCustomer: (body: RegisterCustomerRequest) => post<AuthUserDto>('/api/auth/register/customer', body),
  registerTechnician: (body: RegisterTechnicianRequest) => post<AuthUserDto>('/api/auth/register/technician', body),
  logout: () => post<void>('/api/auth/logout'),
  forgotPassword: (email: string, role: UserRole) => post<{ developmentToken?: string | null }>('/api/auth/forgot-password', { email, role }),
  resetPassword: (token: string, newPassword: string) => post<void>('/api/auth/reset-password', { token, newPassword }),
  changePassword: (body: ChangePasswordRequest) => post<void>('/api/auth/change-password', body),
};

// ---------------- catalog
export const catalogApi = {
  categories: () => get<ServiceCategoryDto[]>('/api/catalog/categories'),
  services: () => get<CategoryWithServicesDto[]>('/api/catalog/services'),
  service: (id: number) => get<ServiceDto>(`/api/catalog/services/${id}`),
  quote: (id: number, quantity: number, urgent: boolean) => get<PriceQuoteDto>(`/api/catalog/services/${id}/quote`, { quantity, urgent }),
  governorates: () => get<GovernorateDto[]>('/api/catalog/governorates'),
  areas: (governorateId: number) => get<AreaDto[]>(`/api/catalog/governorates/${governorateId}/areas`),
  pricing: () => get<PublicPricingDto>('/api/catalog/pricing'),
  /** Server-side scheduling rules and the current Cairo time. */
  schedule: () => get<ScheduleInfoDto>('/api/catalog/schedule'),
};

// ---------------- service requests (customer)
export interface CreateRequestInput {
  serviceId: number;
  description: string;
  governorateId: number;
  areaId: number;
  address: string;
  latitude?: number | null;
  longitude?: number | null;
  preferredDate: string; // ISO
  isUrgent: boolean;
  quantity: number;
  images: File[];
}

export const requestsApi = {
  list: (params: Paging & { status?: ServiceRequestStatus }) => get<PagedResult<ServiceRequestSummaryDto>>('/api/requests', params),
  get: (id: number) => get<ServiceRequestDetailDto>(`/api/requests/${id}`),
  /** Customer moves the appointment (ISO UTC instant); validated server-side with the Cairo-time rules. */
  reschedule: (id: number, preferredDate: string) => put<ServiceRequestDetailDto>(`/api/requests/${id}/schedule`, { preferredDate }),
  create: (input: CreateRequestInput, idempotencyKey = newIdempotencyKey()) => {
    const form = new FormData();
    form.append('serviceId', String(input.serviceId));
    form.append('description', input.description);
    form.append('governorateId', String(input.governorateId));
    form.append('areaId', String(input.areaId));
    form.append('address', input.address);
    if (input.latitude != null) form.append('latitude', String(input.latitude));
    if (input.longitude != null) form.append('longitude', String(input.longitude));
    form.append('preferredDate', input.preferredDate);
    form.append('isUrgent', String(input.isUrgent));
    form.append('quantity', String(input.quantity));
    input.images.forEach((file) => form.append('images', file, file.name));
    return postForm<ServiceRequestDetailDto>('/api/requests', form, { idempotencyKey });
  },
  cancel: (id: number) => post<void>(`/api/requests/${id}/cancel`),
  reanalyze: (id: number) => post<AiAnalysisDto>(`/api/requests/${id}/reanalyze`),
  suggestions: (id: number) => get<TechnicianSuggestionDto[]>(`/api/requests/${id}/suggestions`),
};

// ---------------- bookings
export const bookingsApi = {
  list: (params: Paging & { status?: BookingStatus[]; technicianId?: number; customerId?: number; search?: string; activeOnly?: boolean }) =>
    get<PagedResult<BookingSummaryDto>>('/api/bookings', params, { paramsSerializer: { indexes: null } }),
  get: (id: number) => get<BookingDetailDto>(`/api/bookings/${id}`),
  create: (serviceRequestId: number, technicianId: number, key?: string) => postIdempotent<BookingDetailDto>('/api/bookings', { serviceRequestId, technicianId }, key),
  cancel: (id: number, reason: string) => post<BookingDetailDto>(`/api/bookings/${id}/cancel`, { reason }),
  accept: (id: number) => post<BookingDetailDto>(`/api/bookings/${id}/accept`),
  decline: (id: number, reason: string) => post<BookingDetailDto>(`/api/bookings/${id}/decline`, { reason }),
  setStatus: (id: number, status: BookingStatus) => post<BookingDetailDto>(`/api/bookings/${id}/status`, { status }),
  close: (id: number) => post<BookingDetailDto>(`/api/bookings/${id}/close`),
  uploadPhotos: (id: number, type: WorkPhotoType, files: File[]) => {
    const form = new FormData();
    files.forEach((f) => form.append('photos', f, f.name));
    return postForm<WorkPhotoDto[]>(`/api/bookings/${id}/photos?type=${type}`, form);
  },
  trackingConsent: (id: number, enabled: boolean) => post<BookingDetailDto>(`/api/bookings/${id}/tracking-consent`, { enabled }),
  tracking: (id: number) => get<TrackingSnapshotDto>(`/api/bookings/${id}/tracking`),
  sendLocation: (id: number, latitude: number, longitude: number, accuracyMeters?: number | null) =>
    post<LocationUpdateDto>(`/api/bookings/${id}/location`, { latitude, longitude, accuracyMeters }),
  messages: (id: number, params?: { beforeId?: number; take?: number }) => get<MessageDto[]>(`/api/bookings/${id}/messages`, params),
  sendMessage: (id: number, content: string) => post<MessageDto>(`/api/bookings/${id}/messages`, { content }),
  markRead: (id: number) => post<void>(`/api/bookings/${id}/messages/read`),
  review: (id: number, rating: number, comment: string | null, key?: string) => postIdempotent<ReviewDto>(`/api/bookings/${id}/review`, { rating, comment }, key),
  payment: (id: number) => get<PaymentDto>(`/api/bookings/${id}/payment`),
  selectPaymentMethod: (id: number, method: PaymentMethod) => post<PaymentDto>(`/api/bookings/${id}/payment/method`, { method }),
  /** Technician only (cash): confirms the customer paid in cash; records the commission debt once (idempotent). */
  confirmCashReceived: (id: number, key?: string) => postIdempotent<PaymentDto>(`/api/bookings/${id}/payment/cash-received`, undefined, key),
};

// ---------------- payments
export const paymentsApi = {
  submitProof: (paymentId: number, file: File, note: string | null, transferReference: string | null, idempotencyKey = newIdempotencyKey()) => {
    const form = new FormData();
    form.append('proof', file, file.name);
    if (note) form.append('note', note);
    if (transferReference) form.append('transferReference', transferReference);
    return postForm<PaymentDto>(`/api/payments/${paymentId}/proof`, form, { idempotencyKey });
  },
  instructions: () => get<PaymentInstructionsDto[]>('/api/payments/instructions'),
  myPayouts: () => get<TechnicianPayoutsDto>('/api/payments/payouts/me'),
  myCommission: () => get<CommissionAccountDto>('/api/payments/commission/me'),
  submitSettlement: (body: SubmitSettlementRequest, receipt: File | null, idempotencyKey = newIdempotencyKey()) => {
    const form = new FormData();
    form.append('amount', String(body.amount));
    form.append('method', body.method);
    form.append('transferReference', body.transferReference);
    if (body.note) form.append('note', body.note);
    if (receipt) form.append('receipt', receipt, receipt.name);
    return postForm<CommissionSettlementDto>('/api/payments/commission/settlements', form, { idempotencyKey });
  },
};

// ---------------- complaints
export const complaintsApi = {
  create: (bookingId: number, subject: string, description: string, evidence: File[], idempotencyKey = newIdempotencyKey()) => {
    const form = new FormData();
    form.append('bookingId', String(bookingId));
    form.append('subject', subject);
    form.append('description', description);
    evidence.forEach((f) => form.append('evidence', f, f.name));
    return postForm<ComplaintDto>('/api/complaints', form, { idempotencyKey });
  },
  list: (params: Paging & { status?: ComplaintStatus[]; search?: string }) => get<PagedResult<ComplaintDto>>('/api/complaints', params, { paramsSerializer: { indexes: null } }),
  get: (id: number) => get<ComplaintDto>(`/api/complaints/${id}`),
  respond: (id: number, content: string) => post<ComplaintDto>(`/api/complaints/${id}/responses`, { content }),
};

// ---------------- customers
export const customersApi = {
  me: () => get<CustomerProfileDto>('/api/customers/me'),
  update: (body: UpdateCustomerProfileRequest) => put<CustomerProfileDto>('/api/customers/me', body),
  dashboard: () => get<CustomerDashboardDto>('/api/customers/me/dashboard'),
  favorites: () => get<FavoriteDto[]>('/api/customers/me/favorites'),
  addFavorite: (technicianId: number) => put<void>(`/api/customers/me/favorites/${technicianId}`),
  removeFavorite: (technicianId: number) => del<void>(`/api/customers/me/favorites/${technicianId}`),
  technicianPublic: (technicianId: number) => get<TechnicianPublicProfileDto>(`/api/technicians/${technicianId}/public`),
  technicianReviews: (technicianId: number, params?: Paging) => get<PagedResult<ReviewDto>>(`/api/technicians/${technicianId}/reviews`, params),
};

// ---------------- technicians
export const techniciansApi = {
  me: () => get<TechnicianProfileDto>('/api/technicians/me'),
  update: (body: UpdateTechnicianProfileRequest) => put<TechnicianProfileDto>('/api/technicians/me', body),
  payoutDetails: () => get<TechnicianPayoutDetailsDto>('/api/technicians/me/payout-details'),
  updatePayoutDetails: (body: UpsertTechnicianPayoutDetailsRequest) => put<TechnicianPayoutDetailsDto>('/api/technicians/me/payout-details', body),
  updateSkills: (categoryIds: number[]) => put<TechnicianProfileDto>('/api/technicians/me/skills', { categoryIds }),
  updateAreas: (areaIds: number[]) => put<TechnicianProfileDto>('/api/technicians/me/areas', { areaIds }),
  updateAvailability: (body: UpdateAvailabilityRequest) => put<TechnicianProfileDto>('/api/technicians/me/availability', body),
  uploadPhoto: (file: File) => {
    const form = new FormData();
    form.append('photo', file, file.name);
    return postForm<TechnicianProfileDto>('/api/technicians/me/photo', form);
  },
  uploadVerificationDocs: (docs: { profilePhoto?: File; nationalIdFront?: File; nationalIdBack?: File; certificates?: File[] }) => {
    const form = new FormData();
    if (docs.profilePhoto) form.append('profilePhoto', docs.profilePhoto, docs.profilePhoto.name);
    if (docs.nationalIdFront) form.append('nationalIdFront', docs.nationalIdFront, docs.nationalIdFront.name);
    if (docs.nationalIdBack) form.append('nationalIdBack', docs.nationalIdBack, docs.nationalIdBack.name);
    docs.certificates?.forEach((f) => form.append('certificates', f, f.name));
    return postForm<TechnicianProfileDto>('/api/technicians/me/verification-documents', form);
  },
  dashboard: () => get<TechnicianDashboardDto>('/api/technicians/me/dashboard'),
  reviews: (technicianId: number, params?: Paging) => get<PagedResult<ReviewDto>>(`/api/technicians/${technicianId}/reviews`, params),
};

// ---------------- community (technicians) + admin moderation
export const communityApi = {
  posts: (params: Paging & { search?: string; tag?: string; includeHidden?: boolean }) => get<PagedResult<CommunityPostDto>>('/api/community/posts', params),
  post: (id: number) => get<CommunityPostDetailDto>(`/api/community/posts/${id}`),
  create: (body: CreatePostRequest) => post<CommunityPostDto>('/api/community/posts', body),
  comment: (postId: number, content: string) => post<CommunityCommentDto>(`/api/community/posts/${postId}/comments`, { content }),
  moderatePost: (id: number, status: ContentStatus, reason: string) => post<void>(`/api/admin/community/posts/${id}/moderate?status=${status}`, { reason }),
  moderateComment: (id: number, status: ContentStatus, reason: string) => post<void>(`/api/admin/community/comments/${id}/moderate?status=${status}`, { reason }),
};

// ---------------- support chat (Gemini)
export const chatApi = {
  createSession: () => post<ChatSessionDto>('/api/chat/sessions'),
  getSession: (id: string) => get<ChatSessionDto>(`/api/chat/sessions/${id}`),
  setLanguage: (id: string, language: string) => post<ChatSessionDto>(`/api/chat/sessions/${id}/language`, { language }),
  send: (id: string, content: string) => post<ChatReplyDto>(`/api/chat/sessions/${id}/messages`, { content }),
};

// ---------------- notifications
export const notificationsApi = {
  list: (params: Paging & { unreadOnly?: boolean }) => get<PagedResult<NotificationDto>>('/api/notifications', params),
  markRead: (id: number) => post<void>(`/api/notifications/${id}/read`),
  markAllRead: () => post<void>('/api/notifications/read-all'),
};

// ---------------- admin
export const adminApi = {
  dashboard: () => get<AdminDashboardDto>('/api/admin/dashboard'),
  technicians: (params: Paging & { verification?: VerificationStatus; status?: AccountStatus; includeDeleted?: boolean; search?: string }) =>
    get<PagedResult<AdminTechnicianListItemDto>>('/api/admin/technicians', params),
  technician: (id: number) => get<AdminTechnicianDetailDto>(`/api/admin/technicians/${id}`),
  approveTechnician: (id: number, note: string | null) => post<AdminTechnicianDetailDto>(`/api/admin/technicians/${id}/approve`, { note }),
  rejectTechnician: (id: number, note: string) => post<AdminTechnicianDetailDto>(`/api/admin/technicians/${id}/reject`, { note }),
  blockTechnician: (id: number, reason: string) => post<AdminTechnicianDetailDto>(`/api/admin/technicians/${id}/block`, { reason }),
  unblockTechnician: (id: number) => post<AdminTechnicianDetailDto>(`/api/admin/technicians/${id}/unblock`),
  deleteTechnician: (id: number, reason: string) => del<void>(`/api/admin/technicians/${id}`, { reason }),
  customers: (params: Paging & { status?: AccountStatus; includeDeleted?: boolean; search?: string }) => get<PagedResult<AdminCustomerDto>>('/api/admin/customers', params),
  blockCustomer: (id: number, reason: string) => post<void>(`/api/admin/customers/${id}/block`, { reason }),
  unblockCustomer: (id: number) => post<void>(`/api/admin/customers/${id}/unblock`),
  deleteCustomer: (id: number, reason: string) => del<void>(`/api/admin/customers/${id}`, { reason }),
  payments: (params: Paging & { status?: PaymentStatus; method?: PaymentMethod; search?: string }) => get<PagedResult<AdminPaymentListItemDto>>('/api/admin/payments', params),
  payment: (id: number) => get<PaymentDto>(`/api/admin/payments/${id}`),
  verifyPayment: (id: number) => post<PaymentDto>(`/api/admin/payments/${id}/verify`),
  rejectPayment: (id: number, reason: string) => post<PaymentDto>(`/api/admin/payments/${id}/reject`, { reason }),
  payouts: (params: Paging & { status?: PayoutStatus; technicianId?: number }) => get<PagedResult<PayoutDto>>('/api/admin/payouts', params),
  payout: (id: number) => get<AdminPayoutDetailDto>(`/api/admin/payouts/${id}`),
  technicianPayoutDetails: (id: number) => get<TechnicianPayoutDetailsDto>(`/api/admin/technicians/${id}/payout-details`),
  markPayoutPaid: (id: number, body: MarkPayoutPaidRequest) => post<PayoutDto>(`/api/admin/payouts/${id}/mark-paid`, body),
  settlements: (params: Paging & { status?: SettlementStatus; technicianId?: number }) => get<PagedResult<CommissionSettlementDto>>('/api/admin/settlements', params),
  verifySettlement: (id: number, body: VerifySettlementRequest) => post<CommissionSettlementDto>(`/api/admin/settlements/${id}/verify`, body),
  rejectSettlement: (id: number, reason: string) => post<CommissionSettlementDto>(`/api/admin/settlements/${id}/reject`, { reason }),
  commissionDebtors: () => get<AdminTechnicianCommissionDto[]>('/api/admin/commission/debtors'),
  technicianCommission: (id: number) => get<CommissionAccountDto>(`/api/admin/technicians/${id}/commission`),
  complaint: (id: number) => get<AdminComplaintDetailDto>(`/api/admin/complaints/${id}`),
  setComplaintStatus: (id: number, status: ComplaintStatus) => post<ComplaintDto>(`/api/admin/complaints/${id}/status`, { status }),
  resolveComplaint: (id: number, body: ResolveComplaintRequest) => post<ComplaintDto>(`/api/admin/complaints/${id}/resolve`, body),
  catalog: () => get<CategoryWithServicesDto[]>('/api/admin/catalog'),
  createCategory: (body: UpsertCategoryRequest) => post<ServiceCategoryDto>('/api/admin/catalog/categories', body),
  updateCategory: (id: number, body: UpsertCategoryRequest) => put<ServiceCategoryDto>(`/api/admin/catalog/categories/${id}`, body),
  deleteCategory: (id: number) => del<void>(`/api/admin/catalog/categories/${id}`),
  createService: (body: UpsertServiceRequest) => post<ServiceDto>('/api/admin/catalog/services', body),
  updateService: (id: number, body: UpsertServiceRequest) => put<ServiceDto>(`/api/admin/catalog/services/${id}`, body),
  deleteService: (id: number) => del<void>(`/api/admin/catalog/services/${id}`),
  settings: () => get<PlatformSettingsDto>('/api/admin/settings'),
  updateSettings: (body: UpdatePlatformSettingsRequest) => put<PlatformSettingsDto>('/api/admin/settings', body),
  // support assistant diagnostics (configuration without secrets + live probe)
  assistantStatus: () => get<AssistantStatusDto>('/api/admin/assistant/status'),
  assistantProbe: () => post<AssistantProbeDto>('/api/admin/assistant/probe'),
  auditLogs: (params: Paging & { action?: string; entityType?: string; adminId?: number; from?: string; to?: string }) => get<PagedResult<AuditLogDto>>('/api/admin/audit-logs', params),
  bookingLocations: (bookingId: number) => get<AdminBookingLocationDto>(`/api/admin/bookings/${bookingId}/locations`),
};
