import type { ActableCustomer } from '@/features/auth';

/** Chữ gõ ở ô tên người gửi đủ để dò khách đã có: 2–100 ký tự (1 ký tự ra quá nhiều khách). */
export function existingCustomerQuery(input: string | undefined): string | null {
  const text = (input ?? '').trim();
  if (text.length < 2 || text.length > 100) return null;
  // Tìm theo phần lõi tên: gõ "Công ty TNHH ABC" vẫn ra khách "CTY ABC" (máy chủ so không dấu, không phân biệt hoa thường).
  return customerNameKey(text) || text;
}

/** Khách đã có trùng chữ gõ, bỏ chính khách mới đang làm (dòng tạm đã ghi tên sau lần lưu nháp trước). */
export function existingCustomerMatches(list: readonly ActableCustomer[], selfId: number | null | undefined, max = 8): ActableCustomer[] {
  return list.filter(c => c.id !== selfId).slice(0, max);
}

/** Cụm loại hình doanh nghiệp bỏ khi so tên — khớp backend DuplicateCustomerRules (cụm dài trước). */
const COMPANY_WORDS = [
  ['TRACH', 'NHIEM', 'HUU', 'HAN'], ['MOT', 'THANH', 'VIEN'], ['TONG', 'CONG', 'TY'], ['CONG', 'TY'], ['CO', 'PHAN'],
  ['CO', 'LTD'], ['CTY'], ['TNHH'], ['MTV'], ['CP'], ['JSC'], ['LTD'], ['LIMITED'], ['COMPANY'], ['CORP'], ['CORPORATION'], ['INC']
];

/**
 * Phần lõi tên công ty để so trùng — như backend DuplicateCustomerRules.NameKey / p_TCustomer_Check_Exists của hệ thống cũ:
 * bỏ dấu, chữ hoa, bỏ "Công ty / TNHH / Cổ phần / Co., Ltd…"; còn dưới 3 ký tự → "" (không so).
 */
export function customerNameKey(name: string | null | undefined): string {
  // U+0111 / U+0110 (d gạch) không tách dấu khi normalize nên đổi tay.
  const tokens = (name ?? '').replace(/đ/g, 'd').replace(/Đ/g, 'D').normalize('NFD').replace(/\p{Mn}/gu, '')
    .toUpperCase().split(/[^\p{L}\p{N}]+/u).filter(Boolean);
  const kept: string[] = [];
  let i = 0;
  // Cụm chỉ khớp khi đủ từ (tokens[start + k] có giá trị) nên i không vượt quá số từ.
  while (i !== tokens.length) {
    const start = i;
    const phrase = COMPANY_WORDS.find(p => p.every((w, k) => tokens[start + k] === w));
    if (phrase) i += phrase.length;
    else kept.push(tokens[i++] ?? '');
  }
  const key = kept.join(' ');
  return key.replace(/ /g, '').length >= 3 ? key : '';
}

/**
 * Số điện thoại người gửi đủ để kiểm tra trùng khách đã có (20/11/2026 — chỉ xét SĐT, không xét tên): từ 9 chữ số
 * (backend so 9 số cuối); ít hơn → null (chưa kiểm tra).
 */
export function duplicatePhoneQuery(tel: string | undefined): string | null {
  const text = (tel ?? '').trim();
  return (text.match(/\d/g)?.length ?? 0) >= 9 ? text : null;
}

/**
 * Dòng phụ trong danh sách: "mã · tên đăng nhập · điện thoại · địa chỉ"; khách do sale khác phụ trách thêm <paramref name="ownerLabel"/>
 * (chữ đã dịch, vd "Phụ trách: oanh.le").
 */
export function existingCustomerSubtitle(c: ActableCustomer, ownerLabel?: (name: string) => string): string {
  const owner = c.outOfScope && ownerLabel ? ownerLabel(c.managerName?.trim() || '—') : null;
  return [c.code, c.loginUserName, c.phone, c.address, owner].filter(v => v?.trim()).join(' · ');
}
