/** Khách chỉ xem được đơn tạo trong ngần này tháng gần nhất (01/12/2026) — khớp backend `OrderAccess.CustomerHistoryMonths`. */
export const CUSTOMER_HISTORY_MONTHS = 6;

/** Nhân viên Việt An (trừ quản trị) chỉ xem đơn tạo trong ngần này năm gần nhất (01/12/2026) — khớp backend `OrderAccess.StaffHistoryYears`. */
export const STAFF_HISTORY_YEARS = 3;

const iso = (d: Date) =>
  `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;

/** Lùi `months` tháng (yyyy-mm-dd). Cuối tháng thì về ngày cuối của tháng đích như .NET AddMonths / AddYears (31/08 → 28/02). */
function monthsBack(today: Date, months: number): string {
  const target = new Date(today.getFullYear(), today.getMonth() - months, 1);
  const lastDay = new Date(target.getFullYear(), target.getMonth() + 1, 0).getDate();
  target.setDate(Math.min(today.getDate(), lastDay));
  return iso(target);
}

/** Ngày đầu khách còn xem được đơn. */
export const customerHistoryStart = (today: Date) => monthsBack(today, CUSTOMER_HISTORY_MONTHS);

/** Ngày đầu nhân viên Việt An còn xem được đơn. */
export const staffHistoryStart = (today: Date) => monthsBack(today, STAFF_HISTORY_YEARS * 12);

/** Hôm nay dạng yyyy-mm-dd theo giờ máy. */
export const todayIso = (today: Date) => iso(today);
