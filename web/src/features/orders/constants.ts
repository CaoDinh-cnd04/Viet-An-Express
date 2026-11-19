import type { Tone } from '@/shared/ui';
import type { OrderStatus } from '@/shared/model/shipment';
import type { OrderFilters, OrderSearchField } from './types';

export const ORDER_STATUS: Record<OrderStatus, { label: string; tone: Tone }> = {
  wait: { label: 'Chưa đi', tone: 'neutral' },
  fly: { label: 'Đã đi', tone: 'info' },
  nd: { label: 'Chưa phát', tone: 'warning' },
  ok: { label: 'Đã phát', tone: 'brand' }
};

/** `managedOnly`: chỉ hiện ở trang "Đơn các khách hàng" (nhân viên Việt An xem đơn nhiều khách). */
export const SEARCH_FIELDS: ReadonlyArray<{ value: OrderSearchField; label: string; managedOnly?: boolean }> = [
  { value: 'all', label: 'Tất cả' },
  { value: 'kh', label: 'Tên khách hàng', managedOnly: true },
  { value: 'cnee', label: 'Tên người nhận' },
  { value: 'bill', label: 'VA Bill' },
  { value: 'ref', label: 'Số tham chiếu' },
  { value: 'ct', label: 'Nước đến' },
  { value: 'svc', label: 'Dịch vụ' }
];

export const PAGE_SIZES = [20, 50, 100] as const;

export const DEFAULT_FILTERS: OrderFilters = {
  q: '',
  searchField: 'all',
  status: 'all',
  type: '',
  fromDate: '',
  toDate: '',
  weightFrom: '',
  weightTo: '',
  page: 1,
  pageSize: 20,
  sortBy: 'seq',
  sortDir: 'desc'
};

/** Số ngày vận chuyển tham khảo theo hãng — dùng ước tính POD khi backend chưa trả về. */
export const TRANSIT_DAYS: ReadonlyArray<[prefix: string, days: number]> = [
  ['DHL', 3],
  ['Fedex', 3],
  ['UPS', 4],
  ['Aramex', 4],
  ['Chuyên tuyến', 5],
  ['Ecom', 7],
  ['SEA', 25]
];
export const DEFAULT_TRANSIT_DAYS = 5;

export const PRINT_DOCUMENTS = [
  { key: 'bill-a4', label: 'In vận đơn (Bill A4)' },
  { key: 'invoice', label: 'In hóa đơn (Invoice)' },
  { key: 'cvck', label: 'Công văn cam kết (CVCK)' },
  { key: 'label-a6', label: 'In nhãn (A6)' }
] as const;

/**
 * Bill A4 bỏ liên 1 (liên người gửi + điều khoản): chỉ in liên 2-3 + shipping mark — ô con của "In vận đơn" ở In hàng loạt (11/11/2026).
 * Backend: PrintDocs.BillA4NoShipperCopy.
 */
export const BILL_A4_NO_SHIPPER_COPY = 'bill-a4-23';

/** Bill A4 chỉ liên 2-3: bỏ liên 1 và shipping mark — ô con "Chỉ liên 2-3" (12/11/2026). Backend: PrintDocs.BillA4SlipsOnly. */
export const BILL_A4_SLIPS_ONLY = 'bill-a4-23-only';

/** Kiểu in Bill A4 ở In hàng loạt: đủ 3 liên + mark (ô chính) · bỏ liên 1 · chỉ liên 2-3. */
export type BillA4Variant = 'full' | 'no-shipper' | 'slips-only';

/** Mã chứng từ gửi backend theo kiểu Bill A4 đã chọn. */
export function billA4Doc(variant: BillA4Variant) {
  return variant === 'no-shipper' ? BILL_A4_NO_SHIPPER_COPY : variant === 'slips-only' ? BILL_A4_SLIPS_ONLY : 'bill-a4';
}

/** Lý do xóa đơn tối đa (khớp backend DeletedOrderErrors.ReasonMax). */
export const DELETE_REASON_MAX = 500;
