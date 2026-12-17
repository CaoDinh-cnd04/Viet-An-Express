import { useState, type FormEvent } from 'react';
import { api, errorText } from '../api';
import { date } from '../format';
import { Dialog, Notice } from '../ui';
import type { PageProps } from './props';

export function IpsPage({ account, reloadAccount }: PageProps) {
  const [adding, setAdding] = useState(false);
  const [removing, setRemoving] = useState<string | null>(null);
  const [error, setError] = useState('');

  async function remove(cidr: string) {
    try {
      await api(`/developer/ips?cidr=${encodeURIComponent(cidr)}`, { method: 'DELETE' });
      setRemoving(null);
      reloadAccount();
    } catch (e) {
      setError(errorText(e));
      setRemoving(null);
    }
  }

  return (
    <section>
      <div className="ph">
        <div><h1>IP được phép</h1><p>Chỉ nhận request từ các IP này. Để trống = mọi IP. Áp dụng cho cả Sandbox và Thật.</p></div>
        <button className="btn primary" onClick={() => setAdding(true)} disabled={account.ips.length >= 20}>Thêm IP</button>
      </div>
      {error && <Notice tone="err">{error}</Notice>}
      <div className="card"><div className="tblwrap"><table>
        <thead><tr><th>IP / dải IP</th><th>Ghi chú</th><th>Thêm ngày</th><th /></tr></thead>
        <tbody>
          {account.ips.length === 0 && <tr><td colSpan={4} className="empty">Chưa giới hạn IP — mọi IP gọi được (vẫn phải đúng chữ ký).</td></tr>}
          {account.ips.map(ip => (
            <tr key={ip.cidr}>
              <td className="mono">{ip.cidr}</td><td>{ip.note}</td><td>{date(ip.createdAt)}</td>
              <td className="num"><button className="btn sm danger" onClick={() => setRemoving(ip.cidr)}>Xóa</button></td>
            </tr>
          ))}
        </tbody>
      </table></div></div>
      {adding && <AddIpDialog onClose={() => setAdding(false)} onDone={() => { setAdding(false); reloadAccount(); }} />}
      {removing && (
        <Dialog title="Xóa IP?" onClose={() => setRemoving(null)}
          footer={<><button className="btn" onClick={() => setRemoving(null)}>Hủy</button><button className="btn primary" onClick={() => void remove(removing)}>Xóa</button></>}>
          <p style={{ margin: 0 }}>Request từ <b className="mono">{removing}</b> sẽ bị từ chối ngay{account.ips.length === 1 ? ' — xóa IP cuối cùng thì mọi IP gọi được' : ''}.</p>
        </Dialog>
      )}
    </section>
  );
}

function AddIpDialog({ onClose, onDone }: { onClose: () => void; onDone: () => void }) {
  const [cidr, setCidr] = useState('');
  const [note, setNote] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  async function submit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError('');
    try {
      await api('/developer/ips', { method: 'POST', body: { cidr: cidr.trim(), note: note.trim() } });
      onDone();
    } catch (err) {
      setError(errorText(err));
      setBusy(false);
    }
  }
  return (
    <Dialog title="Thêm IP được phép" onClose={onClose}
      footer={<><button className="btn" type="button" onClick={onClose}>Hủy</button><button className="btn primary" form="ip" disabled={busy}>Lưu</button></>}>
      <form id="ip" onSubmit={submit}>
        {error && <Notice tone="err">{error}</Notice>}
        <label className="field"><span>IP hoặc dải IP</span>
          <input className="input mono" value={cidr} onChange={e => setCidr(e.target.value)} placeholder="203.162.10.25 hoặc 113.161.0.0/24" required autoFocus /></label>
        <label className="field"><span>Ghi chú</span>
          <input className="input" value={note} onChange={e => setNote(e.target.value)} placeholder="Ví dụ: máy chủ kho" maxLength={100} /></label>
        <p className="hint" style={{ margin: 0 }}>Đã có IP trong danh sách thì request từ IP khác bị từ chối ngay khi lưu.</p>
      </form>
    </Dialog>
  );
}
