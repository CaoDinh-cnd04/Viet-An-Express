import { lazy, Suspense, type ComponentType, type LazyExoticComponent } from 'react';
import { NOTIFICATIONS_ENABLED } from '@/shared/config/features';
import { createBrowserRouter, Navigate, useLocation, useParams, type RouteObject } from 'react-router-dom';
import { CHOOSE_CUSTOMER_PATH, isVietAnAgent, MANAGED_ORDERS_PATH, PERMISSIONS, RequireAuth, RequirePermission, useCan, useSession } from '@/features/auth';
import LandingPage from '@/features/landing/pages/LandingPage';
import TrackingPage from '@/features/landing/pages/TrackingPage';
import { isMyTrackingHost } from '@/features/mytracking';
import { AppShell } from './layout/AppShell';
import { NotFoundPage } from './pages/NotFoundPage';

/** Dữ liệu gắn với route — Topbar đọc `title` để hiện breadcrumb. */
export interface RouteHandle {
  title: string;
}

/** Chuyển sang đường dẫn chuẩn, giữ nguyên query (vd ?draft=…) — cho đường dẫn cũ / gõ tay quen thuộc. */
function RedirectKeepQuery({ to }: { to: string }) {
  const { search, hash } = useLocation();
  return <Navigate to={`${to}${search}${hash}`} replace />;
}

// Mỗi trang tách chunk riêng, chỉ tải khi mở.
const CreateOrderPage = lazy(() => import('@/features/create-order/pages/CreateOrderPage'));
const PublicMyTrackingPage = lazy(() => import('@/features/mytracking/pages/PublicMyTrackingPage'));
// Điều khoản dịch vụ công khai (13/11/2026), không cần đăng nhập.
const TermsPage = lazy(() => import('@/features/landing/pages/TermsPage'));
const PrivacyPage = lazy(() => import('@/features/landing/pages/PrivacyPage'));

/**
 * /tracking/{x}: trên tên miền MyTracking (mytracking.top; chạy dev = chính localhost) x là mã khách → trang của khách,
 * không phải mã khách nào thì coi x là số bill → tra cứu công khai (link VA Track); tên miền khác → tra cứu công khai.
 */
function TrackingEntry() {
  const { bills } = useParams();
  return bills && isMyTrackingHost(window.location.hostname)
    ? <Suspense fallback={null}><PublicMyTrackingPage customerCode={bills} fallback={<TrackingPage />} /></Suspense>
    : <TrackingPage />;
}
const AdminPage = lazy(() => import('@/features/admin/pages/AdminPage'));
const PrintPage = lazy(() => import('@/features/orders/pages/PrintPage'));
const pages = {
  myTracking: lazy(() => import('@/features/mytracking/pages/MyTrackingPage')),
  staff: lazy(() => import('@/features/staff/pages/StaffPage')),
  orderImport: lazy(() => import('@/features/order-import/pages/OrderImportPage')),
  orders: lazy(() => import('@/features/orders/pages/OrdersPage')),
  managedOrders: lazy(() => import('@/features/orders/pages/ManagedOrdersPage')),
  deletedOrders: lazy(() => import('@/features/orders/pages/DeletedOrdersPage')),
  pod: lazy(() => import('@/features/pod/pages/PodPage')),
  drafts: lazy(() => import('@/features/drafts/pages/DraftsPage')),
  pricing: lazy(() => import('@/features/pricing/pages/PricingPage')),
  ecommerce: lazy(() => import('@/features/ecommerce/pages/EcommercePage')),
  ecomOrders: lazy(() => import('@/features/ecommerce/pages/EcomOrdersPage')),
  support: lazy(() => import('@/features/support/pages/SupportPage')),
  managedSupport: lazy(() => import('@/features/admin/pages/ManagedSupportPage')),
  chooseCustomer: lazy(() => import('@/features/auth/pages/ChooseCustomerPage')),
  notifications: lazy(() => import('@/features/notifications/pages/NotificationsPage')),
  apiTracking: lazy(() => import('@/features/account/pages/ApiTrackingPage')),
  password: lazy(() => import('@/features/account/pages/ChangePasswordPage'))
} satisfies Record<string, LazyExoticComponent<ComponentType>>;

/**
 * Khai báo 1 trang: đường dẫn + tiêu đề breadcrumb (+ quyền cần có, giống nav.config.ts).
 * Thêm trang mới: thêm 1 dòng ở đây và 1 dòng ở nav.config.ts.
 */
const page = (path: string, title: string, Page: ComponentType, permission?: string): RouteObject => ({
  path,
  element: permission ? <RequirePermission permission={permission}><Page /></RequirePermission> : <Page />,
  handle: { title } satisfies RouteHandle
});

/** Hỗ trợ & góp ý: nhân viên Việt An thấy trang quản lý yêu cầu của khách mình phụ trách, khách thấy trang gửi yêu cầu. */
function SupportEntry() {
  const session = useSession();
  const user = session.data?.status === 'authenticated' ? session.data.user : undefined;
  // Nhân viên đã chọn khách → mặc định chỉ yêu cầu của khách đó; chưa chọn → mọi khách trong phạm vi.
  return isVietAnAgent(user) ? <pages.managedSupport customerCode={user?.customerCode || undefined} companyName={user?.companyName} /> : <pages.support />;
}

function HomeRedirect() {
  const allowed = useCan();
  return <Navigate to={allowed(PERMISSIONS.shipmentsCreate) ? '/orders/new' : '/orders'} replace />;
}

const create = () => (
  <RequirePermission permission={PERMISSIONS.shipmentsCreate}><CreateOrderPage /></RequirePermission>
);

const routes: RouteObject[] = [
  // Trang ngoài (không cần đăng nhập) — tải ngay, không lazy.
  { path: '/', element: <LandingPage /> },
  { path: '/login', element: <LandingPage /> },
  // Đăng nhập nhân viên Việt An (link riêng, không có nút chuyển trên form khách).
  { path: '/noi_bo', element: <LandingPage /> },
  // Kết quả tra cứu công khai: /tracking/MA1,MA2 (?awb= chọn mã đang xem).
  { path: '/tracking/:bills?', element: <TrackingEntry /> },
  { path: '/dieu-khoan', element: <Suspense fallback={null}><TermsPage /></Suspense> },
  { path: '/terms', element: <Navigate to="/dieu-khoan" replace /> },
  { path: '/bao-ve-du-lieu-ca-nhan', element: <Suspense fallback={null}><PrivacyPage /></Suspense> },
  // Trang MyTracking của khách: /tracking/{mã khách}/{số bill}?ref={mã REF} (link gửi người nhận hàng, mọi tên miền).
  { path: '/tracking/:code/:bill', element: <Suspense fallback={null}><PublicMyTrackingPage /></Suspense> },
  // Trang quản trị Việt An: đăng nhập tài khoản quản trị riêng (không phải tài khoản khách).
  { path: '/admin', element: <Suspense fallback={null}><AdminPage /></Suspense> },
  // Tab in chứng từ (mở từ nút In, noopener): không có khung portal; API tự báo lỗi nếu hết phiên.
  { path: '/print/:job', element: <Suspense fallback={null}><PrintPage /></Suspense> },
  // Portal: phải đăng nhập, chưa có phiên thì chuyển về /login?next=...
  {
    element: (
      <RequireAuth>
        <AppShell />
      </RequireAuth>
    ),
    children: [
      // Không có trang chủ riêng: sau đăng nhập vào Tạo đơn (không có quyền tạo đơn thì Đơn hàng của tôi).
      { path: 'home', element: <HomeRedirect /> },
      // Tạo đơn chỉ còn dạng 1 trang (11/11/2026 bỏ "Từng bước"); /orders/new/quick cũ (link đã lưu, nháp) chuyển về /orders/new.
      { path: 'orders/new', element: create(), handle: { title: 'Tạo đơn hàng' } satisfies RouteHandle },
      { path: 'orders/new/quick', element: <RedirectKeepQuery to="/orders/new" /> },
      // Đường dẫn quen gõ tay — chuyển về form tạo đơn thay vì báo 404.
      { path: 'orders/create', element: <RedirectKeepQuery to="/orders/new" /> },
      { path: 'orders/create/quick', element: <RedirectKeepQuery to="/orders/new" /> },
      page('orders/import', 'Tạo đơn từ Excel', pages.orderImport, PERMISSIONS.shipmentsCreate),
      page('orders', 'Đơn hàng của tôi', pages.orders, PERMISSIONS.shipmentsView),
      page(MANAGED_ORDERS_PATH.slice(1), 'Tất cả đơn hàng', pages.managedOrders, PERMISSIONS.managedOrders),
      // Đơn đã xóa (12/11/2026, MaVanDon.Status = 2): khách — đơn của mình; nhân viên Việt An — đơn mọi khách phụ trách (1 trang).
      page('orders/deleted', 'Đơn đã xóa', pages.deletedOrders),
      page('pod', 'Cập nhật POD', pages.pod, PERMISSIONS.pod),
      page('drafts', 'Đơn nháp & chưa in', pages.drafts, PERMISSIONS.shipmentsView),
      page('pricing', 'Giá & gợi ý dịch vụ', pages.pricing),
      page('ecommerce', 'E-commerce', pages.ecommerce, PERMISSIONS.ecommerceView),
      page('ecommerce/orders', 'Đơn hàng E-com', pages.ecomOrders, PERMISSIONS.ecommerceView),
      page('troubles', 'Hỗ trợ & góp ý', SupportEntry),
      page(CHOOSE_CUSTOMER_PATH.slice(1), 'Chọn khách', pages.chooseCustomer, PERMISSIONS.actForCustomer),
      // Thông báo tạm ẩn (NOTIFICATIONS_ENABLED) — link cũ về trang chính.
      NOTIFICATIONS_ENABLED ? page('notifications', 'Thông báo', pages.notifications) : { path: 'notifications', element: <Navigate to="/home" replace /> },
      // Trang Trợ giúp & Góp ý cũ đã gộp vào Hỗ trợ & sự cố.
      { path: 'help', element: <RedirectKeepQuery to="/troubles" /> },
      { path: 'account/feedback', element: <RedirectKeepQuery to="/troubles" /> },
      page('account/api-tracking', 'API Tracking', pages.apiTracking),
      page('account/mytracking', 'MyTracking cá nhân', pages.myTracking, PERMISSIONS.myTracking),
      page('account/staff', 'Tài khoản nhân viên', pages.staff, PERMISSIONS.manageStaff),
      page('account/password', 'Đổi mật khẩu', pages.password),
      // Sửa thông tin người gửi nay gửi bằng yêu cầu hỗ trợ.
      { path: 'account/sender-info', element: <Navigate to="/troubles?new=sender-info" replace /> },
      { path: '*', element: <NotFoundPage />, handle: { title: 'Không tìm thấy trang' } satisfies RouteHandle }
    ]
  }
];

export const router = createBrowserRouter(routes);
