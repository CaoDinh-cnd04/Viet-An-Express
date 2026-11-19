import { describe, expect, it } from 'vitest';
import { filterStaff } from './staff-search';

const staff = [
  { id: 1, userName: 'thuy.kieu', fullName: 'Thúy Kiều Lê Thúy Kiều (Sale)' },
  { id: 2, userName: 'son.hieu', fullName: 'S.Hiếu' },
  { id: 3, userName: 'Phuongkieu.Cshn', fullName: 'Kiều Vũ (CS HN)' }
];

describe('filterStaff', () => {
  it('ô trống giữ cả danh sách', () => {
    expect(filterStaff(staff, '  ')).toHaveLength(3);
  });
  it('tìm không dấu, không phân biệt hoa thường, theo tên hoặc tên đăng nhập', () => {
    expect(filterStaff(staff, 'kieu').map(s => s.id)).toEqual([1, 3]);
    expect(filterStaff(staff, 'HIẾU').map(s => s.id)).toEqual([2]);
    expect(filterStaff(staff, 'cshn').map(s => s.id)).toEqual([3]);
  });
  it('giữ người đang chọn dù không khớp', () => {
    expect(filterStaff(staff, 'hieu', '1').map(s => s.id)).toEqual([1, 2]);
  });
});
