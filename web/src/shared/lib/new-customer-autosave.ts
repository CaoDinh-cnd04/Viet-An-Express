/**
 * Bản tự lưu đơn đang điền của khách mới (nhân viên Việt An làm khách lần đầu gửi) — khóa chung theo nhân viên, không theo CustomerID:
 * từ 08/12/2026 khách mới chỉ có CustomerID lúc lưu nháp / in đầu tiên ("khách mới chưa lưu"), khóa theo ID thì đổi khóa giữa lúc lưu.
 * Đổi khách / tạo khách mới khác thì xóa (không mở nhầm đơn dở của khách mới trước). Dùng ở create-order (khóa) và auth (xóa).
 */
export const NEW_CUSTOMER_AUTOSAVE_PREFIX = 'va.createOrder.autosave:new:';

export function clearNewCustomerAutosave(): void {
  try {
    const keys = Array.from({ length: window.localStorage.length }, (_, i) => window.localStorage.key(i));
    for (const k of keys) if (k?.startsWith(NEW_CUSTOMER_AUTOSAVE_PREFIX)) window.localStorage.removeItem(k);
  } catch { /* storage unavailable */ }
}
