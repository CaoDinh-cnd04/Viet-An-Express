import { describe, expect, it } from 'vitest';
import { customerNameKey, duplicatePhoneQuery, existingCustomerMatches, existingCustomerQuery, existingCustomerSubtitle } from './existing-customers';

describe('existing-customers', () => {
  it('chỉ dò khi gõ từ 2 ký tự', () => {
    expect(existingCustomerQuery(' a ')).toBeNull();
    expect(existingCustomerQuery('ab')).toBe('ab');
    expect(existingCustomerQuery('x'.repeat(101))).toBeNull();
  });

  it('so tên như hệ thống cũ: bỏ dấu, hoa thường, loại hình doanh nghiệp', () => {
    expect(customerNameKey('Công ty TNHH ABC Trading')).toBe('ABC TRADING');
    expect(customerNameKey('ABC TRADING CO., LTD')).toBe('ABC TRADING');
    expect(customerNameKey('Công ty Cổ phần Đông Á')).toBe('DONG A');
    expect(customerNameKey('Phan Văn A')).toBe('PHAN VAN A');
    expect(customerNameKey('Cty A')).toBe('');
    expect(existingCustomerQuery('Công ty TNHH ABC')).toBe('ABC');
    expect(existingCustomerQuery('Cty A')).toBe('Cty A');
  });

  it('chỉ kiểm tra trùng khách khi số điện thoại đủ 9 chữ số', () => {
    expect(duplicatePhoneQuery('+84')).toBeNull();
    expect(duplicatePhoneQuery('0909 123 4')).toBeNull(); // 8 chữ số
    expect(duplicatePhoneQuery(' 0909 123 456 ')).toBe('0909 123 456');
    expect(duplicatePhoneQuery(undefined)).toBeNull();
  });

  it('khách sale khác phụ trách ghi kèm người phụ trách', () => {
    const owner = (name: string) => `PT ${name}`;
    expect(existingCustomerSubtitle({ id: 1, code: 'A', companyName: 'X', phone: '0909', outOfScope: true, managerName: 'oanh.le' }, owner))
      .toBe('A · 0909 · PT oanh.le');
    expect(existingCustomerSubtitle({ id: 1, code: 'A', companyName: 'X', managerName: 'oanh.le' }, owner)).toBe('A');
  });

  it('bỏ chính khách mới đang làm', () => {
    const list = [{ id: 1, code: 'A', companyName: 'Cty A' }, { id: 2, code: 'B', companyName: 'Cty B' }];
    expect(existingCustomerMatches(list, 2).map(c => c.id)).toEqual([1]);
  });

  it('dòng phụ bỏ ô trống', () => {
    expect(existingCustomerSubtitle({ id: 1, code: 'KH01', companyName: 'X', phone: '', address: 'Q1' })).toBe('KH01 · Q1');
  });
});
