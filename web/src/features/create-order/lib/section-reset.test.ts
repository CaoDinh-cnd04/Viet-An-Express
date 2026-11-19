import { describe, expect, it } from 'vitest';
import { defaultValues, emptyInvoiceItem, emptyPackage, type CreateOrderValues } from '@/features/order-form';
import { differsFrom, formHasData, sectionReset } from './section-reset';

const profile = { companyName: 'SCS CO., LTD', contactName: 'S.Hiếu', phone: '0909123456', address: '1 Lê Lợi', taxCode: '', email: '' };

const filled = (): CreateOrderValues => {
  const v = defaultValues();
  return {
    ...v,
    shipper: { ...v.shipper, company: 'KHÁC', contact: 'A', tel: '1', address: 'X', branch: 'TP.HCM' },
    service: { carrier: 'DHL', hub: 'Singapore', reference: 'PO-1' },
    shipment: { type: 'PACK', pieces: '3', grossWeight: '12' },
    receiver: { ...v.receiver, country: 'Singapore', company: 'ACME' },
    goods: { ...v.goods, description: 'Dress' },
    packages: [{ ...emptyPackage(), qty: '3', weight: '4' }],
    addons: ['INSURANCE'],
    invoice: { ...v.invoice, exportType: 'SAMPLE', currency: 'EUR', items: [{ ...emptyInvoiceItem(), descEn: 'Dress', qty: '1', price: '5' }] }
  };
};

const apply = (v: CreateOrderValues, entries: ReturnType<typeof sectionReset>) => {
  const out = structuredClone(v) as unknown as Record<string, Record<string, unknown>>;
  for (const [path, value] of entries) {
    const [a, b] = path.split('.') as [string, string | undefined];
    if (b) out[a]![b] = value;
    else (out as Record<string, unknown>)[a] = value;
  }
  return out as unknown as CreateOrderValues;
};

describe('sectionReset', () => {
  it('người gửi về trống rồi điền lại từ hồ sơ, chi nhánh trống', () => {
    const v = apply(filled(), sectionReset('shipper', filled(), profile));
    expect(v.shipper).toMatchObject({ company: 'SCS CO., LTD', contact: 'S.Hiếu', tel: '0909123456', address: '1 Lê Lợi', branch: '' });
    expect(v.service.carrier).toBe('DHL'); // khung khác giữ nguyên
  });

  it('hàng & dịch vụ: xóa dịch vụ / hub / mô tả, giữ nước đến và số kiện / cân theo bảng kiện', () => {
    const v = apply(filled(), sectionReset('service', filled()));
    expect(v.service).toEqual({ carrier: '', hub: '', reference: '' });
    expect(v.goods.description).toBe('');
    expect(v.receiver.country).toBe('Singapore');
    expect(v.shipment).toEqual({ type: 'PACK', pieces: '3', grossWeight: '12' });
  });

  it('chứng từ: làm mới hàng & dịch vụ đưa số kiện / cân về mặc định', () => {
    const doc: CreateOrderValues = { ...filled(), shipment: { type: 'DOC', pieces: '2', grossWeight: '1' } };
    expect(apply(doc, sectionReset('service', doc)).shipment).toEqual({ type: 'DOC', pieces: '1', grossWeight: '' });
  });

  it('chi tiết kiện: 1 dòng trống, bỏ dịch vụ thêm; invoice về mặc định', () => {
    const p = apply(filled(), sectionReset('packages', filled()));
    expect(p.packages).toEqual([emptyPackage()]);
    expect(p.addons).toEqual([]);
    expect(p.invoice.currency).toBe('EUR');
    expect(apply(filled(), sectionReset('invoice', filled())).invoice).toEqual(defaultValues().invoice);
  });

  it('không có gì để làm mới thì không cần hỏi', () => {
    expect(differsFrom(sectionReset('invoice', defaultValues()), defaultValues())).toBe(false);
    expect(differsFrom(sectionReset('invoice', filled()), filled())).toBe(true);
  });
});

describe('formHasData', () => {
  it('form trống (người gửi = hồ sơ) thì không có dữ liệu', () => {
    const blank = apply(defaultValues(), sectionReset('shipper', defaultValues(), profile));
    expect(formHasData(blank, profile)).toBe(false);
    expect(formHasData(filled(), profile)).toBe(true);
  });
});
