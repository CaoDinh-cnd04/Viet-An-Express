import { describe, expect, it } from 'vitest';
import { emptyPackage } from '@/features/order-form';
import { evaluatePackages, hasCritical } from './carrier-limits';

const pkg = (length: string, width: string, height: string, weight: string, qty = '1') => ({ ...emptyPackage(), qty, length, width, height, weight });

describe('evaluatePackages', () => {
  it('không cảnh báo với kiện bình thường', () => {
    expect(evaluatePackages('DHL', [pkg('30', '20', '15', '8')])).toEqual([]);
  });

  it('bỏ qua dòng chưa khai kích thước / cân', () => {
    expect(evaluatePackages('DHL', [emptyPackage()])).toEqual([]);
  });

  it('DHL: quá cân > 70kg (thực hoặc quy đổi) → quá khổ > 100cm / cạnh thứ hai > 80cm → hàng nặng 25–70kg, chỉ báo mức cao nhất', () => {
    const titles = (...p: Parameters<typeof pkg>) => evaluatePackages('DHL', [pkg(...p)]).filter(x => x.level !== 'info').map(x => x.title);
    expect(titles('130', '20', '20', '5')).toEqual(['Kiện 1: quá khổ (DHL)']);
    expect(titles('90', '85', '10', '5')).toEqual(['Kiện 1: quá khổ (DHL)']);
    expect(titles('100', '80', '10', '24.9')).toEqual([]);
    expect(titles('100', '80', '10', '25')).toEqual(['Kiện 1: hàng nặng (DHL)']);
    expect(titles('130', '20', '20', '40')).toEqual(['Kiện 1: quá khổ (DHL)']);
    expect(titles('130', '20', '20', '71')).toEqual(['Kiện 1: quá cân (DHL)']);
    expect(titles('80', '70', '70', '10')).toEqual(['Kiện 1: quá cân (DHL)']); // quy đổi 78,4kg
    expect(hasCritical(evaluatePackages('DHL', [pkg('200', '100', '100', '200')]))).toBe(false);
  });

  it('FedEx: không nhận > 68kg / 274cm / 419cm; Oversize > 243cm / 330cm; Additional Handling > 25kg / 121cm / 76cm / 266cm', () => {
    const one = (...p: Parameters<typeof pkg>) => evaluatePackages('Fedex', [pkg(...p)]).filter(x => x.level !== 'info');
    expect(one('30', '20', '15', '25')).toEqual([]);
    expect(one('30', '20', '15', '25.1')[0]?.title).toBe('Kiện 1: phụ phí xử lý đặc biệt (FedEx)');
    expect(one('80', '77', '10', '5')[0]?.title).toBe('Kiện 1: phụ phí xử lý đặc biệt (FedEx)');
    expect(one('250', '20', '20', '5')[0]?.title).toBe('Kiện 1: quá khổ (FedEx)');
    expect(one('30', '20', '15', '69')[0]?.level).toBe('critical');
  });

  it('UPS: không nhận > 70kg / 274cm / 400cm; Large Package dài + chu vi > 300cm; Additional Handling > 25kg / 122cm / 76cm', () => {
    const one = (...p: Parameters<typeof pkg>) => evaluatePackages('UPS', [pkg(...p)]).filter(x => x.level !== 'info');
    expect(one('122', '76', '10', '25')).toEqual([]);
    expect(one('123', '20', '20', '5')[0]?.title).toBe('Kiện 1: phụ phí xử lý đặc biệt (UPS)');
    expect(one('120', '50', '45', '20')[0]?.title).toBe('Kiện 1: kiện lớn (UPS)'); // 120 + 100 + 90 = 310
    expect(one('30', '20', '15', '71')[0]?.level).toBe('critical');
  });

  it('Chuyên tuyến: quá khổ, tổng cạnh lớn, quá nặng là cảnh báo', () => {
    const w = evaluatePackages('Chuyên tuyến', [pkg('160', '100', '90', '50')]);
    expect(w.map(x => x.level)).toEqual(expect.arrayContaining(['warning']));
    expect(w.filter(x => x.level === 'warning')).toHaveLength(3);
    expect(hasCritical(w)).toBe(false);
  });

  it('kiện từ 25kg trở lên bị phụ phí hàng nặng — hãng chưa có quy tắc riêng', () => {
    for (const carrier of ['Aramex', 'Chuyên tuyến', 'Hãng lạ']) {
      const heavy = (kg: string) => evaluatePackages(carrier, [pkg('30', '20', '15', kg)]).some(x => x.title.includes('quá nặng'));
      expect(heavy('24.9')).toBe(false);
      expect(heavy('25')).toBe(true);
    }
  });

  it('gợi ý khi quy đổi lớn hơn cân thực', () => {
    const w = evaluatePackages('UPS', [pkg('60', '50', '40', '5')]);
    expect(w.some(x => x.level === 'info')).toBe(true);
  });

  it('chỉ nêu phần vượt kèm mức tối đa, không ghi cân khi chỉ cạnh dài vượt', () => {
    const [w] = evaluatePackages('Chuyên tuyến', [pkg('256', '11', '11', '12')]);
    expect(w?.level).toBe('critical');
    expect(w?.detail).toContain('256cm vượt mức tối đa 220cm');
    expect(w?.detail).not.toContain('12kg');
    expect(evaluatePackages('Aramex', [pkg('30', '20', '20', '80')])[0]?.detail).toContain('80kg/kiện vượt mức tối đa 70kg');
  });

  it('hãng chưa khai dùng giới hạn mặc định', () => {
    expect(hasCritical(evaluatePackages('Hãng lạ', [pkg('210', '10', '10', '1')]))).toBe(true);
  });
});
