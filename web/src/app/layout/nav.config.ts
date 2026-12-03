import { PERMISSIONS } from '@/features/auth';
import { NOTIFICATIONS_ENABLED } from '@/shared/config/features';
import type { IconName } from '@/shared/ui';

/** Khóa badge số đếm trên menu — giá trị lấy từ useNavBadges. */
export type BadgeKey = 'drafts' | 'support' | 'notifications';

export interface NavLinkItem {
  to: string;
  label: string;
  /** Icon của mục (menu phẳng kiểu 5, 02/12/2026 — tools/mau-sidebar.html). */
  icon?: IconName;
  /** Tên ngắn dưới icon khi menu thu gọn; trống = tên đầy đủ. */
  short?: string;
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
      { to: '/orders/new', label: 'Tạo đơn mới', icon: 'filePlus', short: 'Tạo đơn', permission: PERMISSIONS.shipmentsCreate },
      { to: '/orders/import', label: 'Tạo đơn từ Excel', icon: 'upload', short: 'Excel', permission: PERMISSIONS.shipmentsCreate }
    ]
  },
  {
    kind: 'group',
    id: 'orders',
    label: 'Quản lý đơn hàng',
    short: 'Đơn hàng',
    icon: 'box',
    children: [
      // "Đơn nháp & chưa in" bỏ khỏi menu (02/12/2026, thử): đã có bảng nháp dưới form Tạo đơn (link "Xem tất cả"); trang /drafts vẫn giữ.
      { to: '/orders', label: 'Đơn hàng của tôi', icon: 'box', short: 'Đơn hàng', permission: PERMISSIONS.shipmentsView },
      { to: '/orders/managed', label: 'Tất cả đơn hàng', icon: 'inbox', short: 'Tất cả', permission: PERMISSIONS.managedOrders },
      // 1 mục cho cả khách và nhân viên Việt An (nhân viên: đơn đã xóa của mọi khách phụ trách) — 12/11/2026.
      // Không gắn quyền: khách (shipments.view) và nhân viên Việt An (vietan.orders) đều vào được, API backend kiểm tra quyền.
      { to: '/orders/deleted', label: 'Đơn đã xóa', icon: 'trash', short: 'Đã xóa' }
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
      { to: '/troubles', label: 'Hỗ trợ & góp ý', icon: 'headset', short: 'Hỗ trợ', badge: 'support' },
      // Thông báo tạm ẩn (12/11/2026, NOTIFICATIONS_ENABLED trong shared/config/features.ts).
      ...(NOTIFICATIONS_ENABLED ? [{ to: '/notifications', label: 'Thông báo', icon: 'bell' as const, short: 'Thông báo', badge: 'notifications' as const }] : [])
    ]
  },
  {
    kind: 'group',
    id: 'account',
    label: 'Tài khoản',
    short: 'Tài khoản',
    icon: 'user',
    children: [
      { to: '/account/mytracking', label: 'MyTracking cá nhân', icon: 'globe', short: 'MyTracking', permission: PERMISSIONS.myTracking },
      { to: '/account/staff', label: 'Tài khoản nhân viên', icon: 'user', short: 'Nhân viên', permission: PERMISSIONS.manageStaff }
    ]
  }
];
