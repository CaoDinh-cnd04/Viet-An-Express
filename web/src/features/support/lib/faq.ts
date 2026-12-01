/** Câu hỏi thường gặp của trang Hỗ trợ & góp ý: lọc theo nhóm + tìm. Hàm thuần — có test. */

export type FaqCategory = 'don' | 'cuoc' | 'gui' | 'tk';

export interface FaqItem {
  cat: FaqCategory;
  q: string;
  a: string;
  /** Link tới trang liên quan (vd /drafts), hiện cuối câu trả lời. */
  link?: { to: string; label: string };
}

/** Bỏ dấu, chữ thường — tìm "cuoc" ra "Cước". */
const fold = (s: string) => s.normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase();

/** Lọc theo nhóm (trống = tất cả) và chữ tìm (không dấu, trong câu hỏi hoặc câu trả lời). */
export function searchFaq(items: readonly FaqItem[], cat: FaqCategory | '', query: string): FaqItem[] {
  const q = fold(query.trim());
  return items.filter(f => (!cat || f.cat === cat) && (!q || fold(`${f.q} ${f.a}`).includes(q)));
}
