import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useI18n } from '@/shared/i18n';
import { cx } from '@/shared/lib/cx';
import { Icon, type IconName } from '@/shared/ui';
import { PERMISSIONS, useCan } from '@/features/auth';
import { canDeleteOrder } from '../lib/order-utils';
import { usePrintDocuments, type PrintDoc } from '../mutations';
import { useOrdersDeleted, useOrdersSource } from '../source';
import type { Order, OrderActions } from '../types';
import { CopyForCustomerDialog } from './CopyForCustomerDialog';
import styles from './OrderRowActions.module.css';

/** Nút in chứng từ đặt thẳng trên dòng như hệ thống cũ (không phải mở menu). */
/** Nhãn nút ngắn (không chữ "In"); câu đầy đủ hiện khi rê chuột. */
const PRINT_BUTTONS: ReadonlyArray<{ doc: PrintDoc; label: string; hint?: string }> = [
  { doc: 'bill-a4', label: 'Bill A4', hint: 'In Bill A4' },
  { doc: 'invoice', label: 'Invoice', hint: 'In Invoice' },
  { doc: 'cvck', label: 'CVCK' }
];

/** Cột in: Bill A4 · Invoice · CVCK xếp dọc. Đơn chứng từ (DOC) không có invoice → ẩn nút Invoice. */
export function PrintButtons({ order }: { order: Order }) {
  const { t } = useI18n();
  const print = usePrintDocuments();
  return (
    <div className={styles.stack}>
      {PRINT_BUTTONS.filter(b => !(b.doc === 'invoice' && order.type === 'DOC')).map(b => (
        <button key={b.doc} type="button" className={styles.pill} title={b.hint && t(b.hint)} onClick={() => void print([order.bill], b.doc)}>
          {b.label}
        </button>
      ))}
    </div>
  );
}

/** Cột nhãn: In nhãn A6 — chỉ shipping mark, 1 nhãn / kiện để dán thùng. */
export function LabelButton({ order }: { order: Order }) {
  const { t } = useI18n();
  const print = usePrintDocuments();
  return (
    <button type="button" className={cx(styles.pill, styles.label, styles.tall)} title={t('In nhãn A6')} onClick={() => void print([order.bill], 'label-a6')}>
      Label A6
    </button>
  );
}

/**
 * Cột thao tác cuối dòng: nút biểu tượng nhỏ xếp 1 cột dọc, rê chuột hiện tên thao tác:
 * xem chi tiết · copy đơn · báo sự cố · xóa đơn (chỉ đơn chưa đi — nhân viên Việt An xóa, khách gửi yêu cầu xóa cho CS).
 * (12/11/2026 bỏ nút xem ảnh kiện hàng — backend chưa có ảnh.) Trang "Tất cả đơn hàng" (nhân viên Việt An): xem · copy · xóa — copy hỏi
 * tiếp tục khách của đơn hay tạo khách mới (CopyForCustomerDialog, 19/11/2026).
 * Mục "Đơn đã xóa": xem · copy · khôi phục (nhân viên Việt An) / hỗ trợ (khách).
 */
export function RowTools({ order, actions }: { order: Order; actions: OrderActions }) {
  const { t } = useI18n();
  const navigate = useNavigate();
  const managed = useOrdersSource() === 'managed';
  const deleted = useOrdersDeleted();
  const staff = useCan()(PERMISSIONS.managedOrders);
  // Trang "Tất cả đơn hàng": copy phải chọn khách — hỏi tiếp tục khách của đơn hay tạo khách mới (19/11/2026).
  const [copying, setCopying] = useState(false);
  const copy = {
    icon: 'copy',
    label: t('Copy đơn — tạo đơn mới'),
    onClick: () => (managed ? setCopying(true) : navigate(`/orders/new?from=${encodeURIComponent(order.bill)}`, { state: { freshCopy: true } }))
  } as const;
  const view = { icon: 'eye', label: t('Xem chi tiết đơn {bill}', { bill: order.bill }), onClick: () => actions.onOpen(order) } as const;
  const tools: ReadonlyArray<{ icon: IconName; label: string; onClick: () => void }> = deleted
    ? [
        view,
        copy,
        staff
          ? { icon: 'refresh', label: t('Khôi phục đơn'), onClick: () => actions.onRestore(order) }
          : { icon: 'help', label: t('Hỗ trợ'), onClick: () => actions.onReportIssue(order) }
      ]
    : [
        view,
        copy,
        ...(managed ? [] : [{ icon: 'alert', label: t('Báo sự cố'), onClick: () => actions.onReportIssue(order) } as const]),
        ...(canDeleteOrder(order) && (staff || !managed)
          ? [{ icon: 'trash', label: t(staff ? 'Xóa đơn' : 'Yêu cầu xóa đơn'), onClick: () => actions.onDelete(order) } as const]
          : [])
      ];
  return (
    <div className={styles.tools}>
      {tools.map(x => (
        <button key={x.icon} type="button" className={cx(styles.tool, x.icon === 'trash' && styles.toolDanger)} title={x.label} aria-label={x.label} onClick={x.onClick}>
          <Icon name={x.icon} size={12} />
        </button>
      ))}
      {copying && <CopyForCustomerDialog order={order} onClose={() => setCopying(false)} />}
    </div>
  );
}
