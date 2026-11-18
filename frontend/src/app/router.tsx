import { lazy, Suspense, type ReactNode } from 'react';
import { createBrowserRouter, Navigate, Outlet, RouterProvider } from 'react-router-dom';
import { LoadingScreen } from '@/components/LoadingScreen';
import { RequireRole, RedirectIfAuthenticated } from '@/auth/guards';
import { PublicLayout } from '@/layouts/PublicLayout';
import { CustomerLayout } from '@/layouts/CustomerLayout';
import { TechnicianLayout } from '@/layouts/TechnicianLayout';
import { AdminLayout } from '@/layouts/AdminLayout';

// Public
const LandingPage = lazy(() => import('@/pages/public/LandingPage'));
const LoginPage = lazy(() => import('@/pages/public/LoginPage'));
const RegisterCustomerPage = lazy(() => import('@/pages/public/RegisterCustomerPage'));
const RegisterTechnicianPage = lazy(() => import('@/pages/public/RegisterTechnicianPage'));
const ForgotPasswordPage = lazy(() => import('@/pages/public/ForgotPasswordPage'));
const ResetPasswordPage = lazy(() => import('@/pages/public/ResetPasswordPage'));
const NotFoundPage = lazy(() => import('@/pages/public/NotFoundPage'));
// Shared
const BookingDetailPage = lazy(() => import('@/pages/shared/booking/BookingDetailPage'));
const BookingsListPage = lazy(() => import('@/pages/customer/BookingsListPage'));
// Customer
const CustomerDashboardPage = lazy(() => import('@/pages/customer/CustomerDashboardPage'));
const NewRequestPage = lazy(() => import('@/pages/customer/NewRequestPage'));
const RequestsListPage = lazy(() => import('@/pages/customer/RequestsListPage'));
const RequestDetailPage = lazy(() => import('@/pages/customer/RequestDetailPage'));
const ComplaintsPage = lazy(() => import('@/pages/customer/ComplaintsPage'));
const FavoritesPage = lazy(() => import('@/pages/customer/FavoritesPage'));
const SupportPage = lazy(() => import('@/pages/customer/SupportPage'));
const CustomerProfilePage = lazy(() => import('@/pages/customer/CustomerProfilePage'));
// Technician
const TechnicianDashboardPage = lazy(() => import('@/pages/technician/TechnicianDashboardPage'));
const VerificationPage = lazy(() => import('@/pages/technician/VerificationPage'));
const TechnicianProfilePage = lazy(() => import('@/pages/technician/TechnicianProfilePage'));
const EarningsPage = lazy(() => import('@/pages/technician/EarningsPage'));
const TechnicianComplaintsPage = lazy(() => import('@/pages/technician/TechnicianComplaintsPage'));
const ReviewsPage = lazy(() => import('@/pages/technician/ReviewsPage'));
const CommunityPage = lazy(() => import('@/pages/technician/CommunityPage'));
const CommunityPostPage = lazy(() => import('@/pages/technician/CommunityPage').then((m) => ({ default: m.CommunityPostPage })));
// Admin
const AdminDashboardPage = lazy(() => import('@/pages/admin/AdminDashboardPage'));
const AdminTechniciansPage = lazy(() => import('@/pages/admin/AdminTechniciansPage'));
const AdminTechnicianDetailPage = lazy(() => import('@/pages/admin/AdminTechnicianDetailPage'));
const AdminCustomersPage = lazy(() => import('@/pages/admin/AdminCustomersPage'));
const AdminBookingsPage = lazy(() => import('@/pages/admin/AdminBookingsPage'));
const AdminPaymentsPage = lazy(() => import('@/pages/admin/AdminPaymentsPage'));
const AdminPayoutsPage = lazy(() => import('@/pages/admin/AdminPayoutsPage'));
const AdminSettlementsPage = lazy(() => import('@/pages/admin/AdminSettlementsPage'));
const AdminComplaintsPage = lazy(() => import('@/pages/admin/AdminComplaintsPage'));
const AdminComplaintDetailPage = lazy(() => import('@/pages/admin/AdminComplaintsPage').then((m) => ({ default: m.AdminComplaintDetailPage })));
const AdminCatalogPage = lazy(() => import('@/pages/admin/AdminCatalogPage'));
const AdminCommunityPage = lazy(() => import('@/pages/admin/AdminCommunityPage'));
const AdminCommunityPostPage = lazy(() => import('@/pages/admin/AdminCommunityPage').then((m) => ({ default: m.AdminCommunityPostPage })));
const AdminAuditLogsPage = lazy(() => import('@/pages/admin/AdminAuditLogsPage'));
const AdminSettingsPage = lazy(() => import('@/pages/admin/AdminSettingsPage'));

function Lazy({ children }: { children: ReactNode }) {
  return <Suspense fallback={<LoadingScreen />}>{children}</Suspense>;
}

function SuspenseOutlet() {
  return (
    <Lazy>
      <Outlet />
    </Lazy>
  );
}

/**
 * Three independent portal trees, each behind its own layout and role guard:
 *   /customer/*   → RequireRole("Customer")   + CustomerLayout
 *   /technician/* → RequireRole("Technician") + TechnicianLayout
 *   /admin/*      → RequireRole("Admin")      + AdminLayout
 */
export const router = createBrowserRouter([
  {
    element: <SuspenseOutlet />,
    children: [
      {
        element: <PublicLayout />,
        children: [
          { path: '/', element: <LandingPage /> },
          {
            element: <RedirectIfAuthenticated />,
            children: [
              { path: '/login', element: <LoginPage /> },
              { path: '/register', element: <RegisterCustomerPage /> },
              { path: '/register/technician', element: <RegisterTechnicianPage /> },
              { path: '/forgot-password', element: <ForgotPasswordPage /> },
              { path: '/reset-password', element: <ResetPasswordPage /> },
            ],
          },
        ],
      },
      {
        path: '/customer',
        element: <RequireRole role="Customer" />,
        children: [
          {
            element: <CustomerLayout />,
            children: [
              { index: true, element: <CustomerDashboardPage /> },
              { path: 'requests/new', element: <NewRequestPage /> },
              { path: 'requests', element: <RequestsListPage /> },
              { path: 'requests/:id', element: <RequestDetailPage /> },
              { path: 'bookings', element: <BookingsListPage role="Customer" /> },
              { path: 'bookings/:id', element: <BookingDetailPage /> },
              { path: 'complaints', element: <ComplaintsPage /> },
              { path: 'complaints/:id', element: <ComplaintsPage /> },
              { path: 'favorites', element: <FavoritesPage /> },
              { path: 'support', element: <SupportPage /> },
              { path: 'profile', element: <CustomerProfilePage /> },
            ],
          },
        ],
      },
      {
        path: '/technician',
        element: <RequireRole role="Technician" />,
        children: [
          {
            element: <TechnicianLayout />,
            children: [
              { index: true, element: <TechnicianDashboardPage /> },
              { path: 'bookings', element: <BookingsListPage role="Technician" /> },
              { path: 'bookings/:id', element: <BookingDetailPage /> },
              { path: 'verification', element: <VerificationPage /> },
              { path: 'earnings', element: <EarningsPage /> },
              { path: 'complaints', element: <TechnicianComplaintsPage /> },
              { path: 'complaints/:id', element: <TechnicianComplaintsPage /> },
              { path: 'reviews', element: <ReviewsPage /> },
              { path: 'community', element: <CommunityPage /> },
              { path: 'community/:id', element: <CommunityPostPage /> },
              { path: 'profile', element: <TechnicianProfilePage /> },
            ],
          },
        ],
      },
      {
        path: '/admin',
        element: <RequireRole role="Admin" />,
        children: [
          {
            element: <AdminLayout />,
            children: [
              { index: true, element: <AdminDashboardPage /> },
              { path: 'technicians', element: <AdminTechniciansPage /> },
              { path: 'technicians/:id', element: <AdminTechnicianDetailPage /> },
              { path: 'customers', element: <AdminCustomersPage /> },
              { path: 'bookings', element: <AdminBookingsPage /> },
              { path: 'bookings/:id', element: <BookingDetailPage /> },
              { path: 'payments', element: <AdminPaymentsPage /> },
              { path: 'payouts', element: <AdminPayoutsPage /> },
              { path: 'settlements', element: <AdminSettlementsPage /> },
              { path: 'complaints', element: <AdminComplaintsPage /> },
              { path: 'complaints/:id', element: <AdminComplaintDetailPage /> },
              { path: 'catalog', element: <AdminCatalogPage /> },
              { path: 'community', element: <AdminCommunityPage /> },
              { path: 'community/:id', element: <AdminCommunityPostPage /> },
              { path: 'audit-logs', element: <AdminAuditLogsPage /> },
              { path: 'settings', element: <AdminSettingsPage /> },
            ],
          },
        ],
      },
      { path: '/home', element: <Navigate to="/" replace /> },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
]);

export function AppRouter() {
  return <RouterProvider router={router} />;
}
