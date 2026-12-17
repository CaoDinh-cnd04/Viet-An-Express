import { useState } from 'react';
import { api, DOCS_URL, errorText, OPEN_API_URL, type Overview } from '../api';
import { Chip, CopyButton, Dialog, Notice, useLoad } from '../ui';
import type { PageProps } from './props';
import { samples, type SampleLang } from './samples';

export function OverviewPage({ account, env }: PageProps) {
  const overview = useLoad(() => api<Overview>('/developer/overview').then(r => r.data), env);
  const [lang, setLang] = useState<SampleLang>('cURL');
  const [asking, setAsking] = useState(false);
  const o = overview.data;
  const acc = account[env].account;
  const steps = o
    ? [
        { done: o.steps.keyIssued, t: 'Lấy tài khoản và secret key', d: 'Trang Khóa API — bấm Hiện để xem secret.', act: <a href="#/keys">Mở</a> },
        { done: o.steps.calledApi, t: 'Ký request và gọi thử danh mục dịch vụ', d: 'GET /open/v1/services trả SUCCESS (mẫu code bên cạnh).', act: null },
        { done: o.steps.firstOrder, t: 'Tạo đơn thử đầu tiên', d: 'POST /open/v1/shipments trong Sandbox.', act: <a href="#/orders">Xem</a> },
        { done: o.steps.simulated, t: 'Giả lập trạng thái và thử tracking', d: 'Mở 1 đơn thử → Giả lập → Đã giao, rồi gọi GET /open/v1/tracking.', act: <a href="#/orders">Thử</a> },
        {
          done: o.steps.liveEnabled, t: 'Yêu cầu mở môi trường thật', d: 'Việt An kiểm tra đơn thử rồi cấp khóa thật.',
          act: o.steps.liveEnabled ? null : <button className="btn sm primary" onClick={() => setAsking(true)}>Gửi yêu cầu</button>
        }
      ]
    : [];
  const doneCount = steps.filter(s => s.done).length;
  const errorRate = o && o.requests24h > 0 ? ((o.errors24h / o.requests24h) * 100).toLocaleString('vi-VN', { maximumFractionDigits: 1 }) + '%' : '0%';

  return (
    <section>
      <div className="ph">
        <div><h1>Tổng quan</h1><p>Chào mừng, {account.customerName}.</p></div>
        <a className="btn" href={DOCS_URL} target="_blank" rel="noreferrer" style={{ display: 'inline-flex', alignItems: 'center' }}>Xem tài liệu</a>
      </div>
      {overview.error && <Notice tone="err">{overview.error}</Notice>}
      <div className="stats">
        <div className="stat"><span>Đơn tạo hôm nay</span><b>{o?.ordersToday ?? '–'}</b><small>{o ? `${o.orders30Days} đơn trong 30 ngày` : ''}</small></div>
        <div className="stat"><span>Request 24 giờ</span><b>{o?.requests24h ?? '–'}</b><small>giới hạn {account.ratePerMinute} / phút</small></div>
        <div className="stat"><span>Tỉ lệ lỗi 24 giờ</span><b>{o ? errorRate : '–'}</b>
          <small className={o?.errors24h ? 'bad' : ''}>{o?.errors24h ? <a href="#/logs" style={{ color: 'inherit' }}>{o.errors24h} lỗi — xem nhật ký</a> : 'không có lỗi'}</small></div>
        <div className="stat"><span>Khi gửi đơn</span><b style={{ fontSize: 17, marginTop: 8 }}>{account.issueBill ? 'Cấp bill ngay' : 'Nháp chờ duyệt'}</b><small>{env === 'test' ? 'Sandbox' : 'Thật'}</small></div>
      </div>
      <div className="grid2">
        <div className="card">
          <div className="card-h">
            <div><h2>Bắt đầu nhanh</h2><div className="hint">Hoàn tất các bước trong Sandbox rồi yêu cầu môi trường thật.</div></div>
            {o && <Chip tone={doneCount === steps.length ? 'ok' : 'warn'}>{doneCount} / {steps.length}</Chip>}
          </div>
          <div className="card-b" style={{ paddingTop: 4, paddingBottom: 4 }}>
            <ol className="steps">
              {steps.map((s, i) => (
                <li key={s.t} className={s.done ? 'done' : ''}>
                  <span className="ck" aria-label={s.done ? 'Đã xong' : `Bước ${i + 1}`}>{s.done ? '✓' : i + 1}</span>
                  <div><div className="t">{s.t}</div><div className="d">{s.d}</div></div>
                  {s.act ?? <span />}
                </li>
              ))}
            </ol>
          </div>
        </div>
        <div>
          <div className="code">
            <div className="code-h">
              <div className="code-tabs" role="tablist" aria-label="Ngôn ngữ mẫu">
                {(Object.keys(samples) as SampleLang[]).map(l => (
                  <button key={l} role="tab" aria-selected={lang === l} className={lang === l ? 'on' : ''} onClick={() => setLang(l)}>{l}</button>
                ))}
              </div>
              <CopyButton text={samples[lang](acc)} className="btn" />
            </div>
            <pre className="mono">{samples[lang](acc)}</pre>
          </div>
          <div className="card" style={{ marginTop: 16 }}>
            <div className="card-h"><h2>Thông tin kết nối</h2><a href="#/keys">Quản lý khóa</a></div>
            <div className="card-b">
              <dl className="kv" style={{ margin: 0 }}>
                <dt>Địa chỉ API</dt><dd className="mono">{OPEN_API_URL}</dd>
                <dt>Tài khoản</dt><dd className="mono">{acc}</dd>
                <dt>Trạng thái</dt><dd>{account.active ? <Chip tone="ok">Đang hoạt động</Chip> : <Chip tone="err">Tạm ngưng</Chip>}</dd>
              </dl>
            </div>
          </div>
        </div>
      </div>
      {asking && <LiveRequestDialog onClose={() => setAsking(false)} />}
    </section>
  );
}

function LiveRequestDialog({ onClose }: { onClose: () => void }) {
  const [note, setNote] = useState('');
  const [busy, setBusy] = useState(false);
  const [result, setResult] = useState<{ ok: boolean; text: string } | null>(null);
  async function send() {
    setBusy(true);
    try {
      const r = await api<{ requestNo: string }>('/developer/live-request', { method: 'POST', body: { note } });
      setResult({ ok: true, text: `${r.message ?? 'Đã gửi yêu cầu'} (mã yêu cầu ${r.data.requestNo}).` });
    } catch (e) {
      setResult({ ok: false, text: errorText(e) });
    } finally {
      setBusy(false);
    }
  }
  return (
    <Dialog title="Yêu cầu mở môi trường thật" onClose={onClose}
      footer={result?.ok ? <button className="btn primary" onClick={onClose}>Đóng</button>
        : <><button className="btn" onClick={onClose}>Hủy</button><button className="btn primary" disabled={busy} onClick={() => void send()}>{busy ? 'Đang gửi…' : 'Gửi yêu cầu'}</button></>}>
      {result && <Notice tone={result.ok ? 'ok' : 'err'}>{result.text}</Notice>}
      {!result?.ok && (
        <label className="field"><span>Ghi chú cho Việt An (không bắt buộc)</span>
          <textarea className="input" value={note} onChange={e => setNote(e.target.value)} maxLength={1000} placeholder="Ví dụ: đã thử tạo đơn, in nhãn, hủy đơn; dự kiến chạy thật từ 01/01" />
        </label>
      )}
    </Dialog>
  );
}

