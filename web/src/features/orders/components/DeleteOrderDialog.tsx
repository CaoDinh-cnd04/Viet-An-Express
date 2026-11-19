import { useState } from 'react';
import { useI18n } from '@/shared/i18n';
import { Button, Modal, TextAreaField } from '@/shared/ui';
import { DELETE_REASON_MAX } from '../constants';
import type { Order } from '../types';

interface DeleteOrderDialogProps {
  order: Order;
  busy?: boolean;
  onCancel: () => void;
  onConfirm: (reason: string) => void;
}

/**
 * Nhân viên Việt An xóa đơn chưa đi (12/11/2026): bắt buộc nhập lý do. Đơn không mất khỏi hệ thống — chuyển sang mục
 * "Đơn đã xóa", khôi phục được.
 */
export function DeleteOrderDialog({ order, busy, onCancel, onConfirm }: DeleteOrderDialogProps) {
  const { t } = useI18n();
  const [reason, setReason] = useState('');
  const [touched, setTouched] = useState(false);
  const error = touched && !reason.trim() ? t('Vui lòng nhập lý do xóa đơn') : undefined;
  const submit = () => {
    setTouched(true);
    if (reason.trim()) onConfirm(reason);
  };
  return (
    <Modal
      open
      title={t('Xóa đơn {bill}', { bill: order.bill })}
      onClose={onCancel}
      footer={
        <>
          <Button onClick={onCancel}>{t('Hủy')}</Button>
          <Button variant="danger" onClick={submit} disabled={busy}>{t(busy ? 'Đang xóa…' : 'Xóa đơn')}</Button>
        </>
      }
      footerNote={t('Đơn chuyển sang mục "Đơn đã xóa", vẫn xem / copy / khôi phục được.')}
    >
      <p>{t('Người nhận')}: <strong>{order.cnee}</strong>{order.ct ? ` · ${order.ct}` : ''}</p>
      <TextAreaField
        label="Lý do xóa"
        required
        rows={3}
        maxLength={DELETE_REASON_MAX}
        aside={`${reason.length}/${DELETE_REASON_MAX}`}
        placeholder="VD: tạo trùng đơn, sai người nhận, khách hủy gửi"
        value={reason}
        error={error}
        onChange={e => setReason(e.target.value)}
        onBlur={() => setTouched(true)}
        autoFocus
      />
    </Modal>
  );
}
