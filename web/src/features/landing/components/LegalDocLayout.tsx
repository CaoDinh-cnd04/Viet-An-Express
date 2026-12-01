import { useEffect } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useI18n } from '@/shared/i18n';
import { Icon } from '@/shared/ui';
import { TermsFullView, termsEffectiveDate, termsVersion, type TermsDocument } from '@/features/terms';
import { COMPANY } from '../constants';
import tracking from '../pages/TrackingPage.module.css';
import styles from '../pages/TermsPage.module.css';
import { FloatingContact } from './FloatingContact';
import { SiteFooter } from './SiteFooter';
import { SiteHeader } from './SiteHeader';

interface LegalDocLayoutProps {
  /** Tiêu đề trang, đường dẫn vị trí và tab trình duyệt. */
  title: string;
  /** Câu dẫn dưới tiêu đề (trước phiên bản / ngày hiệu lực). */
  lead: string;
  doc: TermsDocument;
}

/**
 * Khung trang văn bản pháp lý công khai, không cần đăng nhập: Điều khoản dịch vụ (/dieu-khoan, 13/11/2026) và
 * Chính sách bảo vệ dữ liệu cá nhân (/bao-ve-du-lieu-ca-nhan, 27/11/2026) — đầu trang giới thiệu, mục lục + toàn văn, chân trang.
 */
export function LegalDocLayout({ title, lead, doc }: LegalDocLayoutProps) {
  const { t } = useI18n();
  const navigate = useNavigate();
  const version = termsVersion(doc);
  const effective = termsEffectiveDate(doc);

  useEffect(() => {
    document.title = `${t(title)} — ${COMPANY.name}`;
  }, [t, title]);

  return (
    <div className={tracking.page}>
      <SiteHeader onLogin={() => void navigate('/login')} />

      <section className={tracking.hero}>
        <div className={tracking.container}>
          <nav className={tracking.crumbs} aria-label={t('Vị trí trang')}>
            <Link to="/">{t('Trang chủ')}</Link>
            <Icon name="chevronRight" size={14} />
            <span>{t(title)}</span>
          </nav>
          <h1 className={tracking.title}>{t(title)}</h1>
          <p className={tracking.lead}>
            {t(lead)}
            {version && <> {t('Phiên bản')}: <b>{version}</b></>}
            {effective && <> · {t('Hiệu lực từ')} <b>{effective}</b></>}
          </p>
        </div>
      </section>

      <main className={tracking.container}>
        <div className={styles.doc}>
          <TermsFullView doc={doc} />
        </div>
      </main>

      <SiteFooter />
      <FloatingContact />
    </div>
  );
}
