import { useState, type FormEvent } from 'react';
import { api, errorText, type Session } from '../api';
import { date } from '../format';
import { Chip, Notice, PasswordInput } from '../ui';
import type { PageProps } from './props';

export function AccountPage({ account, onToken }: PageProps) {
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [busy, setBusy] = useState(false);
  const [result, setResult] = useState<{ ok: boolean; text: string } | null>(null);

  async function submit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setResult(null);
    try {
      const { data } = await api<Session>('/developer/auth/password', { method: 'POST', body: { current, new: next } });
      // Đổi mật khẩu làm mọi phiên cũ hết hiệu lực — thay token mới (trang tải lại tài khoản).
      onToken(data.token);
    } catch (err) {
      setResult({ ok: false, text: errorText(err) });
      setBusy(false);
    }
  }

  const envChip = (on: boolean) => (on ? <Chip tone="ok">Đang mở</Chip> : <Chip>Chưa mở</Chip>);
  return (
    <section>
      <div className="ph"><div><h1>Thông tin &amp; bảo mật</h1></div></div>
      <div className="grid2">
        <div className="card"><div className="card-h"><h2>Doanh nghiệp</h2></div><div className="card-b">
          <dl className="kv" style={{ margin: 0 }}>
            <dt>Khách hàng</dt><dd>{account.customerName}</dd>
            <dt>Mã khách</dt><dd className="mono">{account.customerCode}</dd>
            <dt>Tài khoản</dt><dd className="mono">{account.account}</dd>
            <dt>Thỏa thuận</dt><dd>{account.agreementNo} · ký {date(account.agreementDate + 'T00:00:00+07:00')}</dd>
            <dt>Sandbox</dt><dd>{envChip(account.test.enabled)}</dd>
            <dt>Thật</dt><dd>{envChip(account.live.enabled)}</dd>
            <dt>Giới hạn</dt><dd>{account.ratePerMinute} request / phút</dd>
          </dl>
          <p className="hint" style={{ margin: '12px 0 0' }}>Đổi thông tin doanh nghiệp, tạm ngưng kết nối: liên hệ Việt An Express.</p>
        </div></div>
        <form className="card" onSubmit={submit}><div className="card-h"><h2>Đổi mật khẩu đăng nhập</h2></div><div className="card-b">
          {result && <Notice tone={result.ok ? 'ok' : 'err'}>{result.text}</Notice>}
          <div className="field"><label htmlFor="cp"><span>Mật khẩu hiện tại</span></label>
            <PasswordInput id="cp" value={current} onChange={setCurrent} autoComplete="current-password" /></div>
          <div className="field"><label htmlFor="np"><span>Mật khẩu mới</span></label>
            <PasswordInput id="np" value={next} onChange={setNext} autoComplete="new-password" /></div>
          <button className="btn primary" disabled={busy}>Lưu mật khẩu</button>
          <p className="hint" style={{ margin: '10px 0 0' }}>Tối thiểu 8 ký tự, có chữ và số. Mật khẩu trang này khác secret key — đổi không ảnh hưởng hệ thống đang gọi API.</p>
        </div></form>
      </div>
    </section>
  );
}
