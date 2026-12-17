import { Link } from 'react-router-dom';
import { PRIVACY_PATH } from '@/features/terms';
import { useI18n } from '@/shared/i18n';
import { COMPANY, CONTACTS, NAV, SERVICES, TERMS_PATH } from '../constants';
import { copyrightRange } from '../lib/company';
import styles from './SiteFooter.module.css';

export function SiteFooter() {
  const { t } = useI18n();
  return (
    <footer className={styles.footer}>
      <div className={styles.inner}>
        <div className={styles.brandCol}>
          <div className={styles.brand}>
            <img src="/logo.webp" alt="" width={40} height={40} />
            <span>{COMPANY.name}</span>
          </div>
          <p>{t('Chuyển phát nhanh quốc tế door-to-door. Nhanh chóng – Chính xác – An toàn – Tiết kiệm.')}</p>
          <a className={styles.moit} href={COMPANY.moitNoticeUrl} target="_blank" rel="noopener noreferrer">
            <img src="/images/da-thong-bao-bct.png" alt={t('Đã thông báo Bộ Công Thương')} width={107} height={40} />
          </a>
        </div>
        <nav aria-label={t('Liên kết trang')}>
          <h3>{t('Khám phá')}</h3>
          <ul>
            {NAV.map(n => (
              <li key={n.id}>
                <a href={`#${n.id}`}>{t(n.label)}</a>
              </li>
            ))}
            <li>
              <Link to={TERMS_PATH}>{t('Điều khoản dịch vụ')}</Link>
            </li>
            <li>
              <Link to={PRIVACY_PATH}>{t('Chính sách bảo mật')}</Link>
            </li>
          </ul>
        </nav>
        <div>
          <h3>{t('Dịch vụ')}</h3>
          <ul>
            {SERVICES.slice(0, 4).map(s => (
              <li key={s.title}>{t(s.title)}</li>
            ))}
          </ul>
        </div>
        <div>
          <h3>{t('Liên hệ')}</h3>
          <ul>
            <li>{t(COMPANY.address)}</li>
            <li>
              Tel: <a href={CONTACTS.phone.href}>{CONTACTS.phone.label}</a>
            </li>
            <li>
              Hotline: <a href={CONTACTS.hotline.href}>{CONTACTS.hotline.label}</a>
            </li>
            <li>
              <a href={CONTACTS.email.href}>{CONTACTS.email.label}</a>
            </li>
          </ul>
        </div>
      </div>
      <div className={styles.bottom}>
        {/* Thông tin doanh nghiệp bắt buộc công khai trên website (27/11/2026). */}
        <p className={styles.legal}>
          {t(COMPANY.fullName)} · {t('MST')} {COMPANY.taxCode} · {t('Giấy phép bưu chính số')} {COMPANY.postalLicense}
        </p>
        <p>Copyright Viet An Express. All Rights Reserved</p>
        <p>
          Copyright © {copyrightRange(COMPANY.copyrightFrom)} {COMPANY.legalName}
        </p>
      </div>
    </footer>
  );
}
