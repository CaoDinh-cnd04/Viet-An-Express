import { useRef, useState } from 'react';
import { getErrorMessage } from '@/shared/api/http';
import { useI18n } from '@/shared/i18n';
import { readFileAsText } from '@/shared/lib/files';
import { Button, useToast } from '@/shared/ui';
import type { InvoiceItemValues } from '@/features/order-form';
import { importInvoiceFile, INVOICE_TEMPLATE_URL } from '../api';
import { parseInvoiceCsv } from '../lib/invoice-import';
import styles from './form.module.css';

/**
 * Nhập invoice từ file Excel (mẫu Mau_Import_Invoice.xlsx, đọc ở backend; vẫn nhận .csv mẫu cũ) + tải file mẫu.
 * Từ 20/11/2026 nằm cùng hàng nút "Dán từ Excel" dưới bảng mặt hàng (trước ở khung Tiện ích bên phải).
 */
export function InvoiceExcelImport({ onItems }: { onItems: (items: InvoiceItemValues[]) => void }) {
  const toast = useToast();
  const { t } = useI18n();
  const fileRef = useRef<HTMLInputElement>(null);
  const [importing, setImporting] = useState(false);

  // Excel (.xlsx) theo file mẫu: đọc ở backend; .csv (mẫu cũ) đọc ngay trên trình duyệt
  const importFile = async (file: File | undefined) => {
    if (!file) return;
    if (!/\.(xlsx|csv)$/i.test(file.name)) return toast.show('Chỉ nhận file Excel (.xlsx) theo mẫu hoặc .csv', 'error');
    let items: InvoiceItemValues[];
    let skipped: string[];
    if (/\.csv$/i.test(file.name)) ({ items, skipped } = parseInvoiceCsv(await readFileAsText(file)));
    else {
      setImporting(true);
      try {
        ({ items, skipped } = await importInvoiceFile(file));
      } catch (e) {
        return toast.show(getErrorMessage(e, 'Không đọc được file Excel'), 'error');
      } finally {
        setImporting(false);
      }
    }
    if (items.length) onItems(items);
    const added = t('Đã thêm {n} mặt hàng vào Invoice', { n: items.length });
    const errors = skipped.length
      ? t(', bỏ qua {n} dòng lỗi ({list})', { n: skipped.length, list: skipped.slice(0, 2).map(s => t(s)).join('; ') + (skipped.length > 2 ? '…' : '') })
      : '';
    toast.show(added + errors, items.length ? 'success' : 'error');
  };

  return (
    <>
      <Button size="sm" onClick={() => fileRef.current?.click()} disabled={importing} title={t('File Excel theo mẫu, tối đa 49 mặt hàng')}>
        {t(importing ? 'Đang đọc file…' : 'Nhập từ Excel')}
      </Button>
      <a className={styles.templateLink} href={INVOICE_TEMPLATE_URL} download="Mau_Import_Invoice.xlsx">{t('Tải mẫu Excel')}</a>
      <input ref={fileRef} type="file" accept=".xlsx,.csv,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet,text/csv" className="visually-hidden" tabIndex={-1} onChange={e => { void importFile(e.target.files?.[0]); e.target.value = ''; }} />
    </>
  );
}
