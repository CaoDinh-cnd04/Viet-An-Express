import { useState } from 'react';
import { api, type Page, type ShipmentRow } from '../api';
import { dateTime, shipmentStatus } from '../format';
import { Icon } from '../icons';
import { Chip, Notice, Pager, useLoad } from '../ui';
import { OrderDrawer } from './OrderDrawer';
import type { PageProps } from './props';

// Bộ lọc trạng thái khác nhau: đơn thật lọc theo trạng thái đơn API, đơn thử theo trạng thái giả lập.
const STATUS_OPTIONS = {
  live: [['draft', 'Nháp chờ duyệt'], ['issued', 'Đã cấp bill'], ['cancel_requested', 'Chờ duyệt hủy'], ['cancelled', 'Đã hủy']],
  test: [['created', 'Đã cấp bill'], ['received', 'Đã nhận hàng'], ['in_transit', 'Đang vận chuyển'], ['delivered', 'Đã giao'], ['cancel_requested', 'Chờ duyệt hủy'], ['cancelled', 'Đã hủy']]
} as const;

export function OrdersPage({ env }: PageProps) {
  const [filter, setFilter] = useState({ q: '', status: '', from: '', to: '' });
  const [applied, setApplied] = useState(filter);
  const [page, setPage] = useState(1);
  const [openId, setOpenId] = useState<number | null>(null);
  const [opened, setOpened] = useState<ShipmentRow | null>(null);
  const qs = new URLSearchParams({ ...applied, page: String(page) });
  const list = useLoad(() => api<Page<ShipmentRow>>(`/developer/shipments?${qs}`).then(r => r.data), `${env}?${qs}`);
  const apply = (next = filter) => { setApplied(next); setPage(1); };

  return (
    <section>
      <div className="ph"><div><h1>Đơn hàng</h1><p>Đơn tạo qua API {env === 'test' ? 'trong Sandbox' : 'trong 6 tháng gần nhất'}. Bấm số bill để xem chi tiết, hành trình và in nhãn.</p></div></div>
      {list.error && <Notice tone="err">{list.error}</Notice>}
      <div className="card">
        <form className="filters" onSubmit={e => { e.preventDefault(); apply(); }}>
          <input className="input grow" placeholder="Tìm theo số bill hoặc mã tham chiếu…" aria-label="Tìm đơn" value={filter.q} onChange={e => setFilter({ ...filter, q: e.target.value })} onBlur={() => { if (filter.q !== applied.q) apply(); }} />
          <select className="input" aria-label="Trạng thái" value={filter.status} onChange={e => apply({ ...filter, status: e.target.value })}>
            <option value="">Mọi trạng thái</option>
            {STATUS_OPTIONS[env].map(([v, l]) => <option key={v} value={v}>{l}</option>)}
          </select>
          <input className="input" type="date" aria-label="Từ ngày" value={filter.from} onChange={e => apply({ ...filter, from: e.target.value })} />
          <input className="input" type="date" aria-label="Đến ngày" value={filter.to} onChange={e => apply({ ...filter, to: e.target.value })} />
        </form>
        <div className="tblwrap"><table>
          <thead><tr><th>Bill</th><th>Mã tham chiếu</th><th>Người nhận</th><th>Dịch vụ</th><th>Trạng thái</th><th>Tạo lúc</th></tr></thead>
          <tbody>
            {list.data?.items.length === 0 && (
              <tr><td colSpan={6}>
                {list.loading ? <div className="empty">Đang tải…</div> : (
                  <div className="empty-state">
                    <span className="empty-ic"><Icon name="box" size={18} /></span>
                    <b>Chưa có đơn hàng</b>
                    <p>{env === 'test' ? 'Gọi POST /open/v1/shipments bằng khóa Sandbox, đơn thử sẽ hiện tại đây.' : 'Đơn tạo qua API sẽ hiện tại đây.'}</p>
                  </div>
                )}
              </td></tr>
            )}
            {list.data?.items.map(r => {
              const [label, tone] = shipmentStatus(r.status, r.cancelStatus);
              return (
                <tr key={r.id}>
                  <td><button className="linkbtn mono" onClick={() => { setOpenId(r.id); setOpened(r); }}>{r.billCode ?? 'Chưa cấp bill'}</button></td>
                  <td className="mono">{r.reference}</td>
                  <td>{[r.receiver, r.country].filter(Boolean).join(' · ')}</td>
                  <td>{r.service?.replace('|', ' | ')}</td>
                  <td><Chip tone={tone}>{label}</Chip></td>
                  <td>{dateTime(r.createdAt)}</td>
                </tr>
              );
            })}
          </tbody>
        </table></div>
        {list.data && list.data.total > 0 && <Pager page={list.data.page} pageSize={list.data.pageSize} total={list.data.total} onPage={setPage} />}
      </div>
      {openId != null && opened && (
        // Dòng mới nhất sau khi danh sách tải lại (giả lập / hủy đổi trạng thái); chuyển trang mất dòng thì giữ bản cũ.
        <OrderDrawer env={env} row={list.data?.items.find(r => r.id === openId) ?? opened} onClose={() => setOpenId(null)} onChanged={list.reload} />
      )}
    </section>
  );
}
