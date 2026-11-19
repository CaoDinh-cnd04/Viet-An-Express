import { defaultValues, emptyInvoiceItem, emptyPackage, exportTypeFromSaved, type CreateOrderValues, MULTI_CATEGORY } from '@/features/order-form';
import { sanitizePhone } from '@/shared/lib/phone';

const packagingNames: Record<string, string> = { CARTON: 'Thùng carton', CTN: 'Thùng carton', BOX: 'Thùng carton', BAG: 'Bao / túi', PALLET: 'Pallet', 'WOODEN CASE': 'Kiện gỗ' };

const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

/**
 * Làm sạch liên hệ đọc từ đơn cũ / đơn nháp (dbo.MaVanDon có dữ liệu cũ như email "=", SĐT lẫn chữ):
 * email sai → bỏ trống (ô không bắt buộc), SĐT → bỏ ký tự lạ. Tránh form báo lỗi ở ô khách không để ý.
 */
export function cleanLoadedContacts(v: CreateOrderValues): CreateOrderValues {
  const email = (s: string | undefined) => (EMAIL.test((s ?? '').trim()) ? (s ?? '').trim() : '');
  return {
    ...v,
    shipper: { ...v.shipper, email: email(v.shipper.email), tel: sanitizePhone(v.shipper.tel ?? '').trim() },
    receiver: { ...v.receiver, email: email(v.receiver.email), tel: sanitizePhone(v.receiver.tel ?? '').trim() }
  };
}

/** Copy all form fields into independent objects; source IDs/status never become a draft ID. */
export function copyOrderValues(payload: Partial<CreateOrderValues>): CreateOrderValues {
  const p = structuredClone(payload);
  const base = defaultValues();
  return {
    shipper: { ...base.shipper, ...p.shipper },
    receiver: { ...base.receiver, ...p.receiver },
    service: { ...base.service, ...p.service },
    shipment: { ...base.shipment, ...p.shipment },
    goods: { ...base.goods, ...p.goods, multi: p.goods?.multi ?? base.goods.multi },
    packages: Array.isArray(p.packages) ? p.packages.map(row => {
      const code = (row as typeof row & { type?: string }).type ?? '';
      return { ...emptyPackage(), ...row, packaging: row.packaging || packagingNames[code.toUpperCase()] || code || 'Thùng carton',
        category: row.category || MULTI_CATEGORY, description: row.description || (row.category ? '' : p.goods?.description ?? '') };
    }) : base.packages,
    addons: Array.isArray(p.addons) ? p.addons : base.addons,
    invoice: {
      ...base.invoice, ...p.invoice,
      // Nội dung "khác" đã lưu (vd "Personal effects") → chọn "khác" + điền ô nội dung.
      ...savedExportType(p.invoice?.exportType, p.invoice?.exportOther),
      byVietAn: loadedByVietAn(p),
      items: Array.isArray(p.invoice?.items) && p.invoice.items.length ? p.invoice.items.map(row => ({ ...emptyInvoiceItem(), ...row })) : base.invoice.items
    }
  };
}

/** Hình thức xuất khẩu đã lưu → ô chọn (+ ô "khác" khi có nội dung riêng); không có thì không đụng giá trị. */
function savedExportType(saved: string | undefined, savedOther: string | undefined): Partial<CreateOrderValues['invoice']> {
  if (saved === undefined) return {};
  const { exportType, exportOther } = exportTypeFromSaved(saved, savedOther);
  return exportOther ? { exportType, exportOther } : { exportType };
}

/**
 * Chép đơn cũ để tạo đơn mới (12/11/2026): khung "Chi tiết kiện hàng" để trống như đơn mới — 1 dòng kiện trống (SL 1, thùng carton),
 * số kiện 1, không cân; hàng gửi lần này khai lại từ đầu. Người gửi, người nhận, dịch vụ, invoice vẫn chép.
 * Mở lại đơn nháp không dùng hàm này. Hàm thuần — có test.
 */
export function withFreshPackages(v: CreateOrderValues): CreateOrderValues {
  const base = defaultValues();
  return {
    ...v,
    shipment: { ...v.shipment, pieces: base.shipment.pieces, grossWeight: base.shipment.grossWeight },
    packages: base.packages
  };
}

/**
 * "Nhân viên Việt An khai hộ invoice" không có cột lưu trong MaVanDon: đơn hàng hóa mở lại / chép mà không có dòng invoice nào
 * (lưu khi đã tích ô này, hoặc chưa khai) thì tự tích lại; bản lưu tạm trên máy giữ đúng giá trị đã chọn. Hàm thuần — có test.
 */
export function loadedByVietAn(p: Partial<CreateOrderValues>): boolean {
  if (typeof p.invoice?.byVietAn === 'boolean') return p.invoice.byVietAn;
  return (p.shipment?.type ?? 'PACK') === 'PACK' && Array.isArray(p.invoice?.items) && p.invoice.items.length === 0;
}
