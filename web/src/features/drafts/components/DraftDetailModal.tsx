import { useI18n } from '@/shared/i18n';
import { Button, LinkButton, Modal } from '@/shared/ui';
import type { Draft } from '../api';
import { DraftDetailSheet } from './DraftDetailSheet';
import styles from './DraftDetailModal.module.css';

/** Mở đơn vào form Tạo đơn: trang có thể đang cuộn ở bảng nháp bên dưới → về đầu trang cho thấy form. */
export const scrollToTop = () => window.scrollTo({ top: 0 });

interface DraftDetailModalProps {
  draft: Draft | null;
  onClose: () => void;
  onPrint: (draft: Draft) => void;
  printing: boolean;
}

/** Xem đơn nháp / chưa in theo bố cục bản in (phiếu vận đơn) trước khi sửa hoặc In & cấp bill. */
export function DraftDetailModal({ draft, onClose, onPrint, printing }: DraftDetailModalProps) {
  const { t } = useI18n();
  if (!draft) return null;
  const ready = draft.stt === 'ready';

  return (
    <Modal
      open
      size="lg"
      title={t('Chi tiết đơn — {name}', { name: draft.cnee || t('chưa có người nhận') })}
      onClose={onClose}
      footerNote={<span className={styles.muted}>{t('Tạo lúc {date}', { date: draft.date })}</span>}
      footer={
        <>
          {/* Hộp mở ngay trên trang Tạo đơn (bảng dưới form): đóng hộp + lên đầu trang, không thì form nạp phía sau mà như không có gì (25/11/2026). */}
          <LinkButton size="sm" to={`/orders/new?draft=${encodeURIComponent(draft.id)}`} onClick={() => { onClose(); scrollToTop(); }}>
            {t(ready ? 'Sửa' : 'Tiếp tục')}
          </LinkButton>
          <Button size="sm" variant="primary" disabled={!ready || printing} onClick={() => onPrint(draft)}>
            {t(printing ? 'Đang in…' : 'In & cấp bill')}
          </Button>
        </>
      }
    >
      <p className={styles.state}>
        {t(ready ? 'Đơn chưa in — mã VA Bill được cấp khi bấm "In & cấp bill".' : 'Đơn nháp — còn thiếu thông tin, bấm "Tiếp tục" để khai đủ.')}
      </p>

      <DraftDetailSheet payload={draft.payload} />
    </Modal>
  );
}
