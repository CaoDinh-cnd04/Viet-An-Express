import { Fragment, useState, type ReactNode } from 'react';
import { useI18n } from '@/shared/i18n';
import { cx } from '@/shared/lib/cx';
import { useCopyToClipboard } from '@/shared/lib/useCopyToClipboard';
import { Button, Icon, type IconName } from '@/shared/ui';
import { TRACK_STATUS } from '../constants';
import { groupEventsByDay, TRACK_STEPS, trackStep, UNKNOWN_DAY } from '../lib/tracking-detail';
import type { FoundTrackResult } from '../types';
import styles from './TrackingDetail.module.css';

/** Số mốc hành trình hiện sẵn; còn lại bấm "Xem thêm". */
const COLLAPSED_LINES = 8;
const PENDING = 'Đang cập nhật';
/** Icon từng bước: tạo vận đơn · rời kho · đang bay · giao tới nhà. */
const STEP_ICONS: ReadonlyArray<IconName> = ['filePlus', 'warehouse', 'plane', 'home'];

/**
 * Chi tiết 1 vận đơn: khung tiêu đề (nút `actions` bên phải), số bill + trạng thái | dự kiến giao, thanh 4 bước
 * có nơi gửi / nơi đến ở 2 đầu và hành trình theo ngày. Không hiện dịch vụ, số kiện / cân (16/11/2026).
 */
export function TrackingDetail({ result: r, actions }: { result: FoundTrackResult; actions?: ReactNode }) {
  const { t } = useI18n();
  const copy = useCopyToClipboard();
  const [expanded, setExpanded] = useState(false);
  const status = TRACK_STATUS[r.status];
  const step = trackStep(r.status);
  /** Đã giao: dừng ping và đường chạy. */
  const delivered = step.current === TRACK_STEPS.length - 1 && !step.problem;
  const latest = r.events[0];

  const days = groupEventsByDay(r.events);
  const total = r.events.length;
  // Đánh số thứ tự từng mốc; mốc vượt COLLAPSED_LINES ẩn bằng CSS (bản in vẫn đủ).
  let index = 0;
  const numberedDays = days.map(d => ({ ...d, items: d.items.map(e => ({ ...e, index: index++ })) }));
  const hidden = (i: number) => !expanded && i >= COLLAPSED_LINES;

  return (
    <article className={styles.detail} aria-labelledby={`awb-${r.bill}`}>
      <header className={styles.boxHead}>
        <span>{t('Chi tiết vận đơn')}</span>
        {actions && <div className={styles.tools}>{actions}</div>}
      </header>

      {/* Kiểu FedEx (16/11/2026): số bill + trạng thái bên trái, dự kiến giao bên phải. */}
      <div className={styles.status}>
        <div className={styles.statusMain}>
          <h2 id={`awb-${r.bill}`} className={styles.awb}>
            {r.bill}
            <Button iconOnly size="sm" variant="ghost" aria-label={t('Sao chép mã vận đơn')} title={t('Sao chép')}
              onClick={() => void copy(r.bill, t('Đã sao chép mã vận đơn'))}>
              <Icon name="copy" size={16} />
            </Button>
          </h2>
          {r.carrierBill && r.carrierBill !== r.bill && (
            <p className={styles.carrierBill}>{t('Mã hãng:')} <span>{r.carrierBill}</span></p>
          )}
          <p className={cx(styles.state, styles[`state_${status.tone}`])}>{t(status.label)}</p>
          <p className={styles.when}>
            {[latest?.time, latest?.location].filter(Boolean).join(' · ') || (total === 0 ? t('Chưa có cập nhật trạng thái vận đơn') : '')}
          </p>
        </div>
        <div className={styles.eta}>
          <span className={styles.endLabel}>{t('Dự kiến giao')}</span>
          <span className={cx(styles.etaValue, !r.estimatedDate && styles.pending)}>{r.estimatedDate || t(PENDING)}</span>
        </div>
      </div>

      {/* Thanh bước mẫu A + C 1 (16/11/2026), tên bước dưới icon, không ngày giờ; bước đầu / cuối sát 2 góc; đường xanh liền giữa các icon chạy nhẹ tới khi đã giao;
          bước đang ở có vòng ping. Giao chưa thành công vẫn màu xanh (người dùng chốt). */}
      <div className={styles.progress}>
        <ol className={cx(styles.steps, !delivered && styles.stepsMoving)} aria-label={t('Tiến trình vận chuyển')}>
          {TRACK_STEPS.map((label, i) => {
            const current = i === step.current;
            const passed = i < step.current || (current && delivered);
            return (
              <Fragment key={label}>
                {i > 0 && <li aria-hidden="true" className={cx(styles.stepLine, i <= step.current && styles.stepLineDone)} />}
                <li className={cx(styles.step, passed && styles.stepPassed, current && styles.stepCurrent)} aria-current={current ? 'step' : undefined}>
                  <span className={cx(styles.stepDot, current && !delivered && styles.stepPing)}>
                    <Icon name={STEP_ICONS[i]!} size={21} />
                    {passed && !current && <span className={styles.stepTick}><Icon name="check" size={11} /></span>}
                  </span>
                  <span className={styles.stepTitle}>{t(label)}</span>
                </li>
              </Fragment>
            );
          })}
        </ol>
        <div className={styles.ends}>
          <div>
            <span className={styles.endLabel}>{t('Gửi từ')}</span>
            <b className={cx(!r.origin && styles.pending)}>{r.origin || t(PENDING)}</b>
            {r.shipDate && <span className={styles.endSub}>{t('Ngày gửi')} {r.shipDate}</span>}
          </div>
          <div className={styles.endRight}>
            <span className={styles.endLabel}>{t('Gửi đến')}</span>
            <b className={cx(!r.destination && styles.pending)}>{r.destination || t(PENDING)}</b>
          </div>
        </div>
      </div>

      <section className={styles.history} aria-label={t('Trạng thái vận đơn')}>
        <h3 className={styles.historyTitle}>
          {t('Trạng thái vận đơn')} <span className={styles.count}>{t('{n} cập nhật', { n: total })}</span>
        </h3>

        {total === 0 ? (
          <p className={styles.empty}>{t('Chưa có cập nhật trạng thái vận đơn. Thông tin sẽ hiện khi hàng được xử lý tại kho.')}</p>
        ) : (
          <div className={styles.timeline}>
            {numberedDays.map((d, di) => (
              <div key={`${d.day}-${di}`} className={cx(styles.day, d.items.every(e => hidden(e.index)) && styles.extra)}>
                {d.day !== UNKNOWN_DAY && <p className={styles.dayLabel}>{d.day}</p>}
                <ul className={styles.lines}>
                  {d.items.map((e, i) => (
                    <li key={i} className={cx(styles.line, e.index === 0 && styles.lineLatest, hidden(e.index) && styles.extra)}>
                      <span className={styles.time}>{e.time || '—'}</span>
                      <span className={styles.activity}>{t(e.title)}</span>
                      <span className={styles.location}>
                        {e.location && <><Icon name="mapPin" size={13} /> {e.location}</>}
                      </span>
                    </li>
                  ))}
                </ul>
              </div>
            ))}
          </div>
        )}

        {total > COLLAPSED_LINES && (
          <Button size="sm" variant="ghost" className={styles.more} onClick={() => setExpanded(v => !v)} aria-expanded={expanded}>
            {expanded ? t('Thu gọn') : t('Xem thêm {n} cập nhật', { n: total - COLLAPSED_LINES })}
            <Icon name="chevronDown" size={14} className={cx(expanded && styles.flip)} />
          </Button>
        )}
      </section>
    </article>
  );
}
