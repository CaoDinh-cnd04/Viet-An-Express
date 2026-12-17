import { Link, useLocation, useNavigate } from 'react-router-dom';
import { useI18n } from '@/shared/i18n';
import { Button } from '@/shared/ui';
import { useActAsCustomer, useSession } from '../api';
import { CHOOSE_CUSTOMER_PATH, isVietAnAgent, MANAGED_ORDERS_PATH } from '../lib/session';
import { BackToAdminButton } from './BackToAdminButton';
import styles from './ActingBanner.module.css';

/**
 * Nhân viên Việt An làm thay khách — đường dẫn 2 nấc trên thanh trên cùng (02/12/2026, kiểu C ở tools/mau-o-lam-thay-khach.html):
 * "Quản trị" (bấm = bỏ khách, về trang quản trị) › tên khách, kèm 2 nút Đổi khách / Về trang quản trị (03/12/2026, trước nằm trong menu ▾).
 * Chưa chọn khách: "Quản trị › Chọn khách". Tài khoản khách và trang chọn khách: không hiện.
 */
export function ActingBanner() {
  const { t } = useI18n();
  const session = useSession();
  const { pathname } = useLocation();
  const navigate = useNavigate();
  const actAs = useActAsCustomer();
  const user = session.data?.status === 'authenticated' ? session.data.user : undefined;
  if (!user || !isVietAnAgent(user) || pathname === CHOOSE_CUSTOMER_PATH) return null;

  const backToAdmin = () => actAs.mutate(0, { onSuccess: () => void navigate(MANAGED_ORDERS_PATH, { replace: true }) });
  const name = user.companyName || t('(chưa có tên)');
  // Khách mới chưa lưu (08/12/2026): chưa có mã khách nhưng đang làm thay — hiện như khách đang chọn.
  const acting = !!user.customerCode || user.pendingNewCustomer === true;

  return (
    <nav className={styles.bar} aria-label={t('Làm thay khách')}>
      {acting ? (
        <button type="button" className={styles.root} onClick={backToAdmin} disabled={actAs.isPending} title={t('Về trang quản trị')}>
          {t('Quản trị')}
        </button>
      ) : (
        <span className={styles.rootText}>{t('Quản trị')}</span>
      )}
      <span className={styles.sep} aria-hidden="true">›</span>
      {acting ? (
        <>
          <span className={styles.current} title={`${user.customerCode} — ${user.companyName ?? ''}`}>
            <span className={styles.name}>{name}</span>
            {(user.newCustomer || user.needsInfo) && <span className={styles.newTag}>{t('Khách mới')}</span>}
          </span>
          <span className={styles.actions}>
            <Button size="sm" onClick={() => void navigate(CHOOSE_CUSTOMER_PATH)}>{t('Đổi khách')}</Button>
            <span className={styles.back}><BackToAdminButton /></span>
          </span>
        </>
      ) : (
        <Link to={CHOOSE_CUSTOMER_PATH} className={styles.current}>{t('Chọn khách')}</Link>
      )}
    </nav>
  );
}
