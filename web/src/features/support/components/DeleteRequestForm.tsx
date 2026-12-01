import { useState } from 'react';
import { useSession } from '@/features/auth';
import { useI18n } from '@/shared/i18n';
import { Button } from '@/shared/ui';
import { useCreateSupportRequest } from '../api';
import { DELETE_REQUEST_TOPIC } from '../constants';
import { newDraft, toNewSupportRequest } from '../lib/draft';
import type { SupportTicket } from '../types';
import styles from './SupportRequestForm.module.css';

interface DeleteRequestFormProps {
  bill: string;
  onSent: (ticket: SupportTicket) => void;
  onCancel: () => void;
}

/**
 * Khách bấm "Yêu cầu xóa đơn" (23/11/2026): form gọn chỉ còn vấn đề (cố định) + lý do xóa bắt buộc — vẫn gửi như yêu cầu hỗ trợ
 * (TContact, vấn đề DELETE_REQUEST_TOPIC, kèm mã vận đơn); nhân viên Việt An xóa đơn ở mục đơn hàng.
 */
export function DeleteRequestForm({ bill, onSent, onCancel }: DeleteRequestFormProps) {
  const { t } = useI18n();
  const session = useSession();
  const user = session.data?.status === 'authenticated' ? session.data.user : undefined;
  const create = useCreateSupportRequest();
  const [reason, setReason] = useState('');
  const [tried, setTried] = useState(false);
  const missing = !reason.trim();

  const send = () => {
    setTried(true);
    if (missing) return;
    const draft = {
      ...newDraft({ kind: 'ho_tro', bill, topic: DELETE_REQUEST_TOPIC },
        { requester: user?.fullName || user?.contactName || '', contact: user?.phone || user?.email || '' }),
      text: reason
    };
    create.mutate(toNewSupportRequest(draft, null), { onSuccess: res => onSent(res.data) });
  };

  return (
    <form className={styles.form} onSubmit={e => { e.preventDefault(); send(); }} noValidate>
      <div className={styles.row}>
        <span className={styles.label}>{t('Vấn đề')}</span>
        <span className={styles.fixed}>{t(DELETE_REQUEST_TOPIC)} · {t('vận đơn')} {bill}</span>
      </div>
      <div className={styles.row}>
        <label className={styles.label} htmlFor="delete-reason">{t('Lý do xóa')} <b>*</b></label>
        <textarea id="delete-reason" className={styles.input} rows={4} value={reason} autoFocus
          onChange={e => setReason(e.target.value)} aria-invalid={tried && missing}
          placeholder={t('Vd: tạo trùng đơn, khách hủy gửi, sai thông tin cần tạo lại…')} />
      </div>
      <div className={styles.actions}>
        <span />
        <span className={styles.buttons}>
          {tried && missing && <span className={styles.error} role="alert">{t('Nhập lý do xóa đơn')}</span>}
          <Button variant="ghost" onClick={onCancel}>{t('Hủy')}</Button>
          <Button variant="primary" type="submit" disabled={create.isPending}>
            {t(create.isPending ? 'Đang gửi…' : 'Gửi yêu cầu xóa')}
          </Button>
        </span>
      </div>
    </form>
  );
}
