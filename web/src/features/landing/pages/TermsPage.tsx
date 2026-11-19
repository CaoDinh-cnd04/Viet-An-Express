import { useEffect } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useI18n } from '@/shared/i18n';
import { Icon } from '@/shared/ui';
import { TermsFullView, TERMS, termsEffectiveDate, termsVersion } from '@/features/terms';
import { FloatingContact } from '../components/FloatingContact';
import { SiteFooter } from '../components/SiteFooter';
import { SiteHeader } from '../components/SiteHeader';
import { COMPANY } from '../constants';
import tracking from './TrackingPage.module.css';
import styles from './TermsPage.module.css';

/**
 * Trang công khai Điều khoản dịch vụ đầy đủ (/dieu-khoan, 13/11/2026) — không cần đăng nhập (mẫu bill A4 mới dự kiến in mã QR dẫn tới đây — mẫu chưa đưa vào in bill thật),
 * trang giới thiệu có link ở menu / chân trang. Nội dung đọc từ cùng file với hộp thoại điều khoản lúc tạo bill (features/terms).
 */
export default function TermsPage() {
  const { t } = useI18n();
  const navigate = useNavigate();
  const version = termsVersion(TERMS);
  const effective = termsEffectiveDate(TERMS);

  useEffect(() => {
    document.title = `${t('Điều khoản dịch vụ')} — ${COMPANY.name}`;
  }, [t]);

  return (
    <div className={tracking.page}>
      <SiteHeader onLogin={() => void navigate('/login')} />

      <section className={tracking.hero}>
        <div className={tracking.container}>
          <nav className={tracking.crumbs} aria-label={t('Vị trí trang')}>
            <Link to="/">{t('Trang chủ')}</Link>
            <Icon name="chevronRight" size={14} />
            <span>{t('Điều khoản dịch vụ')}</span>
          </nav>
          <h1 className={tracking.title}>{t('Điều khoản dịch vụ')}</h1>
          <p className={tracking.lead}>
            {t('Bản đầy đủ áp dụng cho mọi vận đơn của Việt An Express — là bộ phận không tách rời của vận đơn.')}
            {version && <> {t('Phiên bản')}: <b>{version}</b></>}
            {effective && <> · {t('Hiệu lực từ')} <b>{effective}</b></>}
          </p>
        </div>
      </section>

      <main className={tracking.container}>
        <div className={styles.doc}>
          <TermsFullView />
        </div>
      </main>

      <SiteFooter />
      <FloatingContact />
    </div>
  );
}
