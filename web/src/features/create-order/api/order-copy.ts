import { useQuery } from '@tanstack/react-query';
import { http } from '@/shared/api/http';
import type { CreateOrderValues } from '@/features/order-form';

// Tạo đơn mới từ đơn đã gửi.

/**
 * Toàn bộ form của 1 đơn đã gửi để tạo đơn mới từ đơn đó (GET /orders/:bill/copy) — chỉ đọc.
 * `managed`: nhân viên Việt An copy từ trang "Tất cả đơn hàng" (GET /vietan/orders/:bill/copy — tìm trong mọi khách phụ trách,
 * vì copy sang khách mới thì đơn gốc không thuộc khách đang làm).
 */
export function useOrderCopy(bill: string | null, managed = false) {
  return useQuery({
    queryKey: ['order-copy', managed ? 'managed' : 'mine', bill ?? ''],
    queryFn: () =>
      http.get<{ data: Partial<CreateOrderValues> }>(`${managed ? '/vietan/orders' : '/orders'}/${encodeURIComponent(bill ?? '')}/copy`).then(r => r.data),
    enabled: !!bill,
    retry: false
  });
}
