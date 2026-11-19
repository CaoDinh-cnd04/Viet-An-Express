import { describe, expect, it } from 'vitest';
import { ecomRoundUp, packageWeights, shipmentWeight, weightDimension, weightRule } from './shipping-weight';

describe('carrier billable weights', () => {
  it.each([
    ['DHL', 30, 30], ['DHL', 30.1, 31], ['DHL', 31.5, 32],
    ['Fedex - VN', 20.1, 20.5], ['Fedex - VN', 20.51, 21],
    ['Fedex - SIN 3 (FICP)', 31.1, 31.5], ['Fedex - SIN 3 (FICP)', 32.51, 33]
  ])('%s total %s -> %s', (service, total, expected) => {
    expect(shipmentWeight(total, weightRule(service))).toBe(expected);
  });
  it('rounds dimensions up to 0.5 cm for every carrier', () => {
    // Quy đổi từng kiện làm tròn lên 0,5 kg rồi nhân số kiện.
    const p = { qty: 10, length: 20.1, width: 20.5, height: 20.9, weightKg: 1 };
    expect(packageWeights(p, weightRule('UPS')).volume).toBe(20); // 20,5 × 20,5 × 21 / 5000 = 1,765 → 2 × 10
    expect(packageWeights(p, weightRule('Fedex')).volume).toBe(20); // 20,5 × 20,5 × 21 / 5000 = 1,765 → 2 × 10
    expect(packageWeights(p, weightRule('DHL')).volume).toBe(20); // 20,5 × 20,5 × 21 / 5000 = 1,765 → 2 × 10
  });
  it.each(['', 'Chuyên tuyến', 'Aramex', 'SEA', 'Fedex', 'UPS', 'DHL'])('%s làm tròn từng kiện rồi nhân', service => {
    const p = { qty: 3, length: 30, width: 20, height: 10, weightKg: 1 };
    const w = packageWeights(p, weightRule(service));
    expect(w.chargeable).toBe(4.5); // 1,2 → 1,5 × 3
    expect(w.volume).toBe(4.5);
  });
  it('kích thước 30,2 tính thành 30,5, Ecommerce giữ nguyên', () => {
    expect(weightDimension(30.2, weightRule('Chuyên tuyến'))).toBe(30.5);
    expect(weightDimension(30.5, weightRule('UPS'))).toBe(30.5);
    expect(weightDimension(30.2, weightRule('Ecommerce'))).toBe(30.2);
  });
  it.each([
    [0.21, 0.25], [0.66, 0.7], [0.25, 0.25], [0.03, 0.05], [0.8445, 0.85], [0.951, 1], [0.96, 1],
    [1, 1], [1.11, 1.2], [1.56, 1.6], [1.6, 1.6], [1.901, 2], [2.04, 2.1]
  ])('Ecommerce: %s kg → %s kg (dưới 1 kg bậc 0,05; từ 1 kg bậc 0,1)', (kg, expected) => {
    expect(ecomRoundUp(kg)).toBe(expected);
  });
  it('Ecommerce làm tròn từng kiện rồi nhân số kiện, cả cân quy đổi', () => {
    const rule = weightRule({ carrier: 'Ecommerce', hub: 'SING POST' });
    const w = packageWeights({ qty: 1, length: 19, width: 10, height: 9, weightKg: 0.25 }, rule);
    expect(w.chargeable).toBe(0.35); // 0,342 → 0,35
    expect(w.volume).toBe(0.35);
    expect(packageWeights({ qty: 2, length: 0, width: 0, height: 0, weightKg: 0.21 }, rule).chargeable).toBe(0.5); // 0,25 × 2
    expect(packageWeights({ qty: 3, length: 0, width: 0, height: 0, weightKg: 1.11 }, rule).chargeable).toBe(3.6); // 1,2 × 3
    expect(shipmentWeight(0.35, rule)).toBe(0.35);
  });
});
