/** Đơn vị tính (ĐVT) có sẵn để chọn — theo hệ thống cũ; 02/12/2026 SET → SETS, thêm PAIRS (đôi), ROLLS (cuộn). */
export const PRESET_UNITS = ['PCS', 'SETS', 'BOX', 'Bag', 'PAIRS', 'ROLLS'] as const;
/** Tên cũ vẫn nhận (đơn / file trước 02/12/2026 ghi SET) → đơn vị mới. */
const UNIT_ALIASES: Readonly<Record<string, (typeof PRESET_UNITS)[number]>> = { SET: 'SETS' };
/** Lựa chọn "Khác": khách tự nhập ĐVT. */
export const OTHER_UNIT = 'Khác';
export const DEFAULT_UNIT = 'PCS';
/** Độ dài tối đa ĐVT khách tự nhập. */
export const UNIT_MAX = 20;

const findPreset = (unit: string) => {
  const key = unit.trim().toUpperCase();
  return UNIT_ALIASES[key] ?? PRESET_UNITS.find(u => u.toUpperCase() === key);
};

/** Giá trị ô chọn ĐVT: đơn vị có sẵn, hoặc "Khác" khi khách tự nhập (kể cả đang để trống). */
export function unitChoice(unit: string): string {
  return findPreset(unit) ?? OTHER_UNIT;
}

/** ĐVT có sẵn trong danh sách (PCS, SETS, BOX, Bag, PAIRS, ROLLS — không phân biệt hoa thường; SET cũ = SETS). */
export function isPresetUnit(unit: string): boolean {
  return findPreset(unit) !== undefined;
}

export const QTY_POSITIVE_MESSAGE = 'SL > 0';
export const QTY_INTEGER_MESSAGE = 'SL phải là số nguyên > 0';

/**
 * Lỗi số lượng 1 dòng invoice: ĐVT có sẵn (đếm được: PCS, SETS, BOX, Bag, PAIRS, ROLLS) → số nguyên > 0;
 * ĐVT khách tự nhập (vd KG, M) → số thực > 0. Hợp lệ → undefined. Hàm thuần — có test.
 */
export function qtyError(qty: string, unit: string): string | undefined {
  const v = qty.trim();
  if (v === '' || !Number.isFinite(Number(v)) || Number(v) <= 0) return isPresetUnit(unit) ? QTY_INTEGER_MESSAGE : QTY_POSITIVE_MESSAGE;
  if (isPresetUnit(unit) && !/^\d+$/.test(v)) return QTY_INTEGER_MESSAGE;
  return undefined;
}

/** Chuẩn hóa ĐVT (vd khi nhập từ file): trùng đơn vị có sẵn thì viết đúng chuẩn, trống thì PCS, còn lại giữ chữ khách nhập. */
export function normalizeUnit(raw: string | undefined): string {
  const unit = (raw ?? '').trim();
  if (!unit) return DEFAULT_UNIT;
  return findPreset(unit) ?? unit.slice(0, UNIT_MAX);
}
