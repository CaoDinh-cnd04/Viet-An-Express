import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { http } from '@/shared/api/http';
import { parseTags, serializeTags } from './lib/multi-filter';
import type { OrderEvent } from '@/shared/model/shipment';
import { orderDetailPath, ordersApiBase, ordersListPath, useOrdersDeleted, useOrdersSource, type OrdersSource } from './source';
import type { ExportScope, OrderDetail, OrderFilters, OrderListResponse } from './types';

export const orderKeys = {
  all: ['orders'] as const,
  list: (filters: OrderFilters, source: OrdersSource = 'mine', deleted = false) => [...orderKeys.all, 'list', source, deleted, filters] as const,
  detail: (ref: string, source: OrdersSource = 'mine', deleted = false) => [...orderKeys.all, 'detail', source, deleted, ref] as const
};

const orderPath = (source: OrdersSource, bill: string, rest = '') => `${ordersApiBase(source)}/${encodeURIComponent(bill)}${rest}`;

/** `deleted` = mục "Đơn đã xóa" (backend bỏ qua lọc trạng thái / cân). */
export function fetchOrders(f: OrderFilters, source: OrdersSource = 'mine', deleted = false): Promise<OrderListResponse> {
  return http.get<OrderListResponse>(ordersListPath(source, deleted), {
    q: serializeTags(parseTags(f.q, f.searchField)),
    searchField: f.searchField,
    status: f.status,
    type: f.type,
    fromDate: f.fromDate,
    toDate: f.toDate,
    weightFrom: f.weightFrom,
    weightTo: f.weightTo,
    page: f.page,
    pageSize: f.pageSize,
    sortBy: f.sortBy,
    sortDir: f.sortDir
  });
}

/** Danh sách đơn theo bộ lọc; giữ dữ liệu trang trước khi đang tải trang mới để bảng không nhấp nháy. */
export function useOrders(filters: OrderFilters) {
  const source = useOrdersSource();
  const deleted = useOrdersDeleted();
  return useQuery({
    queryKey: orderKeys.list(filters, source, deleted),
    queryFn: () => fetchOrders(filters, source, deleted),
    placeholderData: keepPreviousData
  });
}

export function useOrder(ref: string | null) {
  const source = useOrdersSource();
  const deleted = useOrdersDeleted();
  return useQuery({
    queryKey: orderKeys.detail(ref ?? '', source, deleted),
    queryFn: () => http.get<{ data: OrderDetail }>(orderDetailPath(source, deleted, ref ?? '')).then(r => r.data),
    enabled: !!ref
  });
}

/** Hành trình đơn. Endpoint mới — xem API_CONTRACT.md. */
export function useOrderEvents(bill: string | null) {
  const source = useOrdersSource();
  // Đơn đã xóa là đơn chưa đi — không có hành trình.
  const deleted = useOrdersDeleted();
  return useQuery({
    queryKey: [...orderKeys.detail(bill ?? '', source), 'events'],
    queryFn: () => http.get<{ data: OrderEvent[] }>(orderPath(source, bill ?? '', '/events')).then(r => r.data),
    enabled: !!bill && !deleted,
    retry: false
  });
}

/**
 * Trang HTML in chứng từ (bill A4, invoice, CVCK, nhãn A6) cho 1 hoặc nhiều đơn — GET /orders/print.
 * `duty` (DDU / DDP): chỉ có khi in ngay lúc tạo đơn — in lên invoice, không lưu.
 */
export function fetchPrintHtml(bills: readonly string[], doc: string, duty?: string, source: OrdersSource = 'mine'): Promise<string> {
  return http.getText(`${ordersApiBase(source)}/print`, { bills: bills.join(','), doc, ...(duty ? { duty } : {}) });
}

/** File Excel bảng kê gửi hàng theo bộ lọc hiện tại — GET /orders/export. `page`: chỉ trang đang xem; `all`: toàn bộ. */
export function fetchOrdersExport(f: OrderFilters, scope: ExportScope, source: OrdersSource = 'mine') {
  return http.getFile(`${ordersApiBase(source)}/export`, {
    ...(scope === 'page' && { page: f.page, pageSize: f.pageSize }),
    q: serializeTags(parseTags(f.q, f.searchField)),
    searchField: f.searchField,
    status: f.status,
    type: f.type,
    fromDate: f.fromDate,
    toDate: f.toDate,
    weightFrom: f.weightFrom,
    weightTo: f.weightTo,
    sortBy: f.sortBy,
    sortDir: f.sortDir
  });
}
