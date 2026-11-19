import { PERMISSIONS } from '@/features/auth';
import { NOTIFICATIONS_ENABLED } from '@/shared/config/features';
import type { IconName } from '@/shared/ui';

/** Khóa badge số đếm trên menu — giá trị lấy từ useNavBadges. */
export type BadgeKey = 'drafts' | 'support' | 'notifications';

export interface NavLinkItem {
  to: string;
  label: string;
  badge?: BadgeKey;
  /** Quyền cần có — không có thì ẩn khỏi menu (tài khoản con của nhân viên). */
  permission?: string;
}

export type NavEntry =
  | ({ kind: 'link'; icon: IconName } & NavLinkItem)
  | {
      kind: 'group';
      id: string;
      label: string;
      /** Tên ngắn dưới icon khi sidebar thu gọn (1 dòng, ~10 ký tự). */
      short: string;
      icon: IconName;
      children: NavLinkItem[];
    };

/**
 * Menu sidebar. Thêm trang mới: thêm route trong app/routes.tsx rồi thêm 1 dòng ở đây.
 */
export const NAV: ReadonlyArray<NavEntry> = [
  {
    kind: 'group',
    id: 'create',
    label: 'Tạo đơn',
    short: 'Tạo đơn',
    icon: 'filePlus',
    children: [
      { to: '/orders/new', label: 'Tạo đơn mới', permission: PERMISSIONS.shipmentsCreate },
      { to: '/orders/import', label: 'Tạo đơn từ Excel', permission: PERMISSIONS.shipmentsCreate }
    ]
  },
  {
    kind: 'group',
    id: 'orders',
    label: 'Quản lý đơn hàng',
    short: 'Đơn hàng',
    icon: 'box',
    children: [
      { to: '/drafts', label: 'Đơn nháp & chưa in', badge: 'drafts', permission: PERMISSIONS.shipmentsView },
      { to: '/orders', label: 'Đơn hàng của tôi', permission: PERMISSIONS.shipmentsView },
      { to: '/orders/managed', label: 'Tất cả đơn hàng', permission: PERMISSIONS.managedOrders },
      // 1 mục cho cả khách và nhân viên Việt An (nhân viên: đơn đã xóa của mọi khách phụ trách) — 12/11/2026.
      // Không gắn quyền: khách (shipments.view) và nhân viên Việt An (vietan.orders) đều vào được, API backend kiểm tra quyền.
      { to: '/orders/deleted', label: 'Đơn đã xóa' }
    ]
  },
  // Tạm ẩn nhóm "Dịch vụ & Bán hàng" khỏi menu (route /pricing, /ecommerce vẫn giữ) — bỏ comment để hiện lại.
  // {
  //   kind: 'group',
  //   id: 'sales',
  //   label: 'Dịch vụ & Bán hàng',
  //   short: 'Bán hàng',
  //   icon: 'bag',
  //   children: [
  //     { to: '/pricing', label: 'Giá & gợi ý dịch vụ' },
  //     { to: '/ecommerce', label: 'E-commerce', permission: PERMISSIONS.ecommerceView },
  //     { to: '/ecommerce/orders', label: 'Đơn hàng E-com', permission: PERMISSIONS.ecommerceView }
  //   ]
  // },
  {
    kind: 'group',
    id: 'support',
    label: 'Hỗ trợ',
    short: 'Hỗ trợ',
    icon: 'help',
    children: [
      { to: '/troubles', label: 'Hỗ trợ & góp ý', badge: 'support' },
      // Thông báo tạm ẩn (12/11/2026, NOTIFICATIONS_ENABLED trong shared/config/features.ts).
      ...(NOTIFICATIONS_ENABLED ? [{ to: '/notifications', label: 'Thông báo', badge: 'notifications' as const }] : [])
    ]
  },
  {
    kind: 'group',
    id: 'account',
    label: 'Tài khoản',
    short: 'Tài khoản',
    icon: 'user',
    children: [
      { to: '/account/mytracking', label: 'MyTracking cá nhân', permission: PERMISSIONS.myTracking },
      { to: '/account/staff', label: 'Tài khoản nhân viên', permission: PERMISSIONS.manageStaff }
    ]
  }
];
