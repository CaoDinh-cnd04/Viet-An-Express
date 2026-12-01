import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useI18n } from '@/shared/i18n';
import { formatNumber } from '@/shared/lib/format';
import { useCopyToClipboard } from '@/shared/lib/useCopyToClipboard';
import { Button, DropdownMenu, Icon, Sheet, SheetBox, SheetFields, SheetLines, SheetName, SheetRow, SheetTable, SheetTotals, StatusPill } from '@/shared/ui';
import { SUPPORT_STATUS, SupportTicketDialog, ticketsOfBill, useSupportTickets } from '@/features/support';
import { useOrder, useOrderEvents } from '../api';
import { ORDER_STATUS, PRINT_DOCUMENTS } from '../constants';
import { invoiceTotal, lineVolume, receiverAddress, summarizePackages } from '../lib/order-detail';
import { canDeleteOrder, estimatePodDate } from '../lib/order-utils';
import { usePrintDocuments } from '../mutations';
import { useOrdersDeleted, useOrdersSource } from '../source';
import { PERMISSIONS, useCan } from '@/features/auth';
import type { Order, OrderActions, OrderDetail } from '../types';
import { CopyForCustomerDialog } from './CopyForCustomerDialog';
import { TrackingLinks } from './TrackingLinks';
import styles from './OrderDrawer.module.css';

interface OrderDrawerProps {
  order: Order | null;
  onClose: () => void;
  actions: Pick<OrderActions, 'onReportIssue' | 'onDelete' | 'onRestore'>;
}

/** Hình thức xuất khẩu (MaVanDon.Ly_Do_Xuat_Hang). */
const EXPORT_TYPES: Record<string, string> = { GIFT: 'gift (no commercial value)', SAMPLE: 'sample', OTHER: 'khác' };

/**
 * Ngăn chi tiết đơn trượt từ phải. 23/11/2026 (mẫu A): mỗi mục 1 khung riêng, thanh tiêu đề xanh nhạt (Sheet variant "cards"),
 * trạng thái là nhãn cạnh số bill, dòng tóm tắt dịch vụ / nước / kiện / loại hàng, ô trống thì ẩn, trạng thái vận đơn dạng danh sách mốc.
 * Hiện ngay dữ liệu dòng trong bảng, rồi tải thêm chi tiết (người gửi / nhận, kiện, invoice) từ GET /orders/:bill.
 */
export function OrderDrawer({ order, onClose, actions }: OrderDrawerProps) {
  const { t } = useI18n();
  const navigate = useNavigate();
  const copy = useCopyToClipboard();
  const print = usePrintDocuments();
  const events = useOrderEvents(order?.bill ?? null);
  const detail = useOrder(order?.bill ?? null);
  const managed = useOrdersSource() === 'managed';
  // Mục "Đơn đã xóa" (12/11/2026): không in; nhân viên Việt An khôi phục, khách gửi hỗ trợ.
  const deleted = useOrdersDeleted();
  const staff = useCan()(PERMISSIONS.managedOrders);
  const ticketList = useSupportTickets(!managed);
  const [openTicketId, setOpenTicketId] = useState<string | null>(null);
  // Trang "Tất cả đơn hàng": copy hỏi tiếp tục khách của đơn hay tạo khách mới (19/11/2026).
  const [copying, setCopying] = useState(false);

  useEffect(() => {
    if (!order) return;
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && onClose();
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [order, onClose]);

  if (!order) return null;
  const o: OrderDetail = { ...order, ...(detail.data ?? {}) };
  const status = ORDER_STATUS[o.st];
  const estimate = o.podEstimate || estimatePodDate(o);
  const s = o.shipper;
  const r = o.receiver;
  const packages = o.packages ?? [];
  const sum = packages.length ? summarizePackages(packages, o.route) : null;
  // Invoice riêng từng kiện: xếp dòng hàng theo kiện, cột đầu là số kiện thay cho số thứ tự.
  const perPackage = (o.invoice?.items ?? []).some(it => it.package);
  const items = perPackage
    ? [...(o.invoice?.items ?? [])].sort((a, b) => (a.package ?? 0) - (b.package ?? 0))
    : o.invoice?.items ?? [];
  const cur = o.invoice?.currency || '';
  const money = (n: number) => `${formatNumber(n)}${cur ? ` ${cur}` : ''}`;
  const tickets = ticketsOfBill(ticketList.data ?? [], o.bill);
  const openTicket = tickets.find(x => x.id === openTicketId) ?? null;
  const startCopy = () => (managed ? setCopying(true) : navigate(`/orders/new?from=${encodeURIComponent(o.bill)}`, { state: { freshCopy: true } }));

  return (
    <>
      <div className={styles.scrim} onClick={onClose} />
      <aside className={styles.drawer} role="dialog" aria-modal="true" aria-labelledby="order-drawer-title">
        <header className={styles.header}>
          <div className={styles.headMain}>
            <p className={styles.kicker}>{t('Chi tiết đơn hàng')}</p>
            <h2 id="order-drawer-title" className={styles.title}>
              VA Bill {o.bill}
              <button type="button" className={styles.iconBtn} onClick={() => void copy(o.bill, t('Đã sao chép mã bill'))} aria-label={t('Sao chép mã bill')} title={t('Sao chép mã bill')}>
                <Icon name="copy" size={14} />
              </button>
              {o.deleted ? <StatusPill tone="danger">{t('Đã xóa')}</StatusPill> : <StatusPill tone={status.tone}>{t(status.label)}</StatusPill>}
            </h2>
            <p className={styles.headMeta}>
              {[o.ref && `Ref: ${o.ref}`, o.created && `${t('Ngày tạo')} ${o.created}`, o.customer && `${t('Khách')}: ${o.customer.code} — ${o.customer.name}`].filter(Boolean).join(' · ')}
              {o.deleted && <> · {t('Xóa')} {o.deleted.at}{o.deleted.by ? ` · ${o.deleted.by}` : ''}{o.deleted.reason ? ` — ${o.deleted.reason}` : ''}</>}
            </p>
          </div>
          <button type="button" className={styles.close} onClick={onClose} aria-label={t('Đóng')}>
            <Icon name="close" size={16} />
          </button>
        </header>

        <div className={styles.toolbar}>
          {deleted ? (
            <>
              <Button size="sm" onClick={startCopy}>{t('Copy đơn — tạo đơn mới')}</Button>
              {staff
                ? <Button size="sm" variant="primary" onClick={() => actions.onRestore(o)}>{t('Khôi phục đơn')}</Button>
                : <Button size="sm" onClick={() => actions.onReportIssue(o)}>{t('Hỗ trợ')}</Button>}
            </>
          ) : (<>
          <DropdownMenu
            items={PRINT_DOCUMENTS.map(d => ({ label: d.label, onSelect: () => void print([o.bill], d.key) }))}
            trigger={({ open, toggle }) => (
              <Button size="sm" variant="primary" onClick={toggle} aria-expanded={open} aria-haspopup="menu">
                {t('In')} <Icon name="chevronDown" size={14} />
              </Button>
            )}
          />
          <Button size="sm" onClick={startCopy}>{t('Copy đơn')}</Button>
          {!managed && <Button size="sm" onClick={() => actions.onReportIssue(o)}>{t('Báo sự cố')}</Button>}
          {canDeleteOrder(o) && (staff || !managed) && (
            <Button size="sm" variant="danger" onClick={() => actions.onDelete(o)}>{t(staff ? 'Xóa đơn' : 'Yêu cầu xóa đơn')}</Button>
          )}
          </>)}
          {copying && <CopyForCustomerDialog order={o} onClose={() => setCopying(false)} />}
        </div>

        <div className={styles.body}>
          <Sheet variant="cards">
            {/* Tóm tắt: 4 thông tin chính của đơn */}
            <dl className={styles.summary}>
              {([['Dịch vụ', t(o.route)], ['Nước đến', o.ct], ['Kiện / cân', t(o.pcs)], ['Loại hàng', o.type]] as const).map(([k, v]) => (
                <div key={k}><dt>{t(k)}</dt><dd>{v || '—'}</dd></div>
              ))}
            </dl>

            <SheetBox title="Vận đơn">
              <SheetFields
                columns={3}
                hideEmpty
                items={[
                  ['Ngày gửi', o.sent || t('Chưa gửi')],
                  ['VSVX', o.remoteArea ?? t('Không')],
                  ['Mã tracking hãng', o.connect ?? ''],
                  ['Giao hàng (POD)', o.pod ? `${o.pod.date} ${o.pod.time}`.trim() : ''],
                  [o.pod ? 'Người ký' : 'Dự kiến giao', o.pod ? o.pod.signer : estimate]
                ]}
              />
            </SheetBox>

            {tickets.length > 0 && (
              <SheetBox title="Sự cố của đơn" aside={t('{n} sự cố', { n: tickets.length })}>
                <ul className={styles.tickets}>
                  {tickets.map(x => (
                    <li key={x.id}>
                      <button type="button" className={styles.ticket} onClick={() => setOpenTicketId(x.id)}>
                        <span className={styles.ticketHead}>
                          <strong className="tabular">{x.id}</strong> · {t(x.type)}
                          <StatusPill tone={SUPPORT_STATUS[x.status].tone}>{t(SUPPORT_STATUS[x.status].label)}</StatusPill>
                        </span>
                        <span className={styles.ticketSub}>
                          {x.updatedAt ?? x.date} · {x.desc}
                        </span>
                      </button>
                    </li>
                  ))}
                </ul>
              </SheetBox>
            )}

            {detail.isLoading ? (
              <SheetBox title="Người gửi & người nhận"><p className={styles.muted}>{t('Đang tải chi tiết đơn…')}</p></SheetBox>
            ) : (
              <SheetRow>
                <SheetBox title="Người gửi (Shipper)">
                  <SheetName>{s?.company || '—'}</SheetName>
                  <SheetLines lines={[s?.address ?? '']} />
                  <SheetFields hideEmpty items={[['Người liên hệ', s?.contact ?? ''], ['Điện thoại', s?.tel ?? ''], ['MST / CCCD', s?.taxId ?? ''], ['Email', s?.email ?? '']]} />
                </SheetBox>
                <SheetBox title="Người nhận (Consignee)">
                  <SheetName>{r?.company || o.cnee}</SheetName>
                  <SheetLines lines={r ? receiverAddress(r) : [o.ct]} />
                  <SheetFields hideEmpty items={[['Người liên hệ', r?.contact ?? ''], ['Điện thoại', r?.tel ?? ''], ['Tax ID', r?.taxId ?? ''], ['IOSS No', r?.iossNo ?? ''], ['EORI No', r?.eoriNo ?? ''], ['Email', r?.email ?? '']]} />
                </SheetBox>
              </SheetRow>
            )}

            {packages.length > 0 && sum && (
              <SheetBox title="Chi tiết kiện" aside={t('{n} kiện', { n: sum.pieces })}>
                <SheetTable
                  head={['SL', 'Bao bì', 'D × R × C (cm)', 'Cân / kiện', 'Quy đổi']}
                  numeric={[0, 3, 4]}
                  rows={packages.map(p => [
                    p.qty,
                    p.packType || '—',
                    p.length && p.width && p.height ? `${p.length} × ${p.width} × ${p.height}` : '—',
                    `${formatNumber(p.weightKg)} kg`,
                    `${formatNumber(lineVolume(p, o.route))} kg`
                  ])}
                />
                <SheetTotals
                  items={[
                    ['Cân thực', `${formatNumber(sum.gross)} kg`],
                    ['Cân quy đổi', `${formatNumber(sum.volume)} kg`],
                    ['Cân tính cước', `${formatNumber(o.chargeableWeight ?? sum.chargeable)} kg`]
                  ]}
                />
              </SheetBox>
            )}

            {items.length > 0 ? (
              <SheetBox
               
                title="Invoice"
                aside={[o.invoice?.exportType ? t(EXPORT_TYPES[o.invoice.exportType] ?? o.invoice.exportType) : '', cur].filter(Boolean).join(' · ')}
              >
                <SheetTable
                  head={[perPackage ? 'Kiện' : '#', 'Mô tả hàng hóa', 'Mã HS', 'Xuất xứ', 'SL / ĐVT', 'Đơn giá', 'Thành tiền']}
                  numeric={[4, 5, 6]}
                  rows={items.map((it, i) => [
                    perPackage ? it.package ?? '—' : i + 1,
                    <>
                      <div>{it.descEn || it.descVi || '—'}</div>
                      {it.descEn && it.descVi && <div className={styles.sub}>{it.descVi}</div>}
                    </>,
                    it.hs || '—',
                    it.origin || '—',
                    `${formatNumber(it.qty)} ${it.unit}`,
                    money(it.price),
                    money(it.amount || it.qty * it.price)
                  ])}
                />
                <SheetTotals
                  items={[
                    ...(o.invoice?.shippingFee ? [['Shipping fee', money(o.invoice.shippingFee)] as const] : []),
                    ['Tổng giá trị hàng', money(invoiceTotal(items))]
                  ]}
                />
              </SheetBox>
            ) : (
              <SheetBox title="Hàng hóa">
                <div>{o.content || '—'}</div>
              </SheetBox>
            )}

            <SheetBox title="Trạng thái vận đơn" aside={<TrackingLinks bill={o.bill} refNo={o.ref} />}>
              {events.data?.length ? (
                <ol className={styles.events}>
                  {events.data.map((ev, i) => (
                    <li key={`${ev.time}-${i}`}>
                      <time className="tabular">{ev.time}</time>
                      <div>
                        <span className={i === 0 ? styles.eventLatest : undefined}>{t(ev.title)}</span>
                        {ev.location && <small>{ev.location}</small>}
                      </div>
                    </li>
                  ))}
                </ol>
              ) : (
                <p className={styles.muted}>{t(events.isLoading ? 'Đang tải…' : 'Chưa có cập nhật trạng thái vận đơn — xem chi tiết qua VA Track.')}</p>
              )}
            </SheetBox>
          </Sheet>
        </div>
      </aside>
      <SupportTicketDialog ticket={openTicket} onClose={() => setOpenTicketId(null)} />
    </>
  );
}
