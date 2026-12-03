import { useMatches, useNavigate } from 'react-router-dom';
import { ActingBanner, initialsOf, isVietAnAgent, PERMISSIONS, useCan, useLogout, useSession } from '@/features/auth';
import { NotificationBell } from '@/features/notifications';
import { NOTIFICATIONS_ENABLED } from '@/shared/config/features';
import { useI18n } from '@/shared/i18n';
import { useTheme } from '@/shared/lib/useTheme';
import { DropdownMenu, Icon, type MenuItem } from '@/shared/ui';
import type { RouteHandle } from '../routes';
import styles from './Topbar.module.css';

/** Mac dùng ⌘, máy khác dùng Ctrl cho phím tắt thu gọn menu. */
const MOD_KEY = typeof navigator !== 'undefined' && /Mac|iPhone|iPad/.test(navigator.platform) ? '⌘' : 'Ctrl';

/** Tên ngôn ngữ hiện bằng chính ngôn ngữ đó (không dịch). */
const LANG_NAMES = { vi: 'Tiếng Việt', en: 'English' } as const;

interface TopbarProps {
  onMenu: () => void;
  menuCollapsed: boolean;
  /** Mở lại hướng dẫn tổng quát. */
  onStartTour: () => void;
  /** Mở hướng dẫn từng nút của trang đang xem; trang không có hướng dẫn riêng thì không truyền (ẩn nút). */
  onStartPageTour?: () => void;
}

export function Topbar({ onMenu, menuCollapsed, onStartTour, onStartPageTour }: TopbarProps) {
  const { theme, toggle } = useTheme();
  const { t, lang, setLang } = useI18n();
  const session = useSession();
  const logout = useLogout();
  const navigate = useNavigate();
  const allowed = useCan();
  const matches = useMatches();
  const pageTitle = [...matches].reverse().map(m => (m.handle as RouteHandle | undefined)?.title).find(Boolean) ?? '';
  const user = session.data?.status === 'authenticated' ? session.data.user : undefined;
  // Tài khoản con: hiện tên nhân viên kèm tên công ty để biết đang dùng tài khoản nào.
  const accountLabel = user && (user.accountType === 'vietan'
    ? [user.agentName ?? user.agentUserName, user.companyName].filter(Boolean).join(' · ')
    : user.accountType === 'staff' ? `${user.fullName ?? user.userName ?? ''} · ${user.companyName}` : user.companyName);
  // Kiểu 1 (02/12/2026, tools/mau-header.html): tài khoản 2 dòng — tên người dùng / vai trò, thay chuỗi dài bị cắt.
  const accountName = user && (user.accountType === 'vietan'
    ? user.agentName ?? user.agentUserName
    : user.accountType === 'staff' ? user.fullName ?? user.userName : user.companyName);
  const accountRole = user && (user.accountType === 'vietan'
    ? t(user.isAdministrator ? 'Quản trị viên' : 'Nhân viên Việt An')
    : user.accountType === 'staff' ? user.companyName : t('Tài khoản khách'));
  const initials = initialsOf(accountName ?? user?.companyName);

  const menu: MenuItem[] = [
    { label: 'Xem hướng dẫn sử dụng', onSelect: onStartTour },
    // Tài khoản nhân viên không có quyền tự đổi mật khẩu — admin đặt lại ở trang Tài khoản nhân viên.
    ...(allowed(PERMISSIONS.changePassword) ? [{ label: 'Đổi mật khẩu', onSelect: () => void navigate('/account/password') }] : []),
    ...(user && allowed(PERMISSIONS.manageStaff) ? [{ label: 'Tài khoản nhân viên', onSelect: () => void navigate('/account/staff') }] : []),
    { label: 'Trang giới thiệu', onSelect: () => void navigate('/') },
    ...(user
      ? [{ label: 'Đăng xuất', danger: true, onSelect: () => logout.mutate() }]
      : [])
  ];

  return (
    <header className={styles.topbar}>
      <button
        type="button"
        className={styles.navToggle}
        onClick={onMenu}
        aria-label={t(menuCollapsed ? 'Mở rộng menu' : 'Thu gọn menu')}
        aria-keyshortcuts="Control+B"
      >
        <Icon name="sidebar" size={18} />
        <span className={styles.tooltip} role="tooltip">
          {t(menuCollapsed ? 'Mở rộng menu' : 'Thu gọn menu')}
          <kbd>{MOD_KEY}</kbd>
          <kbd>B</kbd>
        </span>
      </button>
      {/* 02/12/2026: bỏ tên trang (trùng tiêu đề trang); nhân viên làm thay khách → thông tin khách nằm ở đây (trước là dải riêng dưới thanh) */}
      <span className={styles.crumb}>
        <ActingBanner />
        {/* Tài khoản khách (02/12/2026): tên trang đang xem làm tiêu đề — nhân viên Việt An chỗ này là "Quản trị › khách" */}
        {user && !isVietAnAgent(user) && pageTitle && <strong className={styles.pageTitle}>{t(pageTitle)}</strong>}
      </span>
      <div className={styles.right}>
        {/* Ngôn ngữ: quả địa cầu + mã ngôn ngữ (VI / EN), bấm mở menu chọn */}
        <DropdownMenu
          items={(['vi', 'en'] as const).map(l => ({ label: LANG_NAMES[l], onSelect: () => setLang(l) }))}
          trigger={({ open, toggle: toggleLang }) => (
            <button type="button" className={styles.langBtn} onClick={toggleLang} aria-expanded={open} aria-haspopup="menu" aria-label={t('Ngôn ngữ')}>
              <Icon name="globe" size={16} />
              <span className={styles.langName}>{lang.toUpperCase()}</span>
            </button>
          )}
        />
        <button type="button" className={styles.iconBtn} onClick={toggle} aria-label={t(theme === 'dark' ? 'Chuyển giao diện sáng' : 'Chuyển giao diện tối')}>
          <Icon name={theme === 'dark' ? 'sun' : 'moon'} size={16} />
        </button>
        {/* Chuông: bấm mở popup danh sách thông báo */}
        {onStartPageTour && (
          <button type="button" className={styles.iconBtn} onClick={onStartPageTour} aria-label={t('Hướng dẫn trang này')} title={t('Hướng dẫn trang này')}>
            <Icon name="help" size={16} />
          </button>
        )}
        {NOTIFICATIONS_ENABLED && <NotificationBell className={styles.iconBtn} badgeClassName={styles.dot} />}
        <span className={styles.divider} aria-hidden="true" />
        <DropdownMenu
          items={menu}
          trigger={({ open, toggle }) => (
            <button type="button" className={styles.account} data-tour="account" onClick={toggle} aria-expanded={open} aria-haspopup="menu" aria-label={t('Tài khoản')} title={accountLabel}>
              <span className={styles.avatar}>{initials || <Icon name="user" size={15} />}</span>
              {accountName && (
                <span className={styles.accountText}>
                  <span className={styles.accountName}>{accountName}</span>
                  {accountRole && <span className={styles.accountRole}>{accountRole}</span>}
                </span>
              )}
              <Icon name="chevronDown" size={14} />
            </button>
          )}
        />
      </div>
    </header>
  );
}
