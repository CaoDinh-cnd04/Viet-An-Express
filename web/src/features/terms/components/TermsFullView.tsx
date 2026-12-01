import { useState } from 'react';
import { useI18n } from '@/shared/i18n';
import { cx } from '@/shared/lib/cx';
import { Icon } from '@/shared/ui';
import { termsChapterLabel, termsOutline, termsSectionId, type TermsDocument, type TermsOutlineItem } from '../lib/parse-terms';
import { TERMS, TermsDocumentView } from './TermsDialog';
import styles from './TermsFullView.module.css';

/** Cuộn tới mục `doc.sections[index]`. */
function scrollToSection(index: number) {
  document.getElementById(termsSectionId(index))?.scrollIntoView({ behavior: 'smooth', block: 'start' });
}

/**
 * Mục lục bên cạnh văn bản: bấm chương để mở danh sách điều trong chương (và cuộn tới đầu chương), bấm điều để cuộn tới điều đó.
 */
function TermsOutlineNav({ doc }: { doc: TermsDocument }) {
  const { t } = useI18n();
  const [openChapter, setOpenChapter] = useState<number | null>(null);
  // Mục lục chương → điều (13/11/2026).
  const outline = termsOutline(doc);
  // Văn bản không chia chương (Chính sách bảo vệ dữ liệu cá nhân): mục lục chỉ là danh sách điều.
  if (outline.length === 1 && !outline[0]!.chapter) {
    return (
      <nav className={styles.toc} aria-label={t('Mục lục')}>
        <p className={styles.tocTitle}>{t('Mục lục')}</p>
        <OutlineItems items={outline[0]!.items} flat />
      </nav>
    );
  }
  return (
    <nav className={styles.toc} aria-label={t('Mục lục điều khoản')}>
      <p className={styles.tocTitle}>{t('Mục lục')}</p>
      <ul className={styles.tocList}>
        {outline.map(c => {
          const open = openChapter === c.index;
          return (
            <li key={c.index}>
              <button
                type="button"
                className={cx(styles.tocChapter, open && styles.tocOpen)}
                aria-expanded={open}
                onClick={() => {
                  setOpenChapter(open ? null : c.index);
                  if (!open) scrollToSection(c.index);
                }}
              >
                <Icon name={open ? 'chevronDown' : 'chevronRight'} size={14} />
                <span>{termsChapterLabel(c.chapter)}</span>
              </button>
              {open && c.items.length > 0 && <OutlineItems items={c.items} />}
            </li>
          );
        })}
      </ul>
    </nav>
  );
}

/** Danh sách điều trong mục lục; `flat` = không thụt lề dưới chương. */
function OutlineItems({ items, flat }: { items: TermsOutlineItem[]; flat?: boolean }) {
  return (
    <ul className={flat ? styles.tocList : styles.tocItems}>
      {items.map(item => (
        <li key={item.index}>
          <button type="button" className={styles.tocItem} onClick={() => scrollToSection(item.index)}>
            {item.heading}
          </button>
        </li>
      ))}
    </ul>
  );
}

/**
 * Toàn văn Điều khoản dịch vụ của trang công khai /dieu-khoan (13/11/2026, không cần đăng nhập): mục lục bên cạnh + văn bản
 * TermsDocumentView (chữ đen toàn bộ, chữ 15px — dùng chung với hộp thoại lúc tạo / in bill từ 17/11/2026).
 * Trang /bao-ve-du-lieu-ca-nhan truyền `doc` = PRIVACY (27/11/2026).
 */
export function TermsFullView({ doc = TERMS }: { doc?: TermsDocument }) {
  return (
    <div className={styles.layout}>
      <TermsOutlineNav doc={doc} />
      <TermsDocumentView doc={doc} />
    </div>
  );
}
