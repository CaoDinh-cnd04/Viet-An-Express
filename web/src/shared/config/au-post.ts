import postcodes from './au-post-postcodes.json';

/**
 * Mã bưu chính Úc hub Chuyên tuyến AU_AuPost phục vụ (19/11/2026). Nguồn: file "Zone AU POST Phục Vụ - 1 bill 1 kiện 19th Nov 2026.xlsx"
 * (sheet Zone, cột Postcode, 2946 mã). Ngoài danh sách = không phục vụ. Cập nhật: chép lại cột Postcode vào au-post-postcodes.json.
 */
export const AU_POST_HUB = 'Chuyên tuyến - AU_AuPost';
const SERVED = new Set<string>(postcodes);

/**
 * Đơn chọn hub AU_AuPost, người nhận ở Úc, đã nhập mã bưu chính mà mã đó ngoài danh sách phục vụ. Hàm thuần — có test.
 * Mã Úc 4 số; nhập thiếu số 0 đầu (800) vẫn khớp 0800.
 */
export function auPostUnserved(hub: string | undefined, countryCode: string | undefined, country: string | undefined, postal: string): boolean {
  if (hub?.trim() !== AU_POST_HUB) return false;
  const code = countryCode?.trim().toUpperCase();
  const isAu = code ? code === 'AU' : (country ?? '').trim().toLowerCase() === 'australia';
  if (!isAu) return false;
  const value = postal.trim();
  if (!value) return false;
  return !SERVED.has(/^\d{1,4}$/.test(value) ? value.padStart(4, '0') : value);
}
