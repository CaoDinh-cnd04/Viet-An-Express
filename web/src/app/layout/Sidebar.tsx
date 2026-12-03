import { useState } from 'react';
import { NavLink } from 'react-router-dom';
import { useCan } from '@/features/auth';
import { TermsDialog } from '@/features/terms';
import { useI18n } from '@/shared/i18n';
import { cx } from '@/shared/lib/cx';
import { Icon, type IconName } from '@/shared/ui';
import { NAV, type BadgeKey, type NavLinkItem } from './nav.config';
import { useNavBadges } from './useNavBadges';
import styles from './Sidebar.module.css';

interface SidebarProps {
  collapsed: boolean;
  /** Menu đang thu gọn tạm nhưng khách rê chuột vào: mở rộng đè lên nội dung, không đẩy trang. */
  peek?: boolean;
  mobileOpen: boolean;
  onNavigate: () => void;
  onHover?: (hovering: boolean) => void;
}

export function Sidebar({ collapsed, peek, mobileOpen, onNavigate, onHover }: SidebarProps) {
  const { t } = useI18n();
  const badges = useNavBadges();
  const allowed = useCan();
  const [termsOpen, setTermsOpen] = useState(false);

  const count = (key?: BadgeKey) => (key ? badges[key] : 0);

  return (
    <>
      <aside
        className={cx(styles.sidebar, collapsed && styles.collapsed, peek && styles.peek, mobileOpen && styles.mobileOpen)}
        aria-label={t('Menu chính')}
        onMouseEnter={() => onHover?.(true)}
        onMouseLeave={() => onHover?.(false)}
      >
        <div className={styles.brand}>
          <img src="/logo.webp" alt="" className={styles.logo} />
          <div className={styles.brandText}>
            <div className={styles.brandName}>Việt An Express</div>
          </div>
        </div>

        <nav className={styles.nav}>
          {NAV.map(entry => {
            if (entry.kind === 'link') {
              if (!allowed(entry.permission)) return null;
              return (
                <NavLink key={entry.to} to={entry.to} end onClick={onNavigate} className={({ isActive: a }) => cx(styles.item, styles.top, a && styles.active)} title={t(entry.label)} data-tour={`nav-${entry.to.slice(1)}`}>
                  <Icon name={entry.icon} size={16} className={styles.icon} />
                  <span className={styles.label}>{t(entry.label)}</span>
                </NavLink>
              );
            }

            // Kiểu 5 (02/12/2026): không tiêu đề nhóm, không đóng / mở — mọi mục 1 cú bấm, nhóm ngăn bằng vạch mờ.
            const children = entry.children.filter(c => allowed(c.permission));
            if (children.length === 0) return null;
            return (
              <div key={entry.id} className={styles.group} data-tour={`nav-${entry.id}`} role="group" aria-label={t(entry.label)}>
                {children.map(child => (
                  <ChildLink key={child.to} item={child} fallbackIcon={entry.icon} count={count(child.badge)} onNavigate={onNavigate} />
                ))}
              </div>
            );
          })}

          {/* Điều khoản dịch vụ (chỉ xem) nằm cuối menu, mở được ở mọi trang */}
          <button type="button" className={cx(styles.item, styles.top, styles.foot)} title={t('Điều khoản dịch vụ')} data-tour="terms" onClick={() => setTermsOpen(true)}>
            <Icon name="file" size={16} className={styles.icon} />
            <span className={styles.label}>{t('Điều khoản dịch vụ')}</span>
          </button>
        </nav>
      </aside>
      {/* Đặt ngoài <aside>: trong menu các biến màu bị đổi sang nền xanh đậm chữ sáng, hộp điều khoản phải dùng màu thường */}
      <TermsDialog open={termsOpen} onClose={() => setTermsOpen(false)} />
    </>
  );
}

function ChildLink({ item, fallbackIcon, count, onNavigate }: { item: NavLinkItem; fallbackIcon: IconName; count: number; onNavigate: () => void }) {
  const { t } = useI18n();
  return (
    <NavLink to={item.to} end onClick={onNavigate} title={t(item.label)} className={({ isActive }) => cx(styles.item, isActive && styles.active)}>
      <Icon name={item.icon ?? fallbackIcon} size={16} className={styles.icon} />
      <span className={styles.label}>{t(item.label)}</span>
      <span className={styles.short} aria-hidden="true">{t(item.short ?? item.label)}</span>
      {count > 0 && <span className={cx(styles.badge, item.badge === 'support' && styles.badgeAlert)}>{count}</span>}
    </NavLink>
  );
}
