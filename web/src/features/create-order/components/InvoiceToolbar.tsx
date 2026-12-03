import { useState } from 'react';
import { isNotImplemented } from '@/shared/api/http';
import { useI18n } from '@/shared/i18n';
import { useDebouncedCallback } from '@/shared/lib/useDebouncedCallback';
import { isVietAnAgent, useSession } from '@/features/auth';
import { Button, Icon, Modal, Notice, useToast } from '@/shared/ui';
import { useProductLibrary, useRecentInvoices } from '../api';
import type { InvoiceItemValues } from '@/features/order-form';
import { invoiceItemFromProduct } from '../lib/product-library';
import { ProductLibraryList } from './ProductLibraryList';
import styles from './form.module.css';
import panel from './QuickLookup.module.css';

const BILL_PAGE = 20;
const BILL_MAX = 200;
import libraryCss from './ProductLibraryList.module.css';

interface InvoiceToolbarProps {
  /** Thêm dòng vào invoice; replace = thay toàn bộ (dùng khi chép invoice cũ). */
  onItems: (items: InvoiceItemValues[], mode: 'append' | 'replace') => void;
}

/**
 * Khai invoice nhanh (tab "Khai invoice" của khung Hỗ trợ khách hàng): thư viện mặt hàng, chép invoice cũ.
 * Nhập từ Excel / tải mẫu chuyển xuống hàng nút dưới bảng Invoice (InvoiceExcelImport, 20/11/2026).
 */
export function InvoiceToolbar({ onItems }: InvoiceToolbarProps) {
  const toast = useToast();
  const { t } = useI18n();
  const [dialog, setDialog] = useState<'library' | 'recent' | null>(null);
  // Nhân viên Việt An làm khách mới (20/11/2026): thư viện của các khách trong phạm vi nhân viên, tìm trên máy chủ (≤ 30 mặt hàng).
  const session = useSession();
  const user = session.data?.status === 'authenticated' ? session.data.user : null;
  const sharedLibrary = isVietAnAgent(user) && user?.newCustomer === true;
  const [search, setSearch] = useState('');
  const [query, setQuery] = useState('');
  const scheduleQuery = useDebouncedCallback((q: string) => setQuery(q), 300);
  const library = useProductLibrary(dialog === 'library', sharedLibrary ? query : '');
  const onSearch = (q: string) => {
    setSearch(q);
    scheduleQuery(q.trim().length >= 2 ? q.trim() : '');
  };
  // Nhân viên Việt An (20/11/2026): tìm invoice theo mã bill / tên khách trong phạm vi nhân viên, cả bill phần mềm cũ.
  // Khách (02/12/2026): tìm trong invoice của mình theo mã bill / tên người nhận, gồm bill phần mềm cũ.
  const agent = isVietAnAgent(user);
  const [billSearch, setBillSearch] = useState('');
  const [billQuery, setBillQuery] = useState('');
  // Xem thêm invoice cũ hơn (02/12/2026): mỗi lần thêm 20, máy chủ tối đa 200; đổi chữ tìm thì về 20.
  const [billLimit, setBillLimit] = useState(BILL_PAGE);
  const scheduleBillQuery = useDebouncedCallback((q: string) => {
    setBillQuery(q);
    setBillLimit(BILL_PAGE);
  }, 400);
  const onBillSearch = (q: string) => {
    setBillSearch(q);
    scheduleBillQuery(q.trim().length >= 2 ? q.trim() : '');
  };
  // Khách mới chưa có đơn: chưa gõ gì cũng hiện invoice mới nhất của các khách trong phạm vi nhân viên (02/12/2026).
  const recent = useRecentInvoices(dialog === 'recent', billQuery, billLimit, sharedLibrary, !agent);
  const canLoadOlder = (recent.data?.length ?? 0) >= billLimit && billLimit < BILL_MAX;

  const unavailable = (e: unknown) =>
    isNotImplemented(e) ? <Notice tone="warning">{t('Chức năng đang được kết nối máy chủ.')}</Notice> : <Notice tone="danger">{t('Không tải được dữ liệu.')}</Notice>;

  return (
    <div className={panel.actions}>
      <button type="button" className={panel.action} onClick={() => setDialog('library')} title={t('Chọn hàng đã lưu')}>
        <Icon name="bag" size={15} />
        <span><b>{t('Thư viện mặt hàng')}</b></span>
      </button>
      <button type="button" className={panel.action} onClick={() => setDialog('recent')} title={t('Chép từ đơn trước')}>
        <Icon name="clock" size={15} />
        <span><b>{t('Invoice cũ')}</b></span>
      </button>

      <Modal open={dialog === 'library'} title="Thư viện mặt hàng" size="lg" onClose={() => setDialog(null)}>
        {library.isError ? unavailable(library.error) : library.isLoading ? <p className={styles.pickerEmpty}>{t('Đang tải…')}</p> : !library.data?.length && !sharedLibrary ? (
          <p className={styles.pickerEmpty}>{t('Chưa có mặt hàng đã lưu.')}</p>
        ) : (
          <ProductLibraryList
            products={library.data ?? []}
            shared={sharedLibrary ? { query: search, onQuery: onSearch } : undefined}
            onPick={p => { onItems([invoiceItemFromProduct(p)], 'append'); setDialog(null); toast.show(t('Đã thêm vào Invoice'), 'success'); }}
          />
        )}
      </Modal>

      <Modal open={dialog === 'recent'} title="Chép invoice từ đơn cũ" size="lg" onClose={() => setDialog(null)}>
        <div className={styles.invoiceSearch}>
          <label className={libraryCss.search}>
            <Icon name="search" size={15} />
            <input placeholder={t(agent ? 'Mã bill hoặc tên khách hàng…' : 'Mã bill hoặc tên người nhận…')}
              aria-label={t(agent ? 'Tìm invoice theo mã bill hoặc tên khách hàng' : 'Tìm invoice theo mã bill hoặc tên người nhận')}
              value={billSearch} onChange={e => onBillSearch(e.target.value)} />
          </label>
          <p className={libraryCss.sharedHint}>
            {agent
              ? t('Gõ mã bill hoặc tên / mã khách để tìm invoice của các khách (cả bill phần mềm cũ) — mới nhất trước, bấm "Xem thêm" để tìm bill cũ hơn.')
              : t('Mới nhất trước — gõ mã bill hoặc tên người nhận để tìm, bấm "Xem thêm" để xem bill cũ hơn.')}
          </p>
        </div>
        {recent.isError ? unavailable(recent.error) : recent.isLoading ? <p className={styles.pickerEmpty}>{t('Đang tải…')}</p> : !recent.data?.length ? (
          <p className={styles.pickerEmpty}>{t(billQuery ? 'Không tìm thấy invoice nào.' : 'Chưa có invoice nào.')}</p>
        ) : (
          <ul className={styles.pickerList}>
            {recent.data.map(inv => (
              <li key={inv.bill}>
                <button type="button" className={styles.pickerItem} onClick={() => { onItems(inv.items.map(invoiceItemFromProduct), 'replace'); setDialog(null); toast.show(t('Đã chép invoice {bill}', { bill: inv.bill }), 'success'); }}>
                  <span className={styles.pickerText}>
                    <strong>{inv.bill} · {inv.cnee}</strong>
                    {inv.customer && <span>{inv.customer}</span>}
                    <span>{inv.date} · {t('{n} mặt hàng', { n: inv.items.length })} · {inv.currency}</span>
                  </span>
                  <span className={styles.pickerGo}>{t('Chép')}</span>
                </button>
              </li>
            ))}
          </ul>
        )}
        {canLoadOlder && (
          <p className={styles.pickerEmpty}>
            <Button size="sm" disabled={recent.isFetching} onClick={() => setBillLimit(n => Math.min(n + BILL_PAGE, BILL_MAX))}>
              {t(recent.isFetching ? 'Đang tải…' : 'Xem thêm invoice cũ hơn')}
            </Button>
          </p>
        )}
      </Modal>
    </div>
  );
}
