import { useNavigate } from 'react-router-dom';
import { useI18n } from '@/shared/i18n';
import { Button, Modal } from '@/shared/ui';
import { useActAsCustomer, useCreateNewCustomer } from '@/features/auth';
import type { Order } from '../types';
import styles from './CopyForCustomerDialog.module.css';

/**
 * Copy đơn ở trang "Tất cả đơn hàng" (nhân viên Việt An, 19/11/2026): chọn tạo đơn copy cho
 * - khách của đơn gốc: chọn làm thay khách đó rồi mở trang tạo đơn điền sẵn toàn bộ;
 * - khách mới: tạo khách mới (như nút "Tạo khách mới" ở trang Chọn khách) rồi mở trang tạo đơn điền sẵn, người gửi để trống.
 * Đơn gốc đọc qua /vietan/orders/:bill/copy (?all=1) vì khách mới không sở hữu đơn gốc.
 */
export function CopyForCustomerDialog({ order, onClose }: { order: Order | null; onClose: () => void }) {
  const { t } = useI18n();
  const navigate = useNavigate();
  const actAs = useActAsCustomer();
  const createNew = useCreateNewCustomer();
  const busy = actAs.isPending || createNew.isPending;
  const customer = order?.customer;

  const open = (newSender: boolean) => {
    if (!order) return;
    navigate(`/orders/new?from=${encodeURIComponent(order.bill)}&all=1${newSender ? '&newSender=1' : ''}`, { state: { freshCopy: true } });
  };
  const sameCustomer = () => customer && actAs.mutate(Number(customer.id), { onSuccess: () => open(false) });
  const newCustomer = () => createNew.mutate(undefined, { onSuccess: () => open(true) });

  return (
    <Modal
      open={order !== null}
      title={t('Copy đơn {bill}', { bill: order?.bill ?? '' })}
      onClose={onClose}
      footer={<Button onClick={onClose}>{t('Hủy')}</Button>}
    >
      <p className={styles.lead}>{t('Tạo đơn mới điền sẵn thông tin của đơn này cho:')}</p>
      <div className={styles.choices}>
        <button type="button" className={styles.choice} disabled={busy || !customer} onClick={sameCustomer}>
          <strong>{t('Tiếp tục khách này')}</strong>
          <span>{customer ? `${customer.code ? `${customer.code} · ` : ''}${customer.name}` : '—'}</span>
          <small>{t('Giữ nguyên người gửi của đơn gốc.')}</small>
        </button>
        <button type="button" className={styles.choice} disabled={busy} onClick={newCustomer}>
          <strong>{t('Tạo khách mới')}</strong>
          <span>{t('Khách lần đầu gửi, chưa có hồ sơ')}</span>
          <small>{t('Người gửi để trống để nhập; người nhận, hàng hóa, dịch vụ chép từ đơn gốc.')}</small>
        </button>
      </div>
    </Modal>
  );
}
