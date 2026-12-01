import { describe, expect, it } from 'vitest';
import { autoGoodsDescription } from './goods-description';

describe('autoGoodsDescription', () => {
  it('ô trống thì lấy tên tiếng Anh mặt hàng đầu tiên', () => {
    expect(autoGoodsDescription('', '', 'Soft dried mango')).toBe('Soft dried mango');
  });

  it('vẫn theo invoice khi khách đang gõ tên hàng (ô còn giá trị tự điền)', () => {
    expect(autoGoodsDescription('S', 'S', 'Soft')).toBe('Soft');
  });

  it('khách đã tự nhập mô tả thì giữ nguyên', () => {
    expect(autoGoodsDescription('Dress', 'Soft', 'Soft dried mango')).toBeNull();
  });

  it('chưa khai invoice thì không đổi', () => {
    expect(autoGoodsDescription('', '', '')).toBeNull();
  });
});
