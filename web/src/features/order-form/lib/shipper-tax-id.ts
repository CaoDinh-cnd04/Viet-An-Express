/*
 * Ô MST / CCCD người gửi (16/12/2026) — Thông tư 142/2026/TT-BTC (hiệu lực 16/11/2026): ô người xuất khẩu khai mã số thuế
 * tổ chức hoặc số định danh cá nhân (CCCD 12 số); người nước ngoài không có cả hai thì "NN-" + số hộ chiếu.
 * Giá trị đang có ở hồ sơ khách cũ (TCustomer.TaxCode) tạm để nguyên, không báo lỗi — chờ quản lý / CS chốt.
 */

export const SHIPPER_TAX_ID_MESSAGE = 'Nhập MST 10 số (chi nhánh: 10 số-3 số), CCCD 12 số, hoặc NN- và số hộ chiếu';

const PATTERNS = [/^\d{10}$/, /^\d{10}-\d{3}$/, /^\d{12}$/, /^NN-[A-Z0-9]{5,20}$/];

/** Khi gõ / dán: chữ in hoa, bỏ khoảng trắng và ký tự khác chữ, số, "-". */
export const sanitizeShipperTaxId = (value: string): string => value.toUpperCase().replace(/[^A-Z0-9-]/g, '');

/** Trống, đúng 1 trong các dạng, hoặc trùng giá trị hồ sơ khách cũ (`profileValue`) thì hợp lệ. */
export function validShipperTaxId(value: string | undefined, profileValue?: string | null): boolean {
  const v = value?.trim() ?? '';
  if (!v) return true;
  if (profileValue?.trim() && v === profileValue.trim()) return true;
  return PATTERNS.some(p => p.test(v));
}
