import type { ReactNode } from 'react';
import { useTranslateNode } from '@/shared/i18n';
import styles from './PageHeader.module.css';

interface PageHeaderProps {
  title: string;
  description?: ReactNode;
  actions?: ReactNode;
  /** Lớp thêm cho trang cần đầu trang gọn hơn (vd Tạo đơn bỏ đường kẻ). */
  className?: string;
}

export function PageHeader({ title, description, actions, className }: PageHeaderProps) {
  const tr = useTranslateNode();
  return (
    <header className={className ? `${styles.header} ${className}` : styles.header}>
      <div className={styles.text}>
        <h1 className={styles.title}>{tr(title)}</h1>
        {description && <p className={styles.description}>{tr(description)}</p>}
      </div>
      {actions && <div className={styles.actions}>{actions}</div>}
    </header>
  );
}
