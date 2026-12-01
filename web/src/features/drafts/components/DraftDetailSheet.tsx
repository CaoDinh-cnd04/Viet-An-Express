import { PACKAGE_CATEGORY } from '@/features/order-form';
import { useI18n } from '@/shared/i18n';
import { Sheet, SheetBox, SheetFields, SheetLines, SheetName, SheetRow, SheetTable, SheetTotals } from '@/shared/ui';
import { draftDetail } from '../lib/draft-detail';
import styles from './DraftDetailModal.module.css';

const fmt = (n: number) => n.toLocaleString('en-US', { maximumFractionDigits: 2 });

/**
 * Nội dung chi tiết 1 đơn từ payload của form (người gửi / nhận, dịch vụ, kiện, invoice) — khung riêng từng mục (Sheet "cards").
 * Dùng ở "Xem chi tiết" đơn nháp và xem trước từng dòng khi tạo đơn từ Excel (23/11/2026).
 */
export function DraftDetailSheet({ payload }: { payload: unknown }) {
  const { t } = useI18n();
  const d = draftDetail(payload);
  return (
    <Sheet variant="cards">
      <SheetRow>
        <SheetBox title="Người gửi (Shipper)">
          <SheetName>{d.shipper.name || '—'}</SheetName>
          <SheetLines lines={d.shipper.lines} />
          <SheetFields items={d.shipper.fields} />
        </SheetBox>
        <SheetBox title="Người nhận (Consignee)">
          <SheetName>{d.receiver.name || '—'}</SheetName>
          <SheetLines lines={d.receiver.lines} />
          <SheetFields items={d.receiver.fields} />
        </SheetBox>
      </SheetRow>

      <SheetBox title="Dịch vụ & lô hàng">
        <SheetFields items={d.shipment} columns={4} />
      </SheetBox>

      {d.packages.length > 0 && (
        <SheetBox title="Chi tiết kiện">
          {/* Cột "Nhóm hàng" theo công tắc PACKAGE_CATEGORY của form (đang ẩn từ 16/11/2026) */}
          <SheetTable
            head={PACKAGE_CATEGORY ? ['SL', 'Bao bì', 'Nhóm hàng', 'D × R × C (cm)', 'Cân / kiện'] : ['SL', 'Bao bì', 'D × R × C (cm)', 'Cân / kiện']}
            numeric={PACKAGE_CATEGORY ? [0, 4] : [0, 3]}
            rows={d.packages.map(p => PACKAGE_CATEGORY
              ? [p.qty, t(p.packaging), t(p.category) || '—', p.size || '—', p.weight || '—']
              : [p.qty, t(p.packaging), p.size || '—', p.weight || '—'])}
          />
          {d.packageTotals && (
            <SheetTotals
              items={[
                ['Cân thực', `${fmt(d.packageTotals.grossWeight)} kg`],
                ['Cân quy đổi', `${fmt(d.packageTotals.volumetricWeight)} kg`],
                ['Cân tính cước', `${fmt(d.packageTotals.chargeableWeight)} kg`]
              ]}
            />
          )}
        </SheetBox>
      )}

      {d.items.length > 0 && (
        <SheetBox title="Invoice" aside={d.invoice.map(([, v]) => t(v)).filter(Boolean).join(' · ')}>
          <SheetTable
            head={['#', 'Mô tả hàng hóa', 'Mã HS', 'Xuất xứ', 'SL / ĐVT', 'Đơn giá', 'Thành tiền']}
            numeric={[4, 5, 6]}
            rows={d.items.map((it, i) => [
              i + 1,
              <>
                <div>{it.descEn}</div>
                {it.descVi && <div className={styles.sub}>{it.descVi}</div>}
                {it.manufacturer && <div className={styles.sub}>{it.manufacturer}</div>}
              </>,
              it.hs || '—',
              it.origin || '—',
              it.qty,
              it.price,
              fmt(it.amount)
            ])}
          />
          <SheetTotals
            items={[
              ...(d.shippingFee ? [['Shipping fee', `${fmt(d.shippingFee)} ${d.currency}`] as const] : []),
              ['Tổng giá trị invoice', `${fmt(d.invoiceTotal)} ${d.currency}`]
            ]}
          />
        </SheetBox>
      )}
    </Sheet>
  );
}
