import { useState, type FormEvent } from 'react';
import { api, errorText, type Session } from '../api';
import { date } from '../format';
import { Icon } from '../icons';
import { Dialog, Notice, PasswordInput } from '../ui';
import type { PageProps } from './props';

export function AccountPage({ account, onToken }: PageProps) {
  const [changing, setChanging] = useState(false);
  return (
    <section>
      <div className="ph"><div><h1>Thông tin &amp; bảo mật</h1><p>Xem thông tin tài khoản và quản lý mật khẩu đăng nhập.</p></div></div>

      <div className="card">
        <div className="card-h"><div><h2>Thông tin tài khoản</h2><div className="hint">Thông tin nhận diện tài khoản nhà phát triển.</div></div></div>
        <dl className="fields">
          <div><dt>Tên khách hàng</dt><dd>{account.customerName}</dd></div>
          <div><dt>Mã tài khoản</dt><dd className="mono">{account.account}</dd></div>
          <div><dt>Thỏa thuận Open API</dt><dd>{account.agreementNo} · ký {date(account.agreementDate + 'T00:00:00+07:00')}</dd></div>
          <div><dt>Giới hạn</dt><dd>{account.ratePerMinute} request / phút</dd></div>
        </dl>
      </div>

      <div className="card">
        <div className="card-h"><h2>Bảo mật đăng nhập</h2></div>
        <div className="setting">
          <span className="tile"><Icon name="key" /></span>
          <div><b>Mật khẩu</b><p>Dùng mật khẩu riêng cho tài khoản nhà phát triển. Đổi mật khẩu không ảnh hưởng secret key.</p></div>
          <button className="btn primary" onClick={() => setChanging(true)}>Đổi mật khẩu</button>
        </div>
      </div>

      <div className="tip"><Icon name="shieldCheck" /><span>Giữ bí mật secret key. Nếu nghi ngờ khóa bị lộ, cấp lại ở trang <a href="#/keys">Khóa API</a>.</span></div>

      {changing && <ChangePasswordDialog onClose={() => setChanging(false)} onToken={onToken} />}
    </section>
  );
}

function ChangePasswordDialog({ onClose, onToken }: { onClose: () => void; onToken: (token: string) => void }) {
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  async function submit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError('');
    try {
      const { data } = await api<Session>('/developer/auth/password', { method: 'POST', body: { current, new: next } });
      // Đổi mật khẩu làm mọi phiên cũ hết hiệu lực — thay token mới (trang tải lại tài khoản).
      onToken(data.token);
    } catch (err) {
      setError(errorText(err));
      setBusy(false);
    }
  }

  return (
    <Dialog title="Đổi mật khẩu" onClose={onClose}
      footer={<><button className="btn" type="button" onClick={onClose}>Hủy</button><button className="btn primary" form="cpw" disabled={busy}>Lưu mật khẩu</button></>}>
      <form id="cpw" onSubmit={submit}>
        {error && <Notice tone="err">{error}</Notice>}
        <div className="field"><label htmlFor="cp"><span>Mật khẩu hiện tại</span></label>
          <PasswordInput id="cp" value={current} onChange={setCurrent} autoComplete="current-password" autoFocus /></div>
        <div className="field"><label htmlFor="np"><span>Mật khẩu mới</span></label>
          <PasswordInput id="np" value={next} onChange={setNext} autoComplete="new-password" /></div>
        <p className="hint" style={{ margin: 0 }}>Tối thiểu 8 ký tự, có chữ và số. Các máy đang đăng nhập sẽ phải đăng nhập lại.</p>
      </form>
    </Dialog>
  );
}
