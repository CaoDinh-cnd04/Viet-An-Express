import { useI18n } from '@/shared/i18n';
import { Modal } from '@/shared/ui';
import { DELETE_REQUEST_TOPIC } from '../constants';
import type { RequestPreset } from '../lib/draft';
import type { SupportTicket } from '../types';
import { DeleteRequestForm } from './DeleteRequestForm';
import { SupportRequestForm } from './SupportRequestForm';

interface NewSupportRequestDialogProps {
  open: boolean;
  preset?: RequestPreset;
  onClose: () => void;
  /** Gửi xong; không truyền thì chỉ đóng hộp. */
  onSent?: (ticket: SupportTicket) => void;
}

/**
 * Hộp thoại gửi yêu cầu cho CS — nút "Tạo yêu cầu" ở trang Hỗ trợ & góp ý, "Báo sự cố" ở Đơn hàng của tôi.
 * "Yêu cầu xóa đơn" (có mã vận đơn) thì form gọn riêng: vấn đề + lý do xóa (23/11/2026).
 */
export function NewSupportRequestDialog({ open, preset, onClose, onSent }: NewSupportRequestDialogProps) {
  const { t } = useI18n();
  const done = (ticket: SupportTicket) => (onSent ? onSent(ticket) : onClose());
  if (preset?.topic === DELETE_REQUEST_TOPIC && preset.bill) {
    return (
      <Modal open={open} title={t('Yêu cầu xóa đơn {bill}', { bill: preset.bill })} onClose={onClose}
        footerNote={t('CS xem lý do rồi xóa đơn, trả lời trong yêu cầu ở trang Hỗ trợ & góp ý.')}>
        <DeleteRequestForm bill={preset.bill} onCancel={onClose} onSent={done} />
      </Modal>
    );
  }
  return (
    <Modal open={open} title={t('Gửi yêu cầu cho CS Việt An')} onClose={onClose} footerNote={t('CS trả lời ngay trong yêu cầu ở trang Hỗ trợ & góp ý.')}>
      <SupportRequestForm preset={preset} onCancel={onClose} onSent={done} />
    </Modal>
  );
}
