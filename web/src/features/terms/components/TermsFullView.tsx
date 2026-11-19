import { useState } from 'react';
import { useI18n } from '@/shared/i18n';
import { cx } from '@/shared/lib/cx';
import { Icon } from '@/shared/ui';
import { termsChapterLabel, termsOutline, termsSectionId } from '../lib/parse-terms';
import { TERMS, TermsDocumentView } from './TermsDialog';
import styles from './TermsFullView.module.css';

/** Mục lục chương → điều (13/11/2026). */
const OUTLINE = termsOutline(TERMS);

/** Cuộn tới mục `doc.sections[index]`. */
function scrollToSection(index: number) {
  document.getElementById(termsSectionId(index))?.scrollIntoView({ behavior: 'smooth', block: 'start' });
}

/**
 * Mục lục bên cạnh văn bản: bấm chương để mở danh sách điều trong chương (và cuộn tới đầu chương), bấm điều để cuộn tới điều đó.
 */
function TermsOutlineNav() {
  const { t } = useI18n();
  const [openChapter, setOpenChapter] = useState<number | null>(null);
  return (
    <nav className={styles.toc} aria-label={t('Mục lục điều khoản')}>
      <p className={styles.tocTitle}>{t('Mục lục')}</p>
      <ul className={styles.tocList}>
        {OUTLINE.map(c => {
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
              {open && c.items.length > 0 && (
                <ul className={styles.tocItems}>
                  {c.items.map(item => (
                    <li key={item.index}>
                      <button type="button" className={styles.tocItem} onClick={() => scrollToSection(item.index)}>
                        {item.heading}
                      </button>
                    </li>
                  ))}
                </ul>
              )}
            </li>
          );
        })}
      </ul>
    </nav>
  );
}

/**
 * Toàn văn Điều khoản dịch vụ của trang công khai /dieu-khoan (13/11/2026, không cần đăng nhập): mục lục bên cạnh + văn bản
 * TermsDocumentView (chữ đen toàn bộ, chữ 15px — dùng chung với hộp thoại lúc tạo / in bill từ 17/11/2026).
 */
export function TermsFullView() {
  return (
    <div className={styles.layout}>
      <TermsOutlineNav />
      <TermsDocumentView />
    </div>
  );
}
