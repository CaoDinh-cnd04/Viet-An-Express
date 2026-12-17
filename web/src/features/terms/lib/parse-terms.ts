/** Một khoản: số khoản ("1.1") và nội dung. Dòng không có số đứng riêng thì `no` rỗng. */
export interface TermsClause {
  no: string;
  text: string;
  /** Dòng bảng "| a | b |" (các dòng liền nhau là 1 bảng, dòng đầu là tiêu đề cột) — Chính sách bảo vệ dữ liệu cá nhân. */
  cells?: string[];
  /** Khung lưu ý "> …" nằm trong một điều. */
  note?: boolean;
  /** Mục nhỏ "- …" (các dòng liền nhau là 1 danh sách, 16/12/2026); "- a) …" thì `label` = "a)". */
  item?: boolean;
  label?: string;
}

export interface TermsSection {
  /** "Điều 4. …" (hoặc nhóm phụ lục "A. …"); rỗng = đoạn mở đầu của chương, chưa vào điều nào. */
  heading: string;
  /** Chương chứa điều này ("CHƯƠNG II. …" / "PHỤ LỤC. …"); rỗng với văn bản không chia chương. */
  chapter: string;
  /** Điều đánh dấu đỏ — ảnh hưởng trực tiếp quyền được bồi thường (dòng bắt đầu bằng "!"). */
  important: boolean;
  clauses: TermsClause[];
}

export interface TermsDocument {
  title: string;
  /** Dòng giới thiệu ngay dưới tiêu đề (công ty, phiên bản, đoạn mở đầu). */
  intro: string[];
  /** Khung "Lưu ý quan trọng" (dòng bắt đầu bằng ">"). */
  notes: string[];
  sections: TermsSection[];
  /** Dòng kết, vd "— HẾT — Bản ĐKDV-2026.09 · Hiệu lực từ 01/10/2026 · Viet An Express". */
  footer: string;
}

const CHAPTER = /^(CHƯƠNG\s+[IVXLC]+\.|PHỤ LỤC\b)/;
const ARTICLE = /^(!\s*)?((?:ĐIỀU|Điều)\s+\d+\..*)$/;
/** Nhóm trong phụ lục: "A. Dịch vụ về hàng hóa và bao bì". */
const GROUP = /^[A-Z]\.\s+\S/;
const CLAUSE = /^(\d+\.\d+)\s+(.*)$/;
const NOTE = /^>\s*(.*)$/;
const TABLE_ROW = /^\|(.*)\|$/;
const ITEM = /^-\s+(?:([a-zđ]\))\s+)?(.*)$/;
const FOOTER = /^—\s*HẾT\s*—/;

/**
 * Đọc văn bản điều khoản (file .txt, 13/11/2026 chuyển sang bản đầy đủ chia chương): dòng 1 là tiêu đề; trước chương / điều đầu tiên
 * là giới thiệu (dòng "> …" vào khung lưu ý); "CHƯƠNG …" / "PHỤ LỤC …" mở chương; "Điều n. …" mở điều ("! Điều n. …" = điều đánh dấu đỏ);
 * "A. …" là nhóm trong phụ lục; "n.m …" là khoản; trong điều "| a | b |" là dòng bảng, "> …" là khung lưu ý; dòng "— HẾT —" là dòng kết. Dòng trống bỏ qua. Hàm thuần — có test.
 */
export function parseTerms(source: string): TermsDocument {
  const lines = source.split(/\r?\n/).map(l => l.trim()).filter(Boolean);
  const doc: TermsDocument = { title: lines[0] ?? '', intro: [], notes: [], sections: [], footer: '' };
  let chapter = '';
  for (const line of lines.slice(1)) {
    if (FOOTER.test(line)) {
      doc.footer = line;
      continue;
    }
    if (CHAPTER.test(line)) {
      chapter = line;
      continue;
    }
    const article = ARTICLE.exec(line);
    if (article || (chapter && GROUP.test(line))) {
      doc.sections.push({ heading: article ? article[2]! : line, chapter, important: !!article?.[1], clauses: [] });
      continue;
    }
    let current = doc.sections.at(-1);
    if (!current && !chapter) {
      const note = NOTE.exec(line);
      if (note) doc.notes.push(note[1]!);
      else doc.intro.push(line);
      continue;
    }
    // Đoạn ngay sau tiêu đề chương, chưa vào điều nào (vd lời dẫn của phụ lục).
    if (!current || current.chapter !== chapter) {
      current = { heading: '', chapter, important: false, clauses: [] };
      doc.sections.push(current);
    }
    const row = TABLE_ROW.exec(line);
    const note = NOTE.exec(line);
    const item = ITEM.exec(line);
    const m = CLAUSE.exec(line);
    if (row) current.clauses.push({ no: '', text: '', cells: row[1]!.split('|').map(c => c.trim()) });
    else if (item) current.clauses.push({ no: '', text: item[2]!, item: true, ...(item[1] ? { label: item[1] } : {}) });
    else if (note) current.clauses.push({ no: '', text: note[1]!, note: true });
    else current.clauses.push(m ? { no: m[1]!, text: m[2]! } : { no: '', text: line });
  }
  return doc;
}

/** Mã phiên bản ghi ở dòng kết ("Bản ĐKDV-2026.09" → "ĐKDV-2026.09"); không có thì rỗng. */
export function termsVersion(doc: TermsDocument): string {
  return /Bản\s+(\S+)/.exec(doc.footer)?.[1] ?? '';
}

/** Ngày hiệu lực ghi ở dòng kết ("Hiệu lực từ 01/10/2026" → "01/10/2026"); không có thì rỗng. */
export function termsEffectiveDate(doc: TermsDocument): string {
  return /Hiệu lực từ\s+([\d/]+)/.exec(doc.footer)?.[1] ?? '';
}

/** Số điều (không tính nhóm phụ lục / đoạn mở đầu chương). */
export const termsArticleCount = (doc: TermsDocument): number => doc.sections.filter(s => /^(ĐIỀU|Điều)\s+\d+\./.test(s.heading)).length;

/** Một mục trong mục lục: điều (hoặc nhóm phụ lục) kèm vị trí trong `doc.sections` để cuộn tới. */
export interface TermsOutlineItem {
  index: number;
  heading: string;
}

/** Một chương trong mục lục: vị trí đoạn đầu chương trong `doc.sections` và các điều con. */
export interface TermsOutlineChapter {
  index: number;
  chapter: string;
  items: TermsOutlineItem[];
}

/** Mục lục chương → điều (13/11/2026, khung bên cạnh văn bản điều khoản). Đoạn mở đầu chương không có tiêu đề thì không thành mục. */
export function termsOutline(doc: TermsDocument): TermsOutlineChapter[] {
  const chapters: TermsOutlineChapter[] = [];
  doc.sections.forEach((s, index) => {
    let current = chapters.at(-1);
    if (!current || current.chapter !== s.chapter) {
      current = { index, chapter: s.chapter, items: [] };
      chapters.push(current);
    }
    if (s.heading) current.items.push({ index, heading: s.heading });
  });
  return chapters;
}

/** id phần tử HTML của mục `doc.sections[index]` — dùng chung cho văn bản và mục lục. */
export const termsSectionId = (index: number): string => `dieu-khoan-muc-${index}`;

/**
 * Nhãn chương cho mục lục — bỏ viết HOA toàn bộ, giữ số La Mã: "CHƯƠNG II. HÀNG HÓA VÀ …" → "Chương II. Hàng hóa và …",
 * "PHỤ LỤC. ĐIỀU KHOẢN …" → "Phụ lục. Điều khoản …".
 */
export function termsChapterLabel(chapter: string): string {
  const m = /^(CHƯƠNG\s+([IVXLC]+)\.|PHỤ LỤC\.?)\s*(.*)$/.exec(chapter);
  if (!m) return chapter;
  // Văn bản điều khoản chỉ có tiếng Việt → nhãn chương lấy từ văn bản cũng giữ tiếng Việt (không qua t()).
  const prefix = m[2] ? 'Chương ' + m[2] + '.' : 'Phụ lục.';
  const rest = m[3]!.toLocaleLowerCase('vi');
  return rest ? prefix + ' ' + rest.charAt(0).toLocaleUpperCase('vi') + rest.slice(1) : prefix;
}

/** Khối hiển thị của một điều: khoản / đoạn / khung lưu ý, hoặc bảng gộp từ các dòng "| … |" liền nhau (dòng đầu = tiêu đề cột). */
export type TermsBlock =
  | { kind: 'clause'; clause: TermsClause }
  | { kind: 'table'; head: string[]; rows: string[][] }
  | { kind: 'list'; items: TermsClause[] };

/** Gộp các dòng bảng liền nhau thành 1 bảng, các mục nhỏ "- …" liền nhau thành 1 danh sách. Hàm thuần — có test. */
export function termsBlocks(clauses: TermsClause[]): TermsBlock[] {
  const blocks: TermsBlock[] = [];
  for (const clause of clauses) {
    const last = blocks.at(-1);
    if (clause.item) {
      if (last?.kind === 'list') last.items.push(clause);
      else blocks.push({ kind: 'list', items: [clause] });
    } else if (!clause.cells) blocks.push({ kind: 'clause', clause });
    else if (last?.kind === 'table') last.rows.push(clause.cells);
    else blocks.push({ kind: 'table', head: clause.cells, rows: [] });
  }
  return blocks;
}
