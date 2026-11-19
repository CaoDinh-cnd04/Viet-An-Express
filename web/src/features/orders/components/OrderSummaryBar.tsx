import { useRef, useState } from 'react';
import { useI18n } from '@/shared/i18n';
import { cx } from '@/shared/lib/cx';
import { Button, DropdownMenu, Icon } from '@/shared/ui';
import { billA4Doc, type BillA4Variant, PAGE_SIZES, PRINT_DOCUMENTS } from '../constants';
import type { PrintDoc } from '../mutations';
import type { ExportScope } from '../types';
import styles from './OrderSummaryBar.module.css';

/** In: đơn đã tick hoặc cả trang đang xem. */
export type PrintScope = 'selected' | 'page';

interface OrderSummaryBarProps {
  selectedCount: number;
  /** Số đơn trên trang đang xem (= số dòng / trang, trang cuối có thể ít hơn). */
  pageCount: number;
  /** Tổng số đơn khớp bộ lọc. */
  total: number;
  /** In đơn đã chọn / cả trang với 1 hoặc nhiều loại chứng từ (Bill A4 / Invoice / CVCK / nhãn A6) trong 1 lần. */
  onBulkPrint: (docs: readonly PrintDoc[], scope: PrintScope) => void;
  onExport: (scope: ExportScope) => void;
  /** Đang tạo file bảng kê. */
  exporting?: boolean;
}

/** Ô con dưới "In vận đơn (Bill A4)" — không tick ô nào = in đủ 3 liên + shipping mark. */
const BILL_A4_SUB_OPTIONS: readonly { variant: BillA4Variant; label: string; hint: string }[] = [
  { variant: 'no-shipper', label: 'Bỏ liên 1', hint: 'Chỉ in liên 2-3 + shipping mark' },
  { variant: 'slips-only', label: 'Chỉ liên 2-3', hint: 'Chỉ in liên 2-3, bỏ liên 1 và shipping mark' }
];

/** Số dòng / trang — đặt ở chân bảng đơn. */
export function PageSizeSelect({ value, onChange }: { value: number; onChange: (size: number) => void }) {
  const { t } = useI18n();
  return (
    <label className={styles.pageSize}>
      {t('Hiển thị')}
      <select value={value} onChange={e => onChange(Number(e.target.value))}>
        {PAGE_SIZES.map(n => <option key={n} value={n}>{n}</option>)}
      </select>
    </label>
  );
}

/** Thao tác trên các đơn: in nhiều đơn (chọn loại chứng từ), xuất bảng kê — đặt cuối hàng bộ lọc; nút không khung, icon + chữ màu. */
export function OrderSummaryBar(p: OrderSummaryBarProps) {
  return (
    <div className={styles.bar}>
      <div className={styles.actions}>
        <BulkPrintMenu selectedCount={p.selectedCount} pageCount={p.pageCount} onPrint={p.onBulkPrint} />
        <ExportMenu pageCount={p.pageCount} total={p.total} onExport={p.onExport} exporting={p.exporting} />
      </div>
    </div>
  );
}

/**
 * Nút "In bill" (in nhiều đơn): chọn in đơn đã tick hay cả trang đang xem (20 / 50 / 100 đơn theo số dòng / trang),
 * tick các loại chứng từ rồi bấm In — nhiều loại in chung 1 lần.
 */
function BulkPrintMenu({ selectedCount, pageCount, onPrint }: { selectedCount: number; pageCount: number; onPrint: (docs: readonly PrintDoc[], scope: PrintScope) => void }) {
  const { t } = useI18n();
  const [docs, setDocs] = useState<readonly PrintDoc[]>(['bill-a4']);
  const [pick, setPick] = useState<PrintScope | null>(null);
  // 2 ô con của Bill A4 (chỉ chọn 1, bỏ tick = về ô chính đủ 3 liên + mark): "Bỏ liên 1" = liên 2-3 + mark (11/11/2026),
  // "Chỉ liên 2-3" = liên 2-3, không mark (12/11/2026).
  const [billVariant, setBillVariant] = useState<BillA4Variant>('full');
  const toggleVariant = (v: BillA4Variant) => setBillVariant(cur => (cur === v ? 'full' : v));
  const close = useRef<() => void>(() => undefined);
  // Chưa chọn phạm vi: có đơn tick thì in đơn đã tick, không thì in cả trang.
  const scope: PrintScope = selectedCount ? (pick ?? 'selected') : 'page';
  const count = scope === 'selected' ? selectedCount : pageCount;
  const toggleDoc = (d: PrintDoc) => setDocs(cur => (cur.includes(d) ? cur.filter(x => x !== d) : [...cur, d]));
  const print = () => {
    close.current();
    onPrint(
      PRINT_DOCUMENTS.map(d => d.key).filter(k => docs.includes(k)).map(k => (k === 'bill-a4' ? billA4Doc(billVariant) : k)),
      scope
    );
  };
  return (
    <DropdownMenu
      trigger={({ open, toggle }) => {
        close.current = () => open && toggle();
        return (
          <button type="button" className={cx(styles.action, styles.print)} onClick={toggle} disabled={!pageCount && !selectedCount}
            aria-expanded={open} aria-haspopup="dialog" data-tour="orders-bulk-print">
            <Icon name="printer" size={15} />
            {selectedCount ? t('In bill ({n})', { n: selectedCount }) : t('In bill')}
            <Icon name="chevronDown" size={12} className={styles.caret} />
          </button>
        );
      }}
    >
      <div className={styles.printMenu}>
        <div className={styles.printTitle}>{t('In đơn nào')}</div>
        <label className={styles.printOption}>
          <input type="radio" name="print-scope" checked={scope === 'selected'} disabled={!selectedCount} onChange={() => setPick('selected')} />
          {t('Đơn đã chọn ({n})', { n: selectedCount })}
        </label>
        <label className={styles.printOption}>
          <input type="radio" name="print-scope" checked={scope === 'page'} disabled={!pageCount} onChange={() => setPick('page')} />
          {t('Cả trang đang xem ({n} đơn)', { n: pageCount })}
        </label>
        <div className={styles.printTitle}>{t('Chọn chứng từ cần in')}</div>
        {PRINT_DOCUMENTS.map(d => [
          <label key={d.key} className={styles.printOption}>
            <input type="checkbox" checked={docs.includes(d.key)} onChange={() => toggleDoc(d.key)} />
            {t(d.label)}
          </label>,
          ...(d.key === 'bill-a4'
            ? BILL_A4_SUB_OPTIONS.map(o => (
                <label key={o.variant} className={cx(styles.printOption, styles.printSubOption)} title={t(o.hint)}>
                  <input type="checkbox" checked={billVariant === o.variant} disabled={!docs.includes('bill-a4')} onChange={() => toggleVariant(o.variant)} />
                  {t(o.label)}
                </label>
              ))
            : [])
        ])}
        <p className={styles.printHint}>{t('Chọn nhiều loại: xếp theo từng đơn (vận đơn, shipping mark, invoice rồi tới đơn sau).')}</p>
        <Button variant="primary" size="sm" onClick={print} disabled={!docs.length || !count}>
          {t('In {n} đơn', { n: count })}
        </Button>
      </div>
    </DropdownMenu>
  );
}

/** Nút "Xuất bảng kê": trang đang xem (đúng số dòng / trang) hoặc toàn bộ đơn khớp bộ lọc. */
function ExportMenu({ pageCount, total, onExport, exporting }: { pageCount: number; total: number; onExport: (scope: ExportScope) => void; exporting?: boolean }) {
  const { t } = useI18n();
  const close = useRef<() => void>(() => undefined);
  const run = (scope: ExportScope) => {
    close.current();
    onExport(scope);
  };
  return (
    <DropdownMenu
      trigger={({ open, toggle }) => {
        close.current = () => open && toggle();
        return (
          <button type="button" className={cx(styles.action, styles.export)} onClick={toggle} disabled={exporting || !total}
            aria-expanded={open} aria-haspopup="menu" data-tour="orders-export">
            <Icon name="download" size={15} />
            {t(exporting ? 'Đang xuất…' : 'Xuất bảng kê')}
            <Icon name="chevronDown" size={12} className={styles.caret} />
          </button>
        );
      }}
    >
      <div className={styles.exportMenu} role="menu">
        <button type="button" role="menuitem" onClick={() => run('page')} disabled={!pageCount}>
          {t('Trang đang xem ({n} đơn)', { n: pageCount })}
        </button>
        <button type="button" role="menuitem" onClick={() => run('all')}>
          {t('Toàn bộ dữ liệu ({n} đơn)', { n: total })}
        </button>
      </div>
    </DropdownMenu>
  );
}
