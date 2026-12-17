import { describe, expect, it } from 'vitest';
import privacySource from '../content/bao-ve-du-lieu-ca-nhan.txt?raw';
import privacyDraft from '../content/bao-ve-du-lieu-ca-nhan-du-thao.txt?raw';
import source from '../content/dieu-khoan-dich-vu.txt?raw';
import { parseTerms, termsArticleCount, termsBlocks, termsEffectiveDate, termsChapterLabel, termsOutline, termsVersion } from './parse-terms';

describe('parseTerms', () => {
  it('tách tiêu đề, giới thiệu, khung lưu ý, chương, điều đỏ, khoản, nhóm phụ lục và dòng kết', () => {
    const doc = parseTerms(`ĐIỀU KHOẢN DỊCH VỤ
Công ty A
Bản ĐKDV-2026.09 · Hiệu lực từ 01/10/2026
> Lưu ý quan trọng.
CHƯƠNG I. QUY ĐỊNH CHUNG
Điều 1. Giải thích
1.1 Nội dung một.
Dòng không số.
! Điều 2. Bồi thường
2.1 Nội dung hai.
PHỤ LỤC. MỞ RỘNG
Lời dẫn phụ lục.
A. Nhóm một
- Dịch vụ X (đã ban hành)
— HẾT — Bản ĐKDV-2026.09 · Hiệu lực từ 01/10/2026 · Viet An Express`);
    expect(doc.title).toBe('ĐIỀU KHOẢN DỊCH VỤ');
    expect(doc.intro).toEqual(['Công ty A', 'Bản ĐKDV-2026.09 · Hiệu lực từ 01/10/2026']);
    expect(doc.notes).toEqual(['Lưu ý quan trọng.']);
    expect(doc.sections.map(s => [s.chapter, s.heading, s.important])).toEqual([
      ['CHƯƠNG I. QUY ĐỊNH CHUNG', 'Điều 1. Giải thích', false],
      ['CHƯƠNG I. QUY ĐỊNH CHUNG', 'Điều 2. Bồi thường', true],
      ['PHỤ LỤC. MỞ RỘNG', '', false],
      ['PHỤ LỤC. MỞ RỘNG', 'A. Nhóm một', false]
    ]);
    expect(doc.sections[0]!.clauses).toEqual([{ no: '1.1', text: 'Nội dung một.' }, { no: '', text: 'Dòng không số.' }]);
    expect(doc.sections[2]!.clauses).toEqual([{ no: '', text: 'Lời dẫn phụ lục.' }]);
    expect(termsVersion(doc)).toBe('ĐKDV-2026.09');
    expect(termsEffectiveDate(doc)).toBe('01/10/2026');
    expect(termsArticleCount(doc)).toBe(2);
  });

  it('đọc đủ bản đầy đủ đang áp dụng ĐKDV-2026.09: 9 chương + phụ lục, 41 điều, 12 điều đánh dấu đỏ', () => {
    const doc = parseTerms(source);
    expect(termsVersion(doc)).toBe('ĐKDV-2026.09');
    expect(termsEffectiveDate(doc)).toBe('01/10/2026');
    expect(termsArticleCount(doc)).toBe(41);
    expect(doc.sections.filter(s => s.important)).toHaveLength(12);
    expect(new Set(doc.sections.map(s => s.chapter)).size).toBe(10);
    expect(doc.sections.find(s => s.heading.startsWith('Điều 41.'))!.chapter).toBe('CHƯƠNG IX. ĐIỀU KHOẢN KHÁC');
    expect(doc.notes).toHaveLength(1);
    expect(doc.intro[0]).toContain('MST 0310278855');
  });

  it('dựng mục lục chương → điều, bỏ đoạn mở đầu chương không tiêu đề', () => {
    const doc = parseTerms(`ĐK
CHƯƠNG I. CHUNG
Điều 1. Một
1.1 a
Điều 2. Hai
PHỤ LỤC. MỞ RỘNG
Lời dẫn.
A. Nhóm một`);
    expect(termsOutline(doc)).toEqual([
      { index: 0, chapter: 'CHƯƠNG I. CHUNG', items: [{ index: 0, heading: 'Điều 1. Một' }, { index: 1, heading: 'Điều 2. Hai' }] },
      { index: 2, chapter: 'PHỤ LỤC. MỞ RỘNG', items: [{ index: 3, heading: 'A. Nhóm một' }] }
    ]);
    const full = termsOutline(parseTerms(source));
    expect(full).toHaveLength(10);
    expect(full.reduce((n, c) => n + c.items.filter(i => i.heading.startsWith('Điều')).length, 0)).toBe(41);
  });

  it('nhãn chương bỏ viết hoa toàn bộ, giữ số La Mã', () => {
    expect(termsChapterLabel('CHƯƠNG II. HÀNG HÓA VÀ VIỆC CHẤP NHẬN BƯU GỬI')).toBe('Chương II. Hàng hóa và việc chấp nhận bưu gửi');
    expect(termsChapterLabel('PHỤ LỤC. ĐIỀU KHOẢN DỊCH VỤ MỞ RỘNG')).toBe('Phụ lục. Điều khoản dịch vụ mở rộng');
    expect(termsChapterLabel('Khác')).toBe('Khác');
  });

  it('trong điều: dòng "| … |" gộp thành bảng (dòng đầu là tiêu đề cột), dòng "> …" là khung lưu ý', () => {
    const doc = parseTerms(`CS
Điều 2. Dữ liệu
2.1 Bảng:
| Nhóm | Bắt buộc |
| Người gửi | Có |
| Kỹ thuật | Tự động |
> Lưu ý.
2.2 Tiếp.`);
    expect(termsBlocks(doc.sections[0]!.clauses)).toEqual([
      { kind: 'clause', clause: { no: '2.1', text: 'Bảng:' } },
      { kind: 'table', head: ['Nhóm', 'Bắt buộc'], rows: [['Người gửi', 'Có'], ['Kỹ thuật', 'Tự động']] },
      { kind: 'clause', clause: { no: '', text: 'Lưu ý.', note: true } },
      { kind: 'clause', clause: { no: '2.2', text: 'Tiếp.' } }
    ]);
  });

  it('đọc đủ Chính sách bảo vệ dữ liệu cá nhân CS-DLCN-2026.09: 10 điều, 4 bảng, không chia chương', () => {
    const doc = parseTerms(privacySource);
    expect(termsVersion(doc)).toBe('CS-DLCN-2026.09');
    expect(termsEffectiveDate(doc)).toBe('01/10/2026');
    expect(termsArticleCount(doc)).toBe(10);
    expect(doc.notes).toHaveLength(4);
    expect(doc.sections.flatMap(s => termsBlocks(s.clauses)).filter(b => b.kind === 'table')).toHaveLength(4);
    expect(termsOutline(doc)).toHaveLength(1);
  });

  it('mục nhỏ "- …" liền nhau thành 1 danh sách, "- a) …" có nhãn', () => {
    const doc = parseTerms(['T', 'Điều 1. X', '1.1 Gồm:', '- a) Một', '- b) Hai', 'Đoạn sau', '- Ba'].join('\n'));
    const blocks = termsBlocks(doc.sections[0]!.clauses);
    expect(blocks.map(b => b.kind)).toEqual(['clause', 'list', 'clause', 'list']);
    expect(blocks[1]).toEqual({ kind: 'list', items: [
      { no: '', text: 'Một', item: true, label: 'a)' },
      { no: '', text: 'Hai', item: true, label: 'b)' }
    ] });
    expect(blocks[3]).toEqual({ kind: 'list', items: [{ no: '', text: 'Ba', item: true }] });
  });

  it('đọc đủ dự thảo CS-DLCN-2026.12: 12 điều, 4 bảng, 5 khung lưu ý đầu trang', () => {
    const doc = parseTerms(privacyDraft);
    expect(termsVersion(doc)).toBe('CS-DLCN-2026.12');
    expect(termsArticleCount(doc)).toBe(12);
    expect(doc.notes).toHaveLength(5);
    expect(doc.sections.flatMap(s => termsBlocks(s.clauses)).filter(b => b.kind === 'table')).toHaveLength(4);
  });
});
