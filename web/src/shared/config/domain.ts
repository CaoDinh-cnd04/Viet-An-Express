/** Hằng số nghiệp vụ dùng chung giữa nhiều feature. */

import { CARRIER_EXCLUDED, HUB_COUNTRIES } from './hub-countries';

export const BRANCHES = ['TP.HCM', 'Hà Nội', 'Huế', 'Bảo Lộc', 'Cần Thơ'] as const;
export type Branch = (typeof BRANCHES)[number];

export type CargoType = 'DOC' | 'PACK';

/**
 * Tên miền portal (đặt lúc build bằng VITE_PORTAL_URL; mặc định chính trang đang chạy) — bỏ "/" cuối.
 * Tra cứu vận đơn (VA Track) dùng trang /tracking của portal, không còn trỏ về trang cũ vietanexpress.com.vn/TrackingResult.aspx.
 */
export const PORTAL_URL: string = (
  import.meta.env.VITE_PORTAL_URL ?? (typeof window !== 'undefined' ? window.location.origin : '')
).replace(/\/+$/, '');

/** Trang tra cứu công khai của portal; nhận cả dạng cũ ?id=MA (ô tra cứu nhúng trên web khách). */
export const TRACKING_URL = `${PORTAL_URL}/tracking`;

/** Link VA Track của 1 vận đơn: {portal}/tracking/{số bill}. Hàm thuần — có test. */
export const vaTrackingLink = (bill: string, base: string = PORTAL_URL) =>
  `${base}/tracking/${encodeURIComponent(bill.trim())}`;

/** Danh sách nước đến gợi ý (datalist). Backend sẽ trả danh mục đầy đủ qua GET /addresses/countries. */
export const COUNTRIES = [
  'Singapore', 'Malaysia', 'Thailand', 'Taiwan', 'China', 'Hong Kong', 'Japan', 'South Korea', 'Australia', 'New Zealand',
  'United States', 'Canada', 'Mexico', 'United Kingdom', 'Germany', 'France', 'Belgium', 'Netherlands', 'Italy', 'Spain',
  'United Arab Emirates', 'Saudi Arabia', 'India', 'Philippines', 'Indonesia', 'Cambodia', 'Laos', 'Bolivia'
] as const;

/**
 * Danh sách DỰ PHÒNG hãng → hub (chép từ hệ thống cũ) — chỉ dùng khi chưa đọc được danh mục thật
 * (GET /services/hubs đọc dbo.TGroupBaseCode / dbo.TBaseCode, 06/11/2026; vd laptop chưa có 2 bảng, mạng lỗi).
 */
const HUB_NAMES: Record<string, readonly string[]> = {
  Aramex: ['Dubai'],
  DHL: ['VN', 'SIN VIP', 'Singapore', 'UK', 'Dubai'],
  Fedex: ['SIN 1', 'SIN 2', 'SIN 3 (FICP)', 'Singapore', 'UK', 'VN'],
  UPS: ['Dubai', 'Singapore', 'UK', 'VN Saver', 'TaiWan', 'VN Expedited'],
  'Chuyên tuyến': [
    'Sin (Đông Lạnh)', 'Singapore', 'Singapore (Tiết Kiệm)', 'UK', 'AU_AuPost', 'AU_Toll (T.Phẩm/M.Phẩm)', 'AU_Toll Vip (Hàng thường)', 'Canada', 'Dubai',
    'Indonesia', 'Korea', 'Laos', 'Saudi', 'USA', 'USA - Sea', 'EU', 'Japan', 'Malaysia', 'China', 'India',
    'Russia', 'Taiwan', 'Hong Kong', 'Thailand - AIR', 'Thailand - Truck', 'Cambodia', 'Philippines', 'VA'
  ],
  'Ủy quyền Việt An': ['Tự chọn'],
  Ecommerce: ['SING POST', 'Việt An'],
  SEA: ['Australia', 'Dubai', 'Indonesia', 'Malaysia', 'Philippine', 'Singapore', 'USA']
};

/**
 * Danh mục hãng / dịch vụ → hub. Giá trị hub dạng "Hãng - Hub" (vd "DHL - Singapore"); backend ghi MaVanDon.Dich_Vu = "DHL|Singapore"
 * — tên phải trùng đúng chữ danh mục cũ (proc in bill / CMS khớp theo chuỗi). Thứ tự khóa = thứ tự hãng.
 */
export type ServiceCatalog = Readonly<Record<string, readonly string[]>>;

/** Danh mục dự phòng (xem HUB_NAMES). */
export const CARRIER_HUBS: ServiceCatalog = Object.fromEntries(
  Object.entries(HUB_NAMES).map(([carrier, hubs]) => [carrier, hubs.map(h => `${carrier} - ${h}`)])
);
export const CARRIERS = Object.keys(CARRIER_HUBS);

/** Dữ liệu GET /services/hubs → danh mục; rỗng (backend chưa đọc được bảng) → danh mục dự phòng. Hàm thuần — có test. */
export function toServiceCatalog(rows: ReadonlyArray<{ carrier: string; hubs: ReadonlyArray<{ name: string }> }> | undefined): ServiceCatalog {
  if (!rows?.length) return CARRIER_HUBS;
  return Object.fromEntries(rows.map(r => [r.carrier, r.hubs.map(h => `${r.carrier} - ${h.name}`)]));
}

/** "Chuyên tuyến - USA - Sea" → "USA - Sea" (tên hub hiển thị trong ô chọn). Hãng tên dài khớp trước. */
export function hubLabel(hub: string, catalog: ServiceCatalog = CARRIER_HUBS): string {
  const carrier = Object.keys(catalog).sort((a, b) => b.length - a.length).find(c => hub.startsWith(`${c} - `));
  return carrier ? hub.slice(carrier.length + 3) : hub;
}

/** "Singapore (Tiết Kiệm)" → "singapore": bỏ phần trong ngoặc, khoảng trắng thừa, không phân biệt hoa thường. */
const hubBaseName = (hub: string) => hub.replace(/\([^)]*\)/g, ' ').replace(/\s+/g, ' ').trim().toLowerCase();

/**
 * Nước đến của 1 hub theo bảng HUB_COUNTRIES. Hub mới CS thêm ở phần mềm cũ mà chưa khai (12/11/2026): bỏ phần trong ngoặc rồi lấy
 * theo hub cùng tên gốc của hãng đó — "Singapore (Tiết Kiệm)" → như "Singapore" (SG). Không khớp hub nào → '*' (đi mọi nước). Hàm thuần — có test.
 */
export function hubCountries(carrier: string, hub: string): readonly string[] | '*' {
  const exact = HUB_COUNTRIES[`${carrier}|${hub}`];
  if (exact) return exact;
  const base = hubBaseName(hub);
  if (!base) return '*';
  const prefix = `${carrier}|`;
  const match = Object.entries(HUB_COUNTRIES).find(([key]) => key.startsWith(prefix) && hubBaseName(key.slice(prefix.length)) === base);
  return match?.[1] ?? '*';
}

/**
 * Hub của hãng đi được tới nước đến (mã ISO-2) theo bảng CS điền (HUB_COUNTRIES, xem hubCountries) và danh sách nước hãng không / ngưng
 * phục vụ (CARRIER_EXCLUDED). Chưa biết mã nước → mọi hub của hãng; hub chưa khai, không khớp tên gốc → coi như đi mọi nước. Hàm thuần — có test.
 */
export function hubsFor(carrier: string, countryCode?: string, catalog: ServiceCatalog = CARRIER_HUBS): readonly string[] {
  const hubs = catalog[carrier] ?? [];
  const code = countryCode?.trim().toUpperCase();
  if (!code || code.length !== 2) return hubs;
  if (CARRIER_EXCLUDED[carrier]?.includes(code)) return [];
  return hubs.filter(hub => {
    const countries = hubCountries(carrier, hubLabel(hub, catalog));
    return countries === '*' || countries.includes(code);
  });
}

/** Hãng có ít nhất 1 hub đi được tới nước đến (ẩn hãng không phục vụ nước đó). Hàm thuần — có test. */
export const carriersFor = (countryCode?: string, catalog: ServiceCatalog = CARRIER_HUBS): string[] =>
  Object.keys(catalog).filter(c => hubsFor(c, countryCode, catalog).length > 0);

/** Lựa chọn cho ô Hub (lọc theo nước đến nếu có): giá trị đầy đủ, nhãn chỉ tên hub. */
export const hubOptions = (carrier: string, countryCode?: string, catalog: ServiceCatalog = CARRIER_HUBS) =>
  hubsFor(carrier, countryCode, catalog).map(value => ({ value, label: hubLabel(value, catalog) }));

/** Hub mặc định khi đổi hãng / nước: chỉ còn 1 hub thì chọn luôn, nhiều hub thì để khách chọn. */
export function defaultHub(carrier: string, countryCode?: string, catalog: ServiceCatalog = CARRIER_HUBS): string {
  const hubs = hubsFor(carrier, countryCode, catalog);
  return hubs.length === 1 ? hubs[0]! : '';
}

/** Nước đến bắt buộc khai Tỉnh / Bang: Mỹ, Canada, Úc (cùng danh sách backend ReceiverStateRule). */
export const STATE_REQUIRED_COUNTRIES: readonly string[] = ['US', 'CA', 'AU'];

const STATE_REQUIRED_NAMES = new Set(['united states', 'united states of america', 'usa', 'us', 'canada', 'australia']);

/** Có bắt buộc Tỉnh / Bang không — theo mã nước ISO-2 (form tự điền), thiếu mã thì theo tên nước tiếng Anh. Hàm thuần — có test. */
export function stateRequired(country: string | undefined, countryCode?: string): boolean {
  const code = countryCode?.trim().toUpperCase();
  if (code && code.length === 2) return STATE_REQUIRED_COUNTRIES.includes(code);
  return STATE_REQUIRED_NAMES.has((country ?? '').trim().toLowerCase());
}

/**
 * Tuyến khai invoice riêng từng kiện (mỗi kiện 1 invoice, số invoice = tổng số kiện).
 * Giá trị hub dạng "Hãng - Hub"; "Hãng - *" = mọi hub của hãng. Thêm tuyến mới: thêm 1 dòng ở đây —
 * backend không cần sửa (đơn có dòng hàng mang số kiện thì in mỗi kiện 1 invoice).
 */
export const PER_PACKAGE_INVOICE_HUBS: readonly string[] = [
  'Chuyên tuyến - AU_AuPost',
  'Chuyên tuyến - AU_Toll (T.Phẩm/M.Phẩm)',
  'Chuyên tuyến - AU_Toll Vip (Hàng thường)',
  'Chuyên tuyến - EU',
  'Chuyên tuyến - Canada'
];

/**
 * Tiền tệ invoice bắt buộc theo hub Chuyên tuyến (23/11/2026) — tên hub bỏ phần trong ngoặc, không phân biệt hoa thường:
 * Singapore (kể cả "Singapore (Tiết Kiệm)", "Sin (Đông Lạnh)") → SGD · Úc ("AU_AuPost", "AU_Toll…", "Australia") → AUD · EU → EUR.
 */
const HUB_CURRENCY_RULES: ReadonlyArray<readonly [test: RegExp, currency: string]> = [
  [/^(singapore|sin)$/, 'SGD'],
  [/^(au_|australia$)/, 'AUD'],
  [/^eu$/, 'EUR']
];

/** Tiền tệ invoice bắt buộc theo hub (HUB_CURRENCY_RULES); không có quy định → null (khách chọn tự do). Hàm thuần — có test. */
export function hubCurrency(hub: string | undefined): string | null {
  const prefix = 'Chuyên tuyến - ';
  const value = hub?.trim() ?? '';
  if (!value.startsWith(prefix)) return null;
  const base = hubBaseName(value.slice(prefix.length));
  return HUB_CURRENCY_RULES.find(([test]) => test.test(base))?.[1] ?? null;
}

/** Hub có khai invoice riêng từng kiện không (khớp cả dạng "Hãng - *"). */
export function isPerPackageInvoice(hub: string | undefined, rules: readonly string[] = PER_PACKAGE_INVOICE_HUBS): boolean {
  const value = hub?.trim() ?? '';
  if (!value) return false;
  return rules.some(rule => (rule.endsWith(' - *') ? value.startsWith(rule.slice(0, -1)) : rule === value));
}
