import { describe, expect, it } from 'vitest';
import { createOrderSchema, defaultValues, emptyInvoiceItem } from './schema';
import { BRANCH_ENABLED } from './constants';

const issueAt = (path: string, v = defaultValues()) =>
  createOrderSchema.safeParse(v).error?.issues.find(i => i.path.join('.') === path)?.message;

describe('createOrderSchema — đơn giá invoice', () => {
  it('đơn giá phải lớn hơn 0', () => {
    const v = defaultValues();
    v.invoice.items = [{ ...emptyInvoiceItem(), descEn: 'Dress', descVi: 'Váy', qty: '1', price: '0' }];
    expect(issueAt('invoice.items.0.price', v)).toBe('Đơn giá phải lớn hơn 0');
    v.invoice.items[0]!.price = '0.5';
    expect(issueAt('invoice.items.0.price', v)).toBeUndefined();
  });
});

describe('createOrderSchema — dịch vụ', () => {
  it('đổi sang hãng nhiều hub mà chưa chọn hub thì báo lỗi Hub', () => {
    const v = defaultValues();
    v.service = { carrier: 'Fedex', hub: '', reference: '' };
    expect(issueAt('service.hub', v)).toBe('Chọn hub');
  });

  it('đã chọn hub thì không báo', () => {
    const v = defaultValues();
    v.service = { carrier: 'Chuyên tuyến', hub: 'Chuyên tuyến - Singapore', reference: '' };
    expect(issueAt('service.hub', v)).toBeUndefined();
  });

  it('đơn mới chưa có chi nhánh / dịch vụ — khách tự chọn (dịch vụ chọn sau nước đến)', () => {
    expect(issueAt('shipper.branch')).toBe(BRANCH_ENABLED ? 'Chọn chi nhánh gửi' : undefined);
    expect(issueAt('service.carrier')).toBe('Chọn dịch vụ');
  });
});

describe('createOrderSchema — tỉnh / bang', () => {
  it('Mỹ, Canada, Úc bắt buộc tỉnh / bang; nước khác thì không', () => {
    const v = defaultValues();
    v.receiver = { ...v.receiver, country: 'Australia', countryCode: 'AU' };
    expect(issueAt('receiver.state', v)).toBe('Nhập tỉnh / bang (bắt buộc với Mỹ, Canada, Úc)');
    v.receiver.state = 'NSW';
    expect(issueAt('receiver.state', v)).toBeUndefined();
    v.receiver = { ...v.receiver, country: 'Singapore', countryCode: 'SG', state: '' };
    expect(issueAt('receiver.state', v)).toBeUndefined();
  });
});


describe('createOrderSchema — người liên hệ', () => {
  it('quá 100 ký tự thì báo vượt quá, không nêu con số; đúng 100 ký tự thì được', () => {
    const v = defaultValues();
    v.shipper.contact = 'A'.repeat(101);
    v.receiver.contact = 'B'.repeat(101);
    expect(issueAt('shipper.contact', v)).toBe('Vượt quá số ký tự cho phép');
    expect(issueAt('receiver.contact', v)).toBe('Vượt quá số ký tự cho phép');
    v.shipper.contact = 'A'.repeat(100);
    v.receiver.contact = 'B'.repeat(100);
    expect(issueAt('shipper.contact', v)).toBeUndefined();
    expect(issueAt('receiver.contact', v)).toBeUndefined();
  });
});

describe('createOrderSchema — AU Post chỉ giao mã trong danh sách (19/11/2026)', () => {
  const MSG = 'AU Post không phục vụ mã bưu chính này — chọn hub Úc khác';
  const au = (hub: string, postal: string) => {
    const v = defaultValues();
    v.service = { carrier: hub.split(' - ')[0]!, hub, reference: '' };
    v.receiver = { ...v.receiver, country: 'Australia', countryCode: 'AU', state: 'NT', postal };
    return v;
  };

  it('mã ngoài danh sách → lỗi ở ô Mã bưu chính, chặn lưu / in', () => {
    expect(issueAt('receiver.postal', au('Chuyên tuyến - AU_AuPost', '0802'))).toBe(MSG);
  });

  it('mã trong danh sách → không lỗi', () => {
    expect(issueAt('receiver.postal', au('Chuyên tuyến - AU_AuPost', '0800'))).toBeUndefined();
  });

  it('cùng mã đó nhưng chọn hub Toll → không lỗi (đổi hub là đi được)', () => {
    expect(issueAt('receiver.postal', au('Chuyên tuyến - AU_Toll (T.Phẩm/M.Phẩm)', '0802'))).toBeUndefined();
  });

  it('chưa nhập mã bưu chính → không báo lỗi AU Post', () => {
    expect(issueAt('receiver.postal', au('Chuyên tuyến - AU_AuPost', ''))).toBeUndefined();
  });

  it('đơn chứng từ (DOC) cũng bị kiểm tra', () => {
    const v = au('Chuyên tuyến - AU_AuPost', '0802');
    v.shipment.type = 'DOC';
    expect(issueAt('receiver.postal', v)).toBe(MSG);
  });
});
