import { fill } from '@/shared/i18n';
import type { PackageValues } from '@/features/order-form';
import { summarizePackages, toNumber } from '@/features/order-form';

export interface CarrierLimit {
  /** Cạnh dài tối đa trước khi bị phụ phí quá khổ (cm) */
  maxSide: number;
  /** Tổng 3 cạnh tối đa (cm) */
  maxSum: number;
  /** Kiện từ mức cân này trở lên (≥, kg) bị phụ phí hàng nặng */
  heavyWeight: number;
  /** Vượt mức này hãng không nhận (cm / kg) */
  nonSide: number;
  nonWeight: number;
}

/** Kiện nặng từ 25kg trở lên bị phụ thu phí xử lý hàng nặng — các hãng chưa có quy tắc riêng (trừ SEA; DHL / FedEx / UPS theo CARRIER_RULES). */
export const HEAVY_PIECE_KG = 25;

/**
 * Giới hạn kích thước / cân nặng theo hãng — lấy theo quy định của Việt An
 * (đề xuất endpoint GET /services/limits — docs/API_CONTRACT.md §3). Khi backend có API, thay bằng dữ liệu API.
 */
export const CARRIER_LIMITS: Record<string, CarrierLimit> = {
  _default: { maxSide: 120, maxSum: 300, heavyWeight: HEAVY_PIECE_KG, nonSide: 200, nonWeight: 100 },
  Aramex: { maxSide: 120, maxSum: 300, heavyWeight: HEAVY_PIECE_KG, nonSide: 150, nonWeight: 70 },
  'Chuyên tuyến': { maxSide: 150, maxSum: 330, heavyWeight: HEAVY_PIECE_KG, nonSide: 220, nonWeight: 120 },
  Ecommerce: { maxSide: 100, maxSum: 250, heavyWeight: HEAVY_PIECE_KG, nonSide: 150, nonWeight: 50 },
  SEA: { maxSide: 300, maxSum: 600, heavyWeight: 1000, nonSide: 600, nonWeight: 2000 }
};

export type WarningLevel = 'critical' | 'warning' | 'info';

export interface PackageWarning {
  level: WarningLevel;
  title: string;
  detail: string;
}

const fmt = (n: number) => String(Math.round(n * 10) / 10);

/** Số đo 1 kiện để so quy tắc hãng: cạnh dài nhất, cạnh thứ hai, chiều dài + chu vi (L + 2W + 2H), cân thực, cân quy đổi (÷ 5000). */
export interface PieceSize {
  longest: number;
  second: number;
  girth: number;
  kg: number;
  volKg: number;
}

export function pieceSize(d: number, w: number, h: number, kg: number): PieceSize {
  const [a = 0, b = 0, c = 0] = [d, w, h].sort((x, y) => y - x);
  return { longest: a, second: b, girth: a + 2 * b + 2 * c, kg, volKg: (d * w * h) / 5000 };
}

/** 1 quy tắc phụ phí / giới hạn của hãng; nhiều quy tắc cùng mức thì chỉ báo quy tắc đầu tiên khớp (hãng chỉ thu mức cao nhất). */
interface PieceRule {
  level: 'critical' | 'warning';
  when: (m: PieceSize) => boolean;
  title: string;
  detail: string;
}

const n = (v: number) => String(Math.round(v * 10) / 10);
const vars = (m: PieceSize) => ({ longest: n(m.longest), second: n(m.second), girth: n(m.girth), kg: n(m.kg), vol: n(m.volKg) });

/**
 * Quy tắc phụ phí theo bảng cước 2026 của hãng (23/11/2026, người dùng: lấy quy tắc hãng đưa ra) — xếp từ mức nặng nhất, khớp quy tắc
 * đầu tiên thì dừng (hãng chỉ thu phụ phí cao nhất; DHL không thu quá khổ khi đã thu quá cân).
 * - DHL Express: Overweight Piece — cân thực hoặc quy đổi > 70 kg/kiện; Oversize Piece — cạnh dài nhất > 100 cm hoặc cạnh thứ hai > 80 cm;
 *   Non-Conveyable Piece — cân thực 25–70 kg (kiện không đóng thùng carton, bọc màng co, hình tròn… cũng bị nhưng form không biết).
 * - FedEx quốc tế: không nhận (Unauthorized Package) — > 68 kg, cạnh dài > 274 cm hoặc L + chu vi > 419 cm; Oversize — cạnh dài > 243 cm
 *   hoặc L + chu vi > 330 cm; Additional Handling — > 25 kg, cạnh dài > 121 cm, cạnh thứ hai > 76 cm hoặc L + chu vi > 266 cm.
 * - UPS quốc tế: vượt giới hạn tối đa — > 70 kg, cạnh dài > 274 cm hoặc L + chu vi > 400 cm; Large Package — L + chu vi > 300 cm
 *   (tính tối thiểu 40 kg); Additional Handling — > 25 kg, cạnh dài > 122 cm hoặc cạnh thứ hai > 76 cm.
 */
const CARRIER_RULES: Record<string, ReadonlyArray<PieceRule>> = {
  DHL: [
    {
      level: 'warning',
      when: m => m.kg > 70 || m.volKg > 70,
      title: 'Kiện {i}: quá cân (DHL)',
      detail: 'Cân {kg}kg, quy đổi {vol}kg — trên 70kg/kiện bị phụ phí Overweight Piece của DHL.'
    },
    {
      level: 'warning',
      when: m => m.longest > 100 || m.second > 80,
      title: 'Kiện {i}: quá khổ (DHL)',
      detail: 'Cạnh dài nhất {longest}cm, cạnh thứ hai {second}cm — trên 100cm / 80cm bị phụ phí Oversize Piece của DHL.'
    },
    {
      level: 'warning',
      when: m => m.kg >= 25,
      title: 'Kiện {i}: hàng nặng (DHL)',
      detail: 'Cân {kg}kg — kiện từ 25kg đến 70kg bị phụ phí Non-Conveyable Piece của DHL.'
    }
  ],
  Fedex: [
    {
      level: 'critical',
      when: m => m.kg > 68 || m.longest > 274 || m.girth > 419,
      title: 'Kiện {i}: vượt giới hạn nhận của FedEx',
      detail: 'Cân {kg}kg, cạnh dài {longest}cm, dài + chu vi {girth}cm — FedEx nhận tối đa 68kg, 274cm, 419cm. Sẽ bị phụ thu thêm phí của hãng.'
    },
    {
      level: 'warning',
      when: m => m.longest > 243 || m.girth > 330,
      title: 'Kiện {i}: quá khổ (FedEx)',
      detail: 'Cạnh dài {longest}cm, dài + chu vi {girth}cm — trên 243cm / 330cm bị phụ phí Oversize của FedEx.'
    },
    {
      level: 'warning',
      when: m => m.kg > 25 || m.longest > 121 || m.second > 76 || m.girth > 266,
      title: 'Kiện {i}: phụ phí xử lý đặc biệt (FedEx)',
      detail: 'Cân {kg}kg, cạnh dài {longest}cm, cạnh thứ hai {second}cm, dài + chu vi {girth}cm — trên 25kg / 121cm / 76cm / 266cm bị phụ phí Additional Handling của FedEx.'
    }
  ],
  UPS: [
    {
      level: 'critical',
      when: m => m.kg > 70 || m.longest > 274 || m.girth > 400,
      title: 'Kiện {i}: vượt giới hạn nhận của UPS',
      detail: 'Cân {kg}kg, cạnh dài {longest}cm, dài + chu vi {girth}cm — UPS nhận tối đa 70kg, 274cm, 400cm. Sẽ bị phụ thu thêm phí của hãng.'
    },
    {
      level: 'warning',
      when: m => m.girth > 300,
      title: 'Kiện {i}: kiện lớn (UPS)',
      detail: 'Dài + chu vi {girth}cm > 300cm — phụ phí Large Package của UPS, tính tối thiểu 40kg/kiện.'
    },
    {
      level: 'warning',
      when: m => m.kg > 25 || m.longest > 122 || m.second > 76,
      title: 'Kiện {i}: phụ phí xử lý đặc biệt (UPS)',
      detail: 'Cân {kg}kg, cạnh dài {longest}cm, cạnh thứ hai {second}cm — trên 25kg / 122cm / 76cm bị phụ phí Additional Handling của UPS.'
    }
  ]
};

/** Cảnh báo quá khổ / quá tải cho từng dòng kiện + gợi ý khi cước tính theo quy đổi. */
export function evaluatePackages(carrier: string, packages: ReadonlyArray<PackageValues>): PackageWarning[] {
  const limit = CARRIER_LIMITS[carrier] ?? CARRIER_LIMITS._default!;
  const rules = CARRIER_RULES[carrier];
  const out: PackageWarning[] = [];

  // Câu có {biến}: tiếng Việt điền số ở đây, giao diện dịch theo mẫu câu (xem shared/i18n).
  packages.forEach((p, idx) => {
    const [d, w, h, g] = [toNumber(p.length), toNumber(p.width), toNumber(p.height), toNumber(p.weight)];
    if (!d && !w && !h && !g) return;
    const longest = Math.max(d, w, h);
    const sum = d + w + h;
    const i = idx + 1;

    // DHL / FedEx / UPS: quy tắc chính thức của hãng (CARRIER_RULES).
    if (rules) {
      const m = pieceSize(d, w, h, g);
      const hit = rules.find(r => r.when(m));
      if (hit) out.push({ level: hit.level, title: fill(hit.title, { i }), detail: fill(hit.detail, vars(m)) });
      return;
    }

    const overSide = longest > limit.nonSide;
    const overWeight = g > limit.nonWeight;
    if (overSide || overWeight) {
      // Chỉ nêu đúng phần vượt kèm mức tối đa (16/11/2026: trước ghi cả cân 12kg như thể cũng vượt, và gợi ý "Chuyên tuyến" khi đang chọn Chuyên tuyến).
      const vars = { side: fmt(longest), maxSide: limit.nonSide, kg: fmt(g), maxKg: limit.nonWeight };
      out.push({
        level: 'critical',
        title: carrier ? fill('Kiện {i}: vượt giới hạn nhận của {carrier}', { i, carrier }) : fill('Kiện {i}: vượt giới hạn nhận của hãng', { i }),
        // Không chặn tạo / in bill (16/11/2026) — chỉ báo hãng sẽ phụ thu.
        detail: overSide && overWeight
          ? fill('Cạnh dài {side}cm > {maxSide}cm và cân {kg}kg > {maxKg}kg — vượt mức hãng nhận. Sẽ bị phụ thu thêm phí của hãng.', vars)
          : overSide
            ? fill('Cạnh dài {side}cm vượt mức tối đa {maxSide}cm. Sẽ bị phụ thu thêm phí của hãng.', vars)
            : fill('Cân {kg}kg/kiện vượt mức tối đa {maxKg}kg. Sẽ bị phụ thu thêm phí của hãng.', vars)
      });
      return;
    }
    if (longest > limit.maxSide) {
      out.push({
        level: 'warning',
        title: fill('Kiện {i}: hàng quá khổ', { i }),
        detail: fill('Cạnh dài {side}cm > {max}cm — có thể bị phụ phí hàng cồng kềnh.', { side: fmt(longest), max: limit.maxSide })
      });
    }
    if (sum > limit.maxSum) {
      out.push({
        level: 'warning',
        title: fill('Kiện {i}: tổng kích thước lớn', { i }),
        detail: fill('D+R+C = {sum}cm > {max}cm — có thể bị phụ phí quá khổ.', { sum: fmt(sum), max: limit.maxSum })
      });
    }
    if (g >= limit.heavyWeight) {
      out.push({
        level: 'warning',
        title: fill('Kiện {i}: quá nặng', { i }),
        detail: fill('Cân {kg}kg ≥ {max}kg/kiện — phụ phí xử lý hàng nặng.', { kg: fmt(g), max: limit.heavyWeight })
      });
    }
  });

  const s = summarizePackages(packages, carrier);
  if (s.grossWeight > 0 && s.volumetricWeight > s.grossWeight + 0.01) {
    out.push({
      level: 'info',
      title: 'Cước tính theo trọng lượng quy đổi',
      detail: fill('Quy đổi {vol}kg > cân thực {kg}kg. Đóng gói gọn hơn để giảm cước.', { vol: fmt(s.volumetricWeight), kg: fmt(s.grossWeight) })
    });
  }
  return out;
}

export const hasCritical = (warnings: ReadonlyArray<PackageWarning>) => warnings.some(w => w.level === 'critical');
