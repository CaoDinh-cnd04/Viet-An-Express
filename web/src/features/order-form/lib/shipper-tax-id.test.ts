import { describe, expect, it } from 'vitest';
import { sanitizeShipperTaxId, validShipperTaxId } from './shipper-tax-id';

describe('MST / CCCD người gửi', () => {
  it('nhận trống, MST, MST chi nhánh, CCCD, hộ chiếu NN-', () => {
    for (const v of ['', '0310278855', '0310278855-001', '079201012345', 'NN-C1234567']) expect(validShipperTaxId(v)).toBe(true);
  });

  it('chặn chữ lung tung, CMND 9 số, hộ chiếu thiếu NN-', () => {
    for (const v of ['HJHAKUSDNMDSI', '123456789', '03102788551', 'C1234567', 'NN-12']) expect(validShipperTaxId(v)).toBe(false);
  });

  it('giá trị đúng như hồ sơ khách cũ thì để nguyên', () => {
    expect(validShipperTaxId('MST cũ 123', 'MST cũ 123')).toBe(true);
    expect(validShipperTaxId('MST khác', 'MST cũ 123')).toBe(false);
  });

  it('khi gõ: in hoa, bỏ khoảng trắng và ký tự lạ', () => {
    expect(sanitizeShipperTaxId('nn- c123 4567')).toBe('NN-C1234567');
    expect(sanitizeShipperTaxId('0310278855 - 001.')).toBe('0310278855-001');
  });
});
