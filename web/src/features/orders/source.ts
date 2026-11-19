import { createContext, useContext } from 'react';

/**
 * Nguồn đơn của trang danh sách: `mine` = "Đơn hàng của tôi" (đơn của khách đang đăng nhập / đang chọn);
 * `managed` = nhân viên Việt An xem đơn mọi khách mình phụ trách (GET /vietan/orders…).
 * Cùng giao diện; trang `managed` chỉ xem / in / xuất — tạo, copy đơn vẫn chọn khách như cũ.
 */
export type OrdersSource = 'mine' | 'managed';

export const OrdersSourceContext = createContext<OrdersSource>('mine');

export const useOrdersSource = () => useContext(OrdersSourceContext);

/** Gốc API theo nguồn. Hàm thuần — có test. */
export const ordersApiBase = (source: OrdersSource) => (source === 'managed' ? '/vietan/orders' : '/orders');

/**
 * Mục "Đơn đã xóa" (12/11/2026, MaVanDon.Status = 2): cùng trang danh sách, bọc trong OrdersDeletedContext = true —
 * gọi {gốc}/deleted…, không in / xuất, nút cuối dòng: xem · copy · khôi phục (nhân viên Việt An) / hỗ trợ (khách).
 */
export const OrdersDeletedContext = createContext(false);

export const useOrdersDeleted = () => useContext(OrdersDeletedContext);

/** Danh sách: /orders | /orders/deleted | /vietan/orders | /vietan/orders/deleted. Hàm thuần — có test. */
export const ordersListPath = (source: OrdersSource, deleted: boolean) => `${ordersApiBase(source)}${deleted ? '/deleted' : ''}`;

/** Chi tiết 1 đơn: {gốc}/{bill} hoặc {gốc}/deleted/{bill}. Hàm thuần — có test. */
export const orderDetailPath = (source: OrdersSource, deleted: boolean, bill: string) =>
  `${ordersListPath(source, deleted)}/${encodeURIComponent(bill)}`;
