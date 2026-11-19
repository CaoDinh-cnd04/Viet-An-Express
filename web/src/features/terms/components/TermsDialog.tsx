import { useState } from 'react';
import { useI18n } from '@/shared/i18n';
import { cx } from '@/shared/lib/cx';
import { Button, Modal } from '@/shared/ui';
import source from '../content/dieu-khoan-dich-vu.txt?raw';
import { parseTerms, termsSectionId } from '../lib/parse-terms';
import styles from './TermsDialog.module.css';
import docStyles from './TermsFullView.module.css';

/** Văn bản điều khoản (đọc 1 lần khi tải module). Sửa nội dung: sửa file content/dieu-khoan-dich-vu.txt. */
export const TERMS = parseTerms(source);

interface TermsDialogProps {
  open: boolean;
  onClose: () => void;
  /** Có thì hộp thoại ở chế độ xác nhận: khách phải tick đồng ý mới bấm được nút. */
  onAccept?: () => void;
  /** Nhãn nút xác nhận (mặc định "Đồng ý & in bill"). */
  acceptLabel?: string;
}

/**
 * Toàn văn Điều khoản dịch vụ — dùng chung cho hộp thoại lúc tạo / in bill và trang công khai /dieu-khoan (TermsFullView thêm mục lục).
 * 17/11/2026 đồng nhất: chữ đen toàn bộ, chữ 15px, không tô đỏ điều nào (trước hộp thoại tô đỏ điều đánh dấu, chữ nhỏ hơn).
 */
export function TermsDocumentView() {
  // 2 dòng đầu giới thiệu (công ty, phiên bản / hiệu lực) canh giữa; các đoạn mở đầu sau đó là văn bản thường.
  const [company, version, ...lead] = TERMS.intro;
  return (
    <article className={docStyles.doc}>
      <h3 className={docStyles.title}>{TERMS.title}</h3>
      {company && <p className={docStyles.intro}>{company}</p>}
      {version && <p className={cx(docStyles.intro, docStyles.version)}>{version}</p>}
      {lead.map(line => <p key={line} className={docStyles.clause}>{line}</p>)}
      {TERMS.notes.map(note => <p key={note} className={docStyles.note}>{note}</p>)}
      {TERMS.sections.map((s, i) => (
        // id theo vị trí để mục lục của trang /dieu-khoan (TermsOutlineNav) cuộn tới.
        <section key={`${s.chapter}-${s.heading}-${i}`} id={termsSectionId(i)} className={docStyles.section}>
          {s.chapter && s.chapter !== TERMS.sections[i - 1]?.chapter && <h4 className={docStyles.chapter}>{s.chapter}</h4>}
          {s.heading && <h5 className={docStyles.heading}>{s.heading}</h5>}
          {s.clauses.map((c, j) => (
            <p key={`${c.no}-${j}`} className={docStyles.clause}>
              {c.no && <b>{c.no} </b>}
              {c.text}
            </p>
          ))}
        </section>
      ))}
      {TERMS.footer && <p className={docStyles.footer}>{TERMS.footer}</p>}
    </article>
  );
}

/** Điều khoản dịch vụ dạng văn bản — chỉ xem, hoặc bắt khách đồng ý trước khi In & cấp bill. */
export function TermsDialog({ open, onClose, onAccept, acceptLabel = 'Đồng ý & in bill' }: TermsDialogProps) {
  const { t } = useI18n();
  const [agreed, setAgreed] = useState(false);
  // Chỉ gọi onClose khi khách tự đóng (Hủy / X / Esc). Cha tắt hộp thoại sau khi đồng ý cũng làm <dialog> phát sự kiện close
  // — lúc đó open đã là false nên bỏ qua, tránh vừa đồng ý vừa bị coi như từ chối.
  const close = () => {
    if (!open) return;
    setAgreed(false);
    onClose();
  };

  return (
    <Modal
      open={open}
      size="lg"
      title="Điều khoản dịch vụ"
      onClose={close}
      footer={
        onAccept ? (
          <div className={styles.accept}>
            <label className={styles.agree}>
              <input type="checkbox" checked={agreed} onChange={e => setAgreed(e.target.checked)} />
              <span>{t('Tôi đã đọc và đồng ý với Điều khoản dịch vụ của Việt An Express')}</span>
            </label>
            <div className={styles.buttons}>
              <Button size="sm" onClick={close}>{t('Hủy')}</Button>
              <Button
                size="sm"
                variant="primary"
                disabled={!agreed}
                onClick={() => {
                  setAgreed(false);
                  onAccept();
                }}
              >
                {t(acceptLabel)}
              </Button>
            </div>
          </div>
        ) : (
          <Button size="sm" onClick={close}>{t('Đóng')}</Button>
        )
      }
    >
      <TermsDocumentView />
    </Modal>
  );
}
