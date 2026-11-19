import type { SupportStaff } from '../types';

/** Bỏ dấu tiếng Việt + chữ thường để tìm: "Thúy Kiều" ~ "thuy kieu". */
function fold(text: string): string {
  return text.normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase();
}

/**
 * Lọc nhân viên theo họ tên hoặc tên đăng nhập (không phân biệt dấu / hoa thường). Ô trống → giữ cả danh sách.
 * Người đang chọn (`keepId`) luôn giữ lại để ô chọn không bị mất giá trị khi lọc. Hàm thuần — có test.
 */
export function filterStaff(staff: readonly SupportStaff[], query: string, keepId?: string): SupportStaff[] {
  const q = fold(query.trim());
  if (!q) return [...staff];
  return staff.filter(s => String(s.id) === keepId || fold(s.fullName).includes(q) || fold(s.userName).includes(q));
}
