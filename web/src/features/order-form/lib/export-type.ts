import { EXPORT_TYPES } from '../constants';

/** Giá trị "khác" của ô Hình thức xuất khẩu — chọn thì khách nhập nội dung riêng (`invoice.exportOther`). */
export const OTHER_EXPORT_TYPE = 'OTHER';

/** Độ dài tối đa nội dung "khác" = cột dbo.MaVanDon.Ly_Do_Xuat_Hang (nvarchar 150). */
export const EXPORT_OTHER_MAX = 150;

/**
 * Giá trị lưu vào đơn (MaVanDon.Ly_Do_Xuat_Hang, in lên invoice): chọn "khác" mà đã nhập nội dung → lưu nội dung đó
 * (18/11/2026 — trước lưu chữ "OTHER"); còn lại lưu mã đã chọn. Hàm thuần — có test.
 */
export function exportTypeToSave(type: string | undefined, other: string | undefined): string {
  const text = (other ?? '').trim();
  return type === OTHER_EXPORT_TYPE && text ? text : type ?? '';
}

/**
 * Giá trị đã lưu → ô chọn + ô "khác" khi mở lại nháp / chép đơn: mã có sẵn (không phân biệt hoa thường: "gift" → GIFT) giữ nguyên;
 * nội dung riêng (vd "Personal effects") → chọn "khác" và điền nội dung vào ô. Trống → trống. Hàm thuần — có test.
 */
export function exportTypeFromSaved(saved: string | undefined, savedOther?: string): { exportType: string; exportOther: string } {
  const text = (saved ?? '').trim();
  if (!text) return { exportType: '', exportOther: '' };
  const known = EXPORT_TYPES.find(t => t.value === text.toUpperCase());
  if (!known) return { exportType: OTHER_EXPORT_TYPE, exportOther: text };
  // Còn mã "OTHER" kèm nội dung (giá trị form chưa lưu) → giữ nội dung.
  return { exportType: known.value, exportOther: known.value === OTHER_EXPORT_TYPE ? savedOther ?? '' : '' };
}
