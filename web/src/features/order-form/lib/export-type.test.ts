import { describe, expect, it } from 'vitest';
import { exportTypeFromSaved, exportTypeToSave } from './export-type';

describe('hình thức xuất khẩu "khác"', () => {
  it('chọn "khác" có nội dung → lưu nội dung; còn lại lưu mã', () => {
    expect(exportTypeToSave('OTHER', '  Personal effects ')).toBe('Personal effects');
    expect(exportTypeToSave('OTHER', '')).toBe('OTHER');
    expect(exportTypeToSave('GIFT', 'bỏ qua')).toBe('GIFT');
    expect(exportTypeToSave(undefined, undefined)).toBe('');
  });

  it('mở lại: mã có sẵn giữ nguyên, nội dung riêng → "khác" + ô nội dung', () => {
    expect(exportTypeFromSaved('SAMPLE')).toEqual({ exportType: 'SAMPLE', exportOther: '' });
    expect(exportTypeFromSaved('gift')).toEqual({ exportType: 'GIFT', exportOther: '' });
    expect(exportTypeFromSaved('OTHER')).toEqual({ exportType: 'OTHER', exportOther: '' });
    expect(exportTypeFromSaved('Return to shipper')).toEqual({ exportType: 'OTHER', exportOther: 'Return to shipper' });
    expect(exportTypeFromSaved(undefined)).toEqual({ exportType: '', exportOther: '' });
    expect(exportTypeFromSaved('OTHER', 'Commercial sample')).toEqual({ exportType: 'OTHER', exportOther: 'Commercial sample' });
    expect(exportTypeFromSaved('GIFT', 'bỏ qua')).toEqual({ exportType: 'GIFT', exportOther: '' });
  });
});

describe('buildDraftPayload gửi nội dung "khác"', () => {
  it('chọn "khác" → payload.invoice.exportType là nội dung khách nhập; GIFT giữ GIFT', async () => {
    const { buildDraftPayload } = await import('./shipment');
    const { defaultValues } = await import('../schema');
    const v = defaultValues();
    v.invoice.exportType = 'OTHER';
    v.invoice.exportOther = '  Return goods ';
    const sent = buildDraftPayload(v, 'draft').payload as { invoice: { exportType: string } };
    expect(sent.invoice.exportType).toBe('Return goods');
    v.invoice.exportType = 'GIFT';
    expect((buildDraftPayload(v, 'draft').payload as { invoice: { exportType: string } }).invoice.exportType).toBe('GIFT');
  });
});
