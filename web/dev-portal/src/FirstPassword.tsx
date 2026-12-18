import { useState, type FormEvent } from 'react';
import { api, errorText, type Session } from './api';
import { AuthLayout } from './LoginPage';
import { Notice, PasswordInput } from './ui';

/** Lần đầu đăng nhập bằng mật khẩu tạm quản trị cấp: bắt đổi trước khi vào trong. */
export function FirstPassword({ account, onDone, onLogout }: { account: string; onDone: (token: string) => void; onLogout: () => void }) {
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [again, setAgain] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  // Cùng quy tắc backend (≥ 8 ký tự, có chữ và số) — hiện ngay để khỏi phải bấm Lưu mới biết sai.
  const rules = [
    ['Tối thiểu 8 ký tự', next.length >= 8],
    ['Có chữ cái', /\p{L}/u.test(next)],
    ['Có chữ số', /\d/.test(next)],
    ['Nhập lại khớp', next.length > 0 && next === again]
  ] as const;

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (next !== again) return setError('Mật khẩu nhập lại không khớp');
    setBusy(true);
    setError('');
    try {
      const { data } = await api<Session>('/developer/auth/password', { method: 'POST', body: { current, new: next } });
      onDone(data.token);
    } catch (err) {
      setError(errorText(err));
      setBusy(false);
    }
  }

  return (
    <AuthLayout below={<button type="button" className="linkbtn" onClick={onLogout}>Đăng xuất</button>}>
      <form className="login-card" onSubmit={submit}>
        <h2>Đặt mật khẩu mới</h2>
        <p className="sub">Tài khoản <b className="mono">{account}</b> đang dùng mật khẩu tạm. Đặt mật khẩu của riêng bạn để tiếp tục.</p>
        {error && <Notice tone="err">{error}</Notice>}
        <div className="field"><label htmlFor="cur"><span>Mật khẩu tạm</span></label>
          <PasswordInput id="cur" value={current} onChange={setCurrent} autoComplete="current-password" autoFocus /></div>
        <div className="field"><label htmlFor="new"><span>Mật khẩu mới</span></label>
          <PasswordInput id="new" value={next} onChange={setNext} autoComplete="new-password" /></div>
        <div className="field"><label htmlFor="again"><span>Nhập lại mật khẩu mới</span></label>
          <PasswordInput id="again" value={again} onChange={setAgain} autoComplete="new-password" /></div>
        <ul className="pw-rules" aria-label="Điều kiện mật khẩu">
          {rules.map(([label, ok]) => <li key={label} className={ok ? 'ok' : ''}>{label}</li>)}
        </ul>
        <button className="btn primary lg" disabled={busy}>{busy ? 'Đang lưu…' : 'Lưu và tiếp tục'}</button>
      </form>
    </AuthLayout>
  );
}
