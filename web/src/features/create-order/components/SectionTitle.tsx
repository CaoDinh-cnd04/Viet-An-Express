import { useI18n } from '@/shared/i18n';
import { Icon, type IconName } from '@/shared/ui';
import styles from './form.module.css';

/**
 * Tiêu đề khung: ô vuông xanh nhạt icon xanh · tên đậm chữ đen · mô tả nhỏ bên dưới (nếu có).
 * 26/11/2026 theo mẫu số 4 (tools/mau-tieu-de-khung-3.html), trong ô dùng icon thay số.
 */
export function SectionTitle({ icon, title, sub }: { icon: IconName; title: string; sub?: string }) {
  const { t } = useI18n();
  return (
    <span className={styles.sectionTitle}>
      <span className={styles.sectionNum} aria-hidden="true"><Icon name={icon} size={14} /></span>
      <span className={styles.sectionText}>
        <span>{t(title)}</span>
        {sub && <small>{t(sub)}</small>}
      </span>
    </span>
  );
}
