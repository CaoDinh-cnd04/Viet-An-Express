import { useState } from 'react';
import { useFormContext, useWatch } from 'react-hook-form';
import { isPerPackageInvoice } from '@/shared/config/domain';
import { useI18n } from '@/shared/i18n';
import { Icon } from '@/shared/ui';
import { invoicePackageCount, writeInvoiceItems } from '@/features/order-form';
import type { CreateOrderValues, InvoiceItemValues } from '@/features/order-form';
import { CUTOFF_SCHEDULE_URL } from '../constants';
import { HsLookupDialog } from './HsLookupDialog';
import { InvoiceToolbar } from './InvoiceToolbar';
import styles from './QuickLookup.module.css';

/**
 * Khung "Tiện ích" cạnh form tạo đơn:
 * - Lịch cutoff Việt An (đầu khung): mở Google Sheet ở tab mới (18/11/2026).
 * - Tra mã HS: mở popup tra mã theo nước nhập khẩu (US / UK / AU).
 * - Khai invoice: thư viện mặt hàng, chép invoice cũ, nhập từ Excel (kèm tải file mẫu) — thêm thẳng vào bảng Invoice.
 */
export function QuickLookup() {
  const { t } = useI18n();
  const { getValues, setValue } = useFormContext<CreateOrderValues>();
  const isDoc = useWatch<CreateOrderValues, 'shipment.type'>({ name: 'shipment.type' }) === 'DOC';
  const [hsOpen, setHsOpen] = useState(false);
  const [hub, packages = [], pieces] = useWatch<CreateOrderValues, ['service.hub', 'packages', 'shipment.pieces']>({ name: ['service.hub', 'packages', 'shipment.pieces'] });
  // Tuyến khai invoice riêng từng kiện: chọn kiện nhận mặt hàng thêm từ thư viện / invoice cũ / Excel.
  const perPackage = !isDoc && isPerPackageInvoice(hub);
  const count = invoicePackageCount(pieces, packages);
  const [target, setTarget] = useState(1);
  const pkg = Math.min(Math.max(1, target), Math.max(1, count));

  /** Thêm / thay dòng hàng của bảng Invoice (bảng Invoice dùng useFieldArray cùng tên nên tự cập nhật). */
  const writeItems = (list: InvoiceItemValues[], mode: 'append' | 'replace') => {
    // Thay dòng trống sẵn có thay vì để lại dòng rỗng phía trên; invoice từng kiện: chỉ ghi vào kiện đang chọn.
    setValue('invoice.items', writeInvoiceItems(getValues('invoice.items') ?? [], list, mode, perPackage ? pkg : undefined), { shouldDirty: true });
  };

  return (
    <section className={styles.box} aria-label={t('Tiện ích')}>
      <div className={styles.title}>{t('Tiện ích')}</div>

      {/* Gọn: mỗi công cụ 1 dòng icon + tên; mô tả ở chú thích khi rê chuột */}
      {/* Lịch cutoff đầu khung (người dùng 18/11/2026): 1 dòng như các công cụ khai invoice, mở Google Sheet ở tab mới */}
      <a className={styles.action} href={CUTOFF_SCHEDULE_URL} target="_blank" rel="noopener noreferrer" title={t('Giờ chốt nhận hàng theo tuyến')}>
        <Icon name="calendar" size={15} />
        <span><b>{t('Lịch cutoff Việt An')}</b></span>
      </a>
      <button type="button" className={styles.hsButton} onClick={() => setHsOpen(true)} title={t('Theo nước nhập khẩu: Mỹ, Anh, Úc')}>
        <Icon name="search" size={16} />
        <span><b>{t('Tra mã HS')}</b></span>
      </button>

      {perPackage && count > 1 && (
        <label className={styles.target}>
          <span>{t('Thêm vào')}</span>
          <select value={pkg} onChange={e => setTarget(Number(e.target.value))}>
            {Array.from({ length: count }, (_, i) => (
              <option key={i + 1} value={i + 1}>{t('Invoice kiện {n}/{count}', { n: i + 1, count })}</option>
            ))}
          </select>
        </label>
      )}
      {isDoc ? <p className={styles.hint}>{t('Đơn chứng từ (DOC) không cần khai invoice.')}</p> : <InvoiceToolbar onItems={writeItems} />}

      {/* Gợi ý nhanh cuối cột */}
      <div className={styles.tip}>
        <Icon name="help" size={15} />
        <b>{t('Gửi hàng nhanh hơn')}</b>
        <span>{t('Chọn người nhận từ Sổ địa chỉ để tự động điền thông tin.')}</span>
      </div>

      <HsLookupDialog open={hsOpen} onClose={() => setHsOpen(false)} />
    </section>
  );
}
