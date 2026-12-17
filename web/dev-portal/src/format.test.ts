import { describe, expect, it } from 'vitest';
import { dateTime, initials, shipmentStatus, shortId } from './format';

describe('trang dev — định dạng', () => {
  it('giờ UTC không có Z đổi sang giờ Việt Nam', () => {
    expect(dateTime('2026-12-17T07:38:05')).toBe('17/12/2026 14:38');
    expect(dateTime('2026-12-17T07:38:05Z', true)).toBe('17/12/2026 14:38:05');
    expect(dateTime(null)).toBe('');
  });

  it('yêu cầu hủy đang chờ thắng trạng thái vận chuyển, trừ khi đã hủy', () => {
    expect(shipmentStatus('IN_TRANSIT', 'PENDING')[0]).toBe('Chờ duyệt hủy');
    expect(shipmentStatus('CANCELLED', 'PENDING')[0]).toBe('Đã hủy');
    expect(shipmentStatus('DELIVERED', null)).toEqual(['Đã giao', 'ok']);
    expect(shipmentStatus('LAI_LA', null)).toEqual(['LAI_LA', '']);
  });

  it('rút gọn mã request và chữ viết tắt tên công ty', () => {
    expect(shortId('9f2c1d2e-0000-0000-0000-0000000041ab')).toBe('9f2c…41ab');
    expect(shortId('abc')).toBe('abc');
    expect(initials('CÔNG TY TNHH THỬ NGHIỆM PORTAL')).toBe('TN');
  });
});
