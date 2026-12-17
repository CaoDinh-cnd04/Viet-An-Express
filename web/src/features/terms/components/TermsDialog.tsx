import { useState } from 'react';
import { useI18n } from '@/shared/i18n';
import { cx } from '@/shared/lib/cx';
import { Button, Modal } from '@/shared/ui';
import privacyInForce from '../content/bao-ve-du-lieu-ca-nhan.txt?raw';
import privacyDraft from '../content/bao-ve-du-lieu-ca-nhan-du-thao.txt?raw';
import source from '../content/dieu-khoan-dich-vu.txt?raw';
import { parseTerms, termsBlocks, termsSectionId, type TermsDocument } from '../lib/parse-terms';
import styles from './TermsDialog.module.css';
import docStyles from './TermsFullView.module.css';

/** Văn bản điều khoản (đọc 1 lần khi tải module). Sửa nội dung: sửa file content/dieu-khoan-dich-vu.txt. */
export const TERMS = parseTerms(source);

/**
 * Dự thảo CS-DLCN-2026.12 (16/12/2026, chờ người dùng / quản lý duyệt): chỉ hiện khi chạy dev (npm run dev) để đọc thử;
 * bản build vẫn là 2026.09. Duyệt xong: chép dự thảo đè content/bao-ve-du-lieu-ca-nhan.txt, xóa file dự thảo và công tắc này.
 */
const PRIVACY_DRAFT_PREVIEW = import.meta.env.DEV;

/** Chính sách bảo vệ dữ liệu cá nhân CS-DLCN-2026.09 (27/11/2026, Điều khoản dịch vụ khoản 38.6). Sửa nội dung: content/bao-ve-du-lieu-ca-nhan.txt. */
export const PRIVACY = parseTerms(PRIVACY_DRAFT_PREVIEW ? privacyDraft : privacyInForce);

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
export function TermsDocumentView({ doc = TERMS }: { doc?: TermsDocument }) {
  // 2 dòng đầu giới thiệu (công ty, phiên bản / hiệu lực) canh giữa; các đoạn mở đầu sau đó là văn bản thường.
  const [company, version, ...lead] = doc.intro;
  return (
    <article className={docStyles.doc}>
      <h3 className={docStyles.title}>{doc.title}</h3>
      {company && <p className={docStyles.intro}>{company}</p>}
      {version && <p className={cx(docStyles.intro, docStyles.version)}>{version}</p>}
      {lead.map(line => <p key={line} className={docStyles.clause}>{line}</p>)}
      {doc.notes.map(note => <p key={note} className={docStyles.note}>{note}</p>)}
      {doc.sections.map((s, i) => (
        // id theo vị trí để mục lục của trang /dieu-khoan (TermsOutlineNav) cuộn tới.
        <section key={`${s.chapter}-${s.heading}-${i}`} id={termsSectionId(i)} className={docStyles.section}>
          {s.chapter && s.chapter !== doc.sections[i - 1]?.chapter && <h4 className={docStyles.chapter}>{s.chapter}</h4>}
          {s.heading && <h5 className={docStyles.heading}>{s.heading}</h5>}
          {termsBlocks(s.clauses).map((b, j) =>
            b.kind === 'table' ? (
              <div key={j} className={docStyles.tableWrap}>
                <table className={docStyles.table}>
                  <thead>
                    <tr>{b.head.map(h => <th key={h} scope="col">{h}</th>)}</tr>
                  </thead>
                  <tbody>
                    {b.rows.map(r => (
                      <tr key={r[0]}>{r.map((cell, k) => <td key={k}>{cell}</td>)}</tr>
                    ))}
                  </tbody>
                </table>
              </div>
            ) : b.kind === 'list' ? (
              <ul key={j} className={docStyles.list}>
                {b.items.map((it, k) => (
                  <li key={k} className={it.label ? docStyles.labeled : undefined}>
                    {it.label && <b className={docStyles.label}>{it.label}</b>}
                    {it.text}
                  </li>
                ))}
              </ul>
            ) : (
              <p key={j} className={b.clause.note ? docStyles.note : docStyles.clause}>
                {b.clause.no && <b>{b.clause.no} </b>}
                {b.clause.text}
              </p>
            )
          )}
        </section>
      ))}
      {doc.footer && <p className={docStyles.footer}>{doc.footer}</p>}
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
