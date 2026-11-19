import { defaultValues, emptyInvoiceItem, emptyPackage, type CreateOrderValues } from '@/features/order-form';
import { shipperFromProfile, type CustomerProfile } from './shipper-profile';

/** Khung có nút "Làm mới" (khung người nhận có nút riêng trong ReceiverSection). */
export type ResetSection = 'shipper' | 'service' | 'packages' | 'invoice';

/** Cặp [đường dẫn trường, giá trị] — mảng đặt đúng tên field array ('packages', 'invoice.items') để bảng vẽ lại. */
export type ResetEntry = readonly [path: string, value: unknown];

/**
 * Giá trị trả về khi bấm "Làm mới" ở 1 khung (11/11/2026). Hàm thuần — có test.
 * - Người gửi: về trống rồi điền lại từ hồ sơ khách (như lúc mở form), chi nhánh trống.
 * - Hàng & dịch vụ: dịch vụ, hub, số tham chiếu, mô tả hàng; giữ nước đến (thuộc địa chỉ người nhận) và loại hàng.
 *   Chứng từ: số kiện / cân về mặc định; hàng hóa: số kiện / cân theo bảng kiện nên giữ.
 * - Chi tiết kiện: 1 dòng kiện trống, bỏ dịch vụ thêm; số kiện / cân bước 1 về mặc định theo.
 * - Invoice: về mặc định (GIFT · DDU · USD, 1 dòng hàng trống).
 */
export function sectionReset(section: ResetSection, values: CreateOrderValues, profile?: CustomerProfile | null): ResetEntry[] {
  const d = defaultValues();
  switch (section) {
    case 'shipper': {
      const shipper = { ...d.shipper, ...(profile ? shipperFromProfile(d.shipper, profile) : {}) };
      return Object.entries(shipper).map(([k, v]) => [`shipper.${k}`, v] as const);
    }
    case 'service':
      return [
        ['service.carrier', ''],
        ['service.hub', ''],
        ['service.reference', ''],
        ...Object.entries(d.goods).map(([k, v]) => [`goods.${k}`, v] as const),
        ...(values.shipment.type === 'DOC'
          ? ([['shipment.pieces', d.shipment.pieces], ['shipment.grossWeight', d.shipment.grossWeight]] as const)
          : [])
      ];
    case 'packages':
      return [
        ['packages', [emptyPackage()]],
        ['addons', []],
        ['shipment.pieces', d.shipment.pieces],
        ['shipment.grossWeight', d.shipment.grossWeight]
      ];
    case 'invoice':
      return [
        ['invoice.exportType', d.invoice.exportType],
        ['invoice.currency', d.invoice.currency],
        ['invoice.shippingFee', d.invoice.shippingFee],
        ['invoice.byVietAn', false],
        ['invoice.items', [emptyInvoiceItem()]]
      ];
  }
}

/** Form đã khác giá trị làm mới chưa — giống hệt thì bấm Làm mới không cần hỏi xác nhận. */
export function differsFrom(entries: readonly ResetEntry[], values: CreateOrderValues): boolean {
  return entries.some(([path, value]) => JSON.stringify(read(values, path)) !== JSON.stringify(value));
}

/** Form có gì khác form trống không (nút "Làm mới tất cả"); người gửi so với bản điền từ hồ sơ. */
export function formHasData(values: CreateOrderValues, profile?: CustomerProfile | null): boolean {
  const d = defaultValues();
  const shipper = sectionReset('shipper', values, profile);
  const rest = (Object.keys(d) as Array<keyof CreateOrderValues>).filter(k => k !== 'shipper');
  return differsFrom(shipper, values) || rest.some(k => JSON.stringify(values[k]) !== JSON.stringify(d[k]));
}

const read = (obj: unknown, path: string): unknown =>
  path.split('.').reduce<unknown>((o, k) => (o && typeof o === 'object' ? (o as Record<string, unknown>)[k] : undefined), obj);
