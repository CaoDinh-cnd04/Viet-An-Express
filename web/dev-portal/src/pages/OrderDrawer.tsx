import { useEffect, useRef, useState } from 'react';
import { api, errorText, type Env, type ShipmentRow } from '../api';
import { dateTime, shipmentStatus } from '../format';
import { Chip, Dialog, Notice, useLoad } from '../ui';

type Party = { company?: string; contact?: string; phone?: string; address?: string; address1?: string; city?: string; postalCode?: string; countryCode?: string };
type Detail = {
  reference: string; status: string; billCode: string | null; billCodes: string[]; trackingStatus: string | null; shipmentType?: string;
  service?: { carrier?: string; hub?: string }; pieces?: number; grossWeightKg?: number; chargeableWeightKg?: number;
  shipper?: Party; receiver?: Party; invoice?: { currency?: string; items?: { quantity?: number; unitPrice?: number }[] } | null;
};
type TrackEvent = { time: string | null; status: string; description: string | null; location: string | null };

const SIMULATE = [['RECEIVED', 'Đã nhận hàng'], ['IN_TRANSIT', 'Đang vận chuyển'], ['DELIVERED', 'Đã giao']] as const;
const LABELS = [['BILL_A4', 'In bill A4'], ['LABEL_A6', 'Nhãn A6'], ['INVOICE', 'Invoice']] as const;
const num = (n: number | undefined, digits = 2) => (n ?? 0).toLocaleString('vi-VN', { maximumFractionDigits: digits });

export function OrderDrawer({ env, row, onClose, onChanged }: { env: Env; row: ShipmentRow; onClose: () => void; onChanged: () => void }) {
  const [tick, setTick] = useState(0);
  const detail = useLoad(() => api<Detail>(`/developer/shipments/${row.id}`).then(r => r.data), `${row.id}:${tick}`);
  const bill = row.billCode;
  const track = useLoad(
    () => (bill ? api<{ events: TrackEvent[] }>(`/developer/tracking/${encodeURIComponent(bill)}`).then(r => r.data.events) : Promise.resolve([])),
    `${bill}:${tick}`
  );
  const [busy, setBusy] = useState(false);
  const [msg, setMsg] = useState<{ ok: boolean; text: string } | null>(null);
  const [cancelling, setCancelling] = useState(false);
  const closeRef = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    closeRef.current?.focus();
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && !cancelling && onClose();
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [onClose, cancelling]);

  const changed = (text: string) => { setMsg({ ok: true, text }); setTick(t => t + 1); onChanged(); };
  async function run(action: () => Promise<string | undefined>, fallback: string) {
    setBusy(true);
    setMsg(null);
    try {
      changed((await action()) ?? fallback);
    } catch (e) {
      setMsg({ ok: false, text: errorText(e) });
    } finally {
      setBusy(false);
    }
  }

  async function print(type: string) {
    if (!bill) return;
    // Mở tab trước khi gọi API để trình duyệt không chặn cửa sổ bật lên.
    const tab = window.open('', '_blank');
    try {
      const { data } = await api<{ url: string; skipped: { reason: string }[] }>('/developer/labels', { method: 'POST', body: { billCodes: [bill], types: [type] } });
      if (data.skipped.length > 0) {
        tab?.close();
        setMsg({ ok: false, text: data.skipped[0]!.reason });
      } else if (tab) tab.location.href = data.url;
    } catch (e) {
      tab?.close();
      setMsg({ ok: false, text: errorText(e) });
    }
  }

  const d = detail.data;
  const [label, tone] = shipmentStatus(row.status, row.cancelStatus);
  const cancelled = row.status === 'CANCELLED';
  const canCancel = !cancelled && row.cancelStatus !== 'PENDING' && row.status !== 'DELIVERED';
  const r = d?.receiver;
  const invoiceTotal = d?.invoice?.items?.reduce((s, i) => s + (i.quantity ?? 0) * (i.unitPrice ?? 0), 0);

  return (
    <>
      <div className="scrim open" onClick={onClose} />
      <aside className="drawer open" aria-label="Chi tiết đơn" role="dialog" aria-modal="true">
        <div className="drawer-h">
          <div><div className="hint">Vận đơn</div><h3 className="mono">{bill ?? 'Chưa cấp bill'}</h3></div>
          <button ref={closeRef} className="btn sm" onClick={onClose}>Đóng</button>
        </div>
        <div className="drawer-b">
          {msg && <Notice tone={msg.ok ? 'ok' : 'err'}>{msg.text}</Notice>}
          {env === 'test' && bill && !cancelled && (
            <div className="sim">
              <div className="sec-t">GIẢ LẬP (CHỈ SANDBOX)</div>
              <div className="acts" style={{ flexWrap: 'wrap' }}>
                {SIMULATE.map(([s, l]) => (
                  <button key={s} className="btn sm" disabled={busy} onClick={() => void run(() => sandbox(bill, s), `Đã giả lập: ${l}`)}>{l}</button>
                ))}
                {row.cancelStatus === 'PENDING' && <>
                  <button className="btn sm" disabled={busy} onClick={() => void run(() => sandbox(bill, 'CANCELLED'), 'Đã giả lập duyệt hủy')}>Duyệt hủy</button>
                  <button className="btn sm" disabled={busy} onClick={() => void run(() => sandbox(bill, 'CANCEL_REJECTED'), 'Đã giả lập từ chối hủy')}>Từ chối hủy</button>
                </>}
              </div>
            </div>
          )}
          <div className="sec-t">THÔNG TIN</div>
          {detail.error && <Notice tone="err">{detail.error}</Notice>}
          <dl className="kv">
            <dt>Mã tham chiếu</dt><dd className="mono">{row.reference}</dd>
            <dt>Trạng thái</dt><dd><Chip tone={tone}>{label}</Chip></dd>
            {d?.billCodes && d.billCodes.length > 1 && <><dt>Các bill</dt><dd className="mono">{d.billCodes.join(', ')}</dd></>}
            <dt>Dịch vụ</dt><dd>{d?.service ? `${d.service.carrier ?? ''} | ${d.service.hub ?? ''}` : row.service}</dd>
            {d?.shipper && <><dt>Người gửi</dt><dd>{[d.shipper.company || d.shipper.contact, d.shipper.phone].filter(Boolean).join(' · ')}</dd></>}
            <dt>Người nhận</dt>
            <dd>{r ? [r.contact || r.company, [r.address1, r.city, r.postalCode, r.countryCode].filter(Boolean).join(', ')].filter(Boolean).join(' · ') : row.receiver}</dd>
            {d?.pieces != null && <><dt>Kiện / cân</dt><dd>{d.pieces} kiện · {num(d.grossWeightKg)} kg (tính cước {num(d.chargeableWeightKg)} kg)</dd></>}
            {d?.invoice?.items && <><dt>Invoice</dt><dd>{d.invoice.items.length} mặt hàng · {num(invoiceTotal)} {d.invoice.currency}</dd></>}
          </dl>
          {bill && <>
            <div className="sec-t">HÀNH TRÌNH</div>
            {track.error && <Notice tone="err">{track.error}</Notice>}
            <ul className="tl">
              {track.data?.length === 0 && <li>Chưa có hành trình</li>}
              {track.data?.map((e, i) => (
                <li key={i}>{e.description ?? e.status}<small>{[dateTime(e.time), e.location].filter(Boolean).join(' · ')}</small></li>
              ))}
            </ul>
          </>}
        </div>
        <div className="drawer-f">
          {bill && !cancelled && LABELS.map(([t, l], i) => (
            <button key={t} className={i === 0 ? 'btn primary' : 'btn'} onClick={() => void print(t)}>{l}</button>
          ))}
          {canCancel && <button className="btn danger" style={{ marginLeft: 'auto' }} onClick={() => setCancelling(true)}>{bill ? 'Yêu cầu hủy' : 'Hủy nháp'}</button>}
        </div>
      </aside>
      {cancelling && (
        <CancelDialog draft={!bill} onClose={() => setCancelling(false)}
          onSubmit={reason => run(async () => {
            const path = bill ? `/developer/shipments/${encodeURIComponent(bill)}/cancel` : `/developer/shipments/draft/${row.id}/cancel`;
            setCancelling(false);
            return (await api(path, { method: 'POST', body: { reason } })).message;
          }, 'Đã gửi yêu cầu hủy')} />
      )}
    </>
  );
}

// Giả lập trả "Thành công" chung — để hiện câu riêng của từng nút.
const sandbox = async (bill: string, status: string) => {
  await api(`/developer/sandbox/${encodeURIComponent(bill)}/events`, { method: 'POST', body: { status } });
  return undefined;
};

function CancelDialog({ draft, onClose, onSubmit }: { draft: boolean; onClose: () => void; onSubmit: (reason: string) => Promise<void> }) {
  const [reason, setReason] = useState('');
  return (
    <Dialog title={draft ? 'Hủy đơn nháp?' : 'Yêu cầu hủy đơn?'} onClose={onClose}
      footer={<><button className="btn" onClick={onClose}>Không</button><button className="btn primary" disabled={!reason.trim()} onClick={() => void onSubmit(reason.trim())}>Gửi</button></>}>
      <p style={{ marginTop: 0 }}>{draft ? 'Đơn nháp bị hủy ngay.' : 'Đơn chưa đi thì Việt An duyệt hủy; đã nhận hàng thì có thể bị từ chối.'}</p>
      <label className="field"><span>Lý do</span>
        <textarea className="input" value={reason} onChange={e => setReason(e.target.value)} maxLength={500} autoFocus /></label>
    </Dialog>
  );
}
