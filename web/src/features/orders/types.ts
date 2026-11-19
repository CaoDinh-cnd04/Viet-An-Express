import type { CargoType } from '@/shared/config/domain';
import type { OrderStatus } from '@/shared/model/shipment';

export interface OrderPod {
  date: string;
  time: string;
  signer: string;
}

export interface Order {
  id: string;
  seq: number;
  bill: string;
  ref: string;
  /** Mã tracking của hãng / last-mile. */
  connect?: string;
  cnee: string;
  ct: string;
  route: string;
  branch: string;
  /** 'dd/mm/yyyy hh:mm' */
  created: string;
  /** 'dd/mm/yyyy' — rỗng nếu chưa gửi. */
  sent?: string;
  type: CargoType;
  st: OrderStatus;
  /** VD '7 kiện · 164.5 kg' */
  pcs: string;
  /** Cân tính cước tổng đã ghi vào đơn, bao gồm làm tròn tổng lô. */
  chargeableWeight?: number | null;
  content: string;
  pod?: OrderPod | null;
  /** Ngày giao dự kiến do hệ thống cũ ghi (POD_Est), 'dd/mm/yyyy'. */
  podEstimate?: string | null;
  photos: number;
  /** Vùng sâu vùng xa ghi lúc cấp bill, vd "Fedex (Tier B)"; null khi không thuộc vùng. */
  remoteArea?: string | null;
  /** Người nhận đầy đủ (người liên hệ, SĐT, địa chỉ) — bảng xổ chi tiết. Backend cũ có thể chưa trả. */
  receiver?: OrderReceiver | null;
  /** Nhân viên Việt An tạo giúp khách (MaVanDon.CreateUser > 0). */
  createdByVietAn?: boolean;
  /** Khách của đơn — chỉ có ở trang "Đơn các khách hàng" của nhân viên Việt An (GET /vietan/orders). */
  customer?: OrderCustomer | null;
  /** Thông tin xóa — chỉ có ở mục "Đơn đã xóa" (GET /orders/deleted, 12/11/2026). */
  deleted?: OrderDeleted | null;
}

/** Lần xóa đơn: `at` 'dd/MM/yyyy HH:mm' (hoặc chỉ ngày), `by` tên đăng nhập nhân viên Việt An, `reason` lý do. */
export interface OrderDeleted {
  at: string;
  by?: string | null;
  reason?: string | null;
}

/** Khách của đơn: `id` = TCustomer.CustomerID, `code` = mã khách, `name` = tên công ty. */
export interface OrderCustomer {
  id: string;
  code: string;
  name: string;
  /** Tên đăng nhập tài khoản đã tạo đơn (nhân viên Việt An / tài khoản con / tài khoản chính) — chỉ có ở trang Đơn các khách hàng. */
  createdBy?: string | null;
  /** Tên người gửi ghi trên vận đơn (MaVanDon.SenderName) — cột "Người gửi" ở trang Đơn các khách hàng. */
  senderName?: string | null;
}

/** `kh` = khách của đơn — chỉ trang "Đơn các khách hàng" của nhân viên Việt An. */
export type OrderSearchField = 'all' | 'cnee' | 'bill' | 'ref' | 'ct' | 'svc' | 'kh';
export type SortDir = 'asc' | 'desc';
export type OrderSortField = 'seq' | 'ref' | 'bill' | 'cnee' | 'ct' | 'sent' | 'pod' | 'created';

/** Phạm vi in / xuất: trang đang xem (đúng số dòng / trang) hoặc toàn bộ đơn khớp bộ lọc. */
export type ExportScope = 'page' | 'all';

export interface OrderFilters {
  q: string;
  searchField: OrderSearchField;
  /** "all" hoặc nhiều trạng thái cách nhau dấu phẩy, vd "wait,fly" — xem lib/multi-filter.ts. */
  status: string;
  type: CargoType | '';
  fromDate: string;
  toDate: string;
  weightFrom: string;
  weightTo: string;
  page: number;
  pageSize: number;
  sortBy: OrderSortField;
  sortDir: SortDir;
}

export interface OrderListResponse {
  items: Order[];
  total: number;
  page: number;
  pageSize: number;
  totalPages: number;
  summary: {
    statusCounts: Record<OrderStatus | 'all', number>;
    totalPieces: number;
    totalWeight: number;
  };
}

/** Thao tác trên 1 dòng đơn — trang Đơn hàng cung cấp, bảng & menu chỉ gọi. */
export interface OrderActions {
  onOpen: (order: Order) => void;
  /** Báo sự cố / hỗ trợ (mục đã xóa: nút "Hỗ trợ" của khách). */
  onReportIssue: (order: Order) => void;
  /** Đơn chưa đi: nhân viên Việt An xóa (hỏi lý do); khách gửi yêu cầu xóa đơn cho CS. */
  onDelete: (order: Order) => void;
  /** Mục đã xóa: nhân viên Việt An khôi phục. */
  onRestore: (order: Order) => void;
}

/** Người gửi đầy đủ — GET /orders/:bill. */
export interface OrderShipper {
  company: string;
  contact: string;
  tel: string;
  address: string;
  taxId: string;
  email: string;
}

/** Người nhận đầy đủ — GET /orders/:bill. */
export interface OrderReceiver {
  countryCode?: string;
  iossNo?: string;
  eoriNo?: string;
  company: string;
  contact: string;
  tel: string;
  country: string;
  city: string;
  postal: string;
  state: string;
  addr1: string;
  addr2: string;
  addr3: string;
  taxId: string;
  email: string;
}

/** 1 dòng kiện; `weightKg` là cân 1 kiện. */
export interface OrderPackage {
  qty: number;
  packType: string;
  length: number;
  width: number;
  height: number;
  weightKg: number;
  /** Tổng cân quy đổi/tính cước của cả dòng đã lưu; không tính lại từ kích thước làm tròn. */
  volumetricWeight?: number | null;
  chargeableWeight?: number | null;
}

export interface OrderInvoiceItem {
  descEn: string;
  descVi: string;
  qty: number;
  unit: string;
  price: number;
  amount: number;
  hs: string;
  origin: string;
  /** Kiện số mấy khi đơn khai invoice riêng từng kiện (Chuyên tuyến Úc / EU / Canada); null = invoice chung. */
  package?: number | null;
}

export interface OrderInvoice {
  currency: string;
  exportType: string;
  shippingFee?: number | null;
  goodsValue?: number | null;
  items: OrderInvoiceItem[];
}

/** Chi tiết 1 đơn — GET /orders/:bill (danh sách không kèm các phần này). */
export interface OrderDetail extends Order {
  shipper?: OrderShipper | null;
  receiver?: OrderReceiver | null;
  packages?: OrderPackage[] | null;
  invoice?: OrderInvoice | null;
}
