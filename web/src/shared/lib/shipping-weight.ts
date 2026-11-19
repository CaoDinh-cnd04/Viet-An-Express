/** Kilograms / centimetres. Keep in sync with backend Domain/ShippingRules.cs. */
export const VOLUME_DIVISOR = 5000;
/** Cân quy đổi TỪNG KIỆN làm tròn LÊN bậc 0,5 kg (CS chốt 09/11/2026): 1,1 / 1,2 → 1,5; 1,6 → 2. Ecommerce theo bậc riêng (ecomRoundUp). */
export const VOLUME_STEP = 0.5;
/** Ecommerce (12/11/2026, theo bảng giá theo gram): dưới 1 kg làm tròn lên bậc 0,05 kg, từ 1 kg trở lên bậc 0,1 kg. */
export const ECOM_STEP_UNDER_1KG = 0.05;
export const ECOM_STEP_FROM_1KG = 0.1;
export type WeightService = string | { carrier?: string; hub?: string };
export interface WeightRule {
  /** half = kích thước làm tròn lên bậc 0,5 cm (CS chốt 09/11/2026); none = giữ số lẻ (Ecommerce). */
  dimension: 'none' | 'half';
  pieceStep: number;
  /** Ecommerce: bậc làm tròn từng kiện theo mức cân (ecomRoundUp) thay cho pieceStep cố định. */
  ecomTiers?: boolean;
  shipmentStep: number;
  threshold?: number;
  aboveStep?: number;
  label: string;
}
export function weightRule(service: WeightService = ''): WeightRule {
  const name = (typeof service === 'string' ? service : `${service.carrier ?? ''} ${service.hub ?? ''}`).trim().toLowerCase();
  if (/^ups\b/.test(name)) return { dimension: 'half', pieceStep: name.includes('expedited') ? 1 : 0.5, shipmentStep: 0, label: name.includes('expedited') ? 'UPS Expedited: từng kiện làm tròn lên 1 kg' : 'UPS Express: từng kiện làm tròn lên 0,5 kg' };
  if (/^dhl\b/.test(name)) return { dimension: 'half', pieceStep: 0.5, shipmentStep: 0.5, threshold: 30, aboveStep: 1, label: 'DHL: từng kiện lên 0,5 kg; tổng trên 30 kg lên 1 kg' };
  // Ecommerce (12/11/2026): từng kiện dưới 1 kg làm tròn lên 0,05 kg (0,21 → 0,25; 0,66 → 0,7), từ 1 kg lên 0,1 kg (1,11 → 1,2); kích thước giữ số lẻ.
  if (/^ecommerce\b/.test(name)) return { dimension: 'none', pieceStep: ECOM_STEP_UNDER_1KG, ecomTiers: true, shipmentStep: 0, label: 'Ecommerce: từng kiện dưới 1 kg làm tròn lên 0,05 kg, từ 1 kg lên 0,1 kg' };
  if (/^fedex\b/.test(name)) return { dimension: 'half', pieceStep: 0.5, shipmentStep: 0.5, threshold: name.includes('ficp') ? 32.5 : 20.5, aboveStep: 1, label: name.includes('ficp') ? 'FedEx FICP: từng kiện lên 0,5 kg; tổng đến 32,5 kg lên 0,5 kg; trên mức này lên 1 kg' : 'FedEx: từng kiện lên 0,5 kg; tổng đến 20,5 kg lên 0,5 kg; trên mức này lên 1 kg' };
  // Mặc định (Chuyên tuyến, Aramex, SEA, chưa chọn hãng): từng kiện lấy cân lớn hơn, làm tròn lên 0,5 kg rồi nhân số kiện (CS chốt 09/11/2026).
  return { dimension: 'half', pieceStep: 0.5, shipmentStep: 0.5, label: 'Cân tính cước = cân lớn hơn của từng kiện, làm tròn lên 0,5 kg' };
}
export const roundWeight = (n: number) => Math.round((n + Number.EPSILON) * 100) / 100;
const positive = (n: number) => Number.isFinite(n) && n > 0 ? n : 0;
export function roundUpWeight(kg: number, step: number): number {
  // Do not round to 2 decimals before ceiling (e.g. 1.5001 must become 2, not 1.5).
  // Làm tròn 2 số lẻ SAU khi lấy trần: bậc 0,01 → 85 × 0,01 = 0,8500000000000001 trong số thực.
  return step > 0 ? roundWeight(Math.ceil(positive(kg) / step - 1e-10) * step) : positive(kg);
}
/** Ecommerce: dưới 1 kg lên bậc 0,05 kg, từ 1 kg trở lên bậc 0,1 kg (0,96 → 1; 1 giữ 1; 1,56 → 1,6). */
export function ecomRoundUp(kg: number): number {
  const under = roundUpWeight(kg, ECOM_STEP_UNDER_1KG);
  return under < 1 ? under : roundUpWeight(kg, ECOM_STEP_FROM_1KG);
}
/** Cân tính cước 1 kiện theo hãng. */
const pieceRoundUp = (kg: number, rule: WeightRule) => (rule.ecomTiers ? ecomRoundUp(kg) : roundUpWeight(kg, rule.pieceStep));
/** Cân quy đổi 1 kiện: bậc 0,5 kg; Ecommerce theo bậc của nó. */
const volumeRoundUp = (kg: number, rule: WeightRule) =>
  rule.ecomTiers ? ecomRoundUp(kg) : roundUpWeight(kg, rule.pieceStep > 0 && rule.pieceStep < VOLUME_STEP ? rule.pieceStep : rule.pieceStep > 0 ? VOLUME_STEP : 0);
export function weightDimension(cm: number, rule: WeightRule): number {
  return rule.dimension === 'half' ? roundUpWeight(cm, 0.5) : positive(cm);
}
export interface WeightPiece { qty: number; length: number; width: number; height: number; weightKg: number }
export function packageWeights(p: WeightPiece, rule: WeightRule) {
  const qty = Math.max(0, Math.trunc(positive(p.qty)));
  const volumePerPiece = weightDimension(p.length, rule) * weightDimension(p.width, rule) * weightDimension(p.height, rule) / VOLUME_DIVISOR;
  // Làm tròn từng kiện rồi nhân số kiện: 1,2 → 1,5 × 3 = 4,5; Ecommerce 0,21 → 0,25 × 2 = 0,5.
  return { gross: positive(p.weightKg) * qty, volume: roundWeight(volumeRoundUp(volumePerPiece, rule) * qty),
    chargeable: roundWeight(pieceRoundUp(Math.max(positive(p.weightKg), volumePerPiece), rule) * qty) };
}
export function shipmentWeight(kg: number, rule: WeightRule): number {
  const step = rule.threshold !== undefined && kg > rule.threshold ? rule.aboveStep ?? rule.shipmentStep : rule.shipmentStep;
  return roundWeight(roundUpWeight(kg, step));
}
