import { describe, expect, it } from 'vitest';
import { AU_POST_HUB, auPostUnserved } from './au-post';
import postcodes from './au-post-postcodes.json';

describe('auPostUnserved', () => {
  it('mã trong danh sách AU Post thì phục vụ', () => {
    expect(auPostUnserved(AU_POST_HUB, 'AU', 'Australia', '2000')).toBe(false);
    expect(auPostUnserved(AU_POST_HUB, 'AU', 'Australia', '0800')).toBe(false);
  });

  it('nhập thiếu số 0 đầu vẫn khớp', () => {
    expect(auPostUnserved(AU_POST_HUB, 'AU', 'Australia', '800')).toBe(false);
  });

  it('mã ngoài danh sách thì không phục vụ', () => {
    expect(auPostUnserved(AU_POST_HUB, 'AU', 'Australia', '0802')).toBe(true);
    expect(auPostUnserved(AU_POST_HUB, '', 'Australia', 'ABCD')).toBe(true);
  });

  it('không kiểm tra hub khác, nước khác hoặc chưa nhập mã', () => {
    expect(auPostUnserved('Chuyên tuyến - AU_Toll (T.Phẩm/M.Phẩm)', 'AU', 'Australia', '0802')).toBe(false);
    expect(auPostUnserved(AU_POST_HUB, 'NZ', 'New Zealand', '0802')).toBe(false);
    expect(auPostUnserved(AU_POST_HUB, 'AU', 'Australia', ' ')).toBe(false);
  });
});

describe('auPostUnserved — đối chiếu toàn bộ danh sách 19/11/2026', () => {
  const served = new Set<string>(postcodes);

  it('danh sách có đủ 2946 mã 4 số, không trùng', () => {
    expect(postcodes).toHaveLength(2946);
    expect(served.size).toBe(2946);
    expect(postcodes.every(p => /^\d{4}$/.test(p))).toBe(true);
  });

  it('quét mọi mã 0000–9999: mã trong danh sách được nhận, ngoài danh sách bị chặn', () => {
    const wrong: string[] = [];
    for (let i = 0; i <= 9999; i++) {
      const code = String(i).padStart(4, '0');
      if (auPostUnserved(AU_POST_HUB, 'AU', 'Australia', code) === served.has(code)) wrong.push(code);
    }
    expect(wrong).toEqual([]);
  });

  it('mẫu theo từng vùng trong file: Canberra, Darwin, Sydney, Melbourne, Perth, Hobart, mã cuối 9999', () => {
    for (const code of ['0200', '0800', '0803', '2000', '3000', '6000', '7000', '9999'])
      expect(auPostUnserved(AU_POST_HUB, 'AU', 'Australia', code)).toBe(false);
  });

  it('kiểu gõ: thừa khoảng trắng, thiếu số 0 đầu, mã AU viết thường vẫn khớp', () => {
    expect(auPostUnserved(AU_POST_HUB, 'AU', 'Australia', ' 2000 ')).toBe(false);
    expect(auPostUnserved(AU_POST_HUB, 'AU', 'Australia', '200')).toBe(false);
    expect(auPostUnserved(AU_POST_HUB, 'au', 'Australia', '2000')).toBe(false);
    expect(auPostUnserved(AU_POST_HUB, 'au', 'Australia', '0802')).toBe(true);
  });

  it('mã sai dạng (5 số, có chữ, có khoảng trắng giữa) bị chặn', () => {
    for (const code of ['20000', '2000A', '20 00', 'NSW'])
      expect(auPostUnserved(AU_POST_HUB, 'AU', 'Australia', code)).toBe(true);
  });

  it('chưa có mã nước: nhận theo tên nước Australia (không phân biệt hoa thường)', () => {
    expect(auPostUnserved(AU_POST_HUB, undefined, 'australia', '0802')).toBe(true);
    expect(auPostUnserved(AU_POST_HUB, undefined, 'Australia', '2000')).toBe(false);
    expect(auPostUnserved(AU_POST_HUB, undefined, 'Singapore', '0802')).toBe(false);
  });

  it('hub Úc khác và chưa chọn hub thì không kiểm tra', () => {
    for (const hub of ['Chuyên tuyến - AU_Toll Vip (Hàng thường)', 'SEA - Australia', 'DHL - DHL', '', undefined])
      expect(auPostUnserved(hub, 'AU', 'Australia', '0802')).toBe(false);
  });
});
