import { PERMISSIONS, useCan } from '@/features/auth';
import { OrdersDeletedContext, OrdersSourceContext } from '../source';
import OrdersPage from './OrdersPage';

/**
 * Đơn đã xóa (12/11/2026, MaVanDon.Status = 2) — 1 trang cho mọi tài khoản: nhân viên Việt An thấy đơn đã xóa của mọi khách mình
 * phụ trách (kèm cột Người gửi / Người tạo, khôi phục được, kể cả khi đang làm thay 1 khách); khách thấy đơn của mình (xem, copy, hỗ trợ).
 */
export default function DeletedOrdersPage() {
  const staff = useCan()(PERMISSIONS.managedOrders);
  return (
    <OrdersSourceContext.Provider value={staff ? 'managed' : 'mine'}>
      <OrdersDeletedContext.Provider value>
        <OrdersPage />
      </OrdersDeletedContext.Provider>
    </OrdersSourceContext.Provider>
  );
}
