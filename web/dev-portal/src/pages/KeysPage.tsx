import { useState, type FormEvent } from 'react';
import { api, errorText, OPEN_API_URL, type Env } from '../api';
import { date, dateTime, masked } from '../format';
import { Chip, CopyButton, Dialog, Notice, PasswordInput } from '../ui';
import type { PageProps } from './props';

export function KeysPage({ account, env, reloadAccount }: PageProps) {
  const info = account[env];
  const active = info.credentials.find(c => c.active);
  const [secret, setSecret] = useState<string | null>(null);
  const [dialog, setDialog] = useState<'reveal' | 'rotate' | null>(null);
  const [rotated, setRotated] = useState<string | null>(null);
  const test = env === 'test';

  return (
    <section>
      <div className="ph"><div><h1>Khóa API</h1><p>Dùng để ký mọi request. Giữ bí mật như mật khẩu — không đưa vào code phía trình duyệt / app.</p></div></div>
      {!info.enabled || !active ? (
        <div className="card"><div className="empty">
          {test ? 'Chưa có khóa Sandbox đang dùng — liên hệ Việt An Express.' : 'Môi trường thật chưa mở. Thử xong trong Sandbox rồi gửi yêu cầu ở trang Tổng quan.'}
        </div></div>
      ) : (
        <div className="card">
          <div className="card-h">
            <div><h2>{test ? 'Khóa Sandbox' : 'Khóa thật'}</h2>
              <div className="hint">Cấp ngày {date(active.createdAt)} · {active.lastUsedAt ? `dùng lần cuối ${dateTime(active.lastUsedAt)}` : 'chưa dùng'}</div></div>
            <Chip tone="ok">Đang dùng</Chip>
          </div>
          <div className="card-b">
            <dl className="cred">
              <dt>X-VA-Account</dt><dd><div className="val mono">{info.account}</div></dd><dd className="acts"><CopyButton text={info.account} /></dd>
              <dt>Secret key</dt><dd><div className="val mono">{secret ?? masked(active.last4)}</div></dd>
              <dd className="acts">
                {secret ? <button className="btn sm" onClick={() => setSecret(null)}>Ẩn</button> : <button className="btn sm" onClick={() => setDialog('reveal')}>Hiện</button>}
                {secret && <CopyButton text={secret} />}
              </dd>
              <dt>Địa chỉ API</dt><dd><div className="val mono">{OPEN_API_URL}</div></dd><dd className="acts"><CopyButton text={OPEN_API_URL} /></dd>
            </dl>
            <div className="row-between" style={{ marginTop: 16, paddingTop: 14, borderTop: '1px solid var(--line2)' }}>
              <span className="hint">{test ? 'Cấp lại thì khóa cũ ngừng hoạt động ngay.' : 'Mất hoặc lộ khóa thật: liên hệ Việt An Express để cấp lại.'}</span>
              {test && <button className="btn" onClick={() => setDialog('rotate')}>Cấp lại khóa Sandbox</button>}
            </div>
            <p className="hint" style={{ margin: '12px 0 0' }}>Xem secret phải nhập lại mật khẩu đăng nhập; mỗi lần xem được ghi vào nhật ký.</p>
          </div>
        </div>
      )}
      <div className="card">
        <div className="card-h"><h2>Lịch sử khóa</h2></div>
        <div className="tblwrap"><table>
          <thead><tr><th>Khóa</th><th>Cấp ngày</th><th>Thu hồi</th><th>Dùng lần cuối</th><th>Trạng thái</th></tr></thead>
          <tbody>
            {info.credentials.length === 0 && <tr><td colSpan={5} className="empty">Chưa có khóa</td></tr>}
            {info.credentials.map(c => (
              <tr key={c.id}>
                <td className="mono">••••{c.last4}</td><td>{date(c.createdAt)}</td><td>{c.revokedAt ? date(c.revokedAt) : '—'}</td>
                <td>{c.lastUsedAt ? dateTime(c.lastUsedAt) : 'Chưa dùng'}</td>
                <td>{c.active ? <Chip tone="ok">Đang dùng</Chip> : <Chip>Đã thu hồi</Chip>}</td>
              </tr>
            ))}
          </tbody>
        </table></div>
      </div>
      {dialog === 'reveal' && <RevealDialog env={env} onClose={() => setDialog(null)} onSecret={s => { setSecret(s); setDialog(null); }} />}
      {dialog === 'rotate' && <RotateDialog onClose={() => setDialog(null)} onDone={s => { setDialog(null); setRotated(s); setSecret(null); reloadAccount(); }} />}
      {rotated && (
        <Dialog title="Khóa Sandbox mới" onClose={() => setRotated(null)} footer={<><CopyButton text={rotated} className="btn" /><button className="btn primary" onClick={() => setRotated(null)}>Đã lưu</button></>}>
          <p style={{ marginTop: 0 }}>Cập nhật secret mới vào hệ thống của bạn — khóa cũ đã ngừng hoạt động.</p>
          <div className="secret-box">{rotated}</div>
        </Dialog>
      )}
    </section>
  );
}

function RevealDialog({ env, onClose, onSecret }: { env: Env; onClose: () => void; onSecret: (secret: string) => void }) {
  const [password, setPassword] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  async function submit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError('');
    try {
      onSecret((await api<{ secret: string }>('/developer/keys/reveal', { method: 'POST', body: { password } })).data.secret);
    } catch (err) {
      setError(errorText(err));
      setBusy(false);
    }
  }
  return (
    <Dialog title={`Xem secret ${env === 'test' ? 'Sandbox' : 'thật'}`} onClose={onClose}
      footer={<><button className="btn" type="button" onClick={onClose}>Hủy</button><button className="btn primary" form="reveal" disabled={busy}>Xem secret</button></>}>
      <form id="reveal" onSubmit={submit}>
        {error && <Notice tone="err">{error}</Notice>}
        <div className="field"><label htmlFor="rv"><span>Nhập lại mật khẩu đăng nhập</span></label>
          <PasswordInput id="rv" value={password} onChange={setPassword} autoComplete="current-password" autoFocus /></div>
      </form>
    </Dialog>
  );
}

function RotateDialog({ onClose, onDone }: { onClose: () => void; onDone: (secret: string) => void }) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  async function rotate() {
    setBusy(true);
    try {
      onDone((await api<{ secret: string }>('/developer/keys/test/rotate', { method: 'POST' })).data.secret);
    } catch (err) {
      setError(errorText(err));
      setBusy(false);
    }
  }
  return (
    <Dialog title="Cấp lại khóa Sandbox?" onClose={onClose}
      footer={<><button className="btn" onClick={onClose}>Hủy</button><button className="btn primary" disabled={busy} onClick={() => void rotate()}>Cấp lại</button></>}>
      {error && <Notice tone="err">{error}</Notice>}
      <p style={{ margin: 0 }}>Khóa Sandbox đang dùng ngừng hoạt động ngay; hệ thống đang gọi Sandbox phải đổi sang secret mới. Khóa thật không bị ảnh hưởng.</p>
    </Dialog>
  );
}
