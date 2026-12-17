import { useEffect, useState, type FormEvent } from 'react';
import { api, errorText, type Session } from './api';
import { Dialog, Notice, PasswordInput } from './ui';

const SLIDES = [
  { title: 'Tạo vận đơn bằng một lệnh gọi', text: 'Gửi đơn từ phần mềm bán hàng, kho hay website — nhận số bill, in nhãn A6 / bill A4 / invoice ngay, không phải nhập tay.' },
  { title: 'Thử thoải mái trong Sandbox', text: 'Đơn thử không vào hệ thống thật, không tính cước. Giả lập nhận hàng, giao hàng, hủy đơn để kiểm tra trước khi chạy thật.' },
  { title: 'Theo dõi mọi đơn ở một nơi', text: 'Đơn tạo qua API, hành trình, yêu cầu hủy và nhật ký từng request — tự tìm lỗi kết nối mà không cần chờ hỗ trợ.' }
];

export function LoginPage({ onLogin, expired }: { onLogin: (s: Session, remember: boolean) => void; expired: boolean }) {
  const [account, setAccount] = useState('');
  const [password, setPassword] = useState('');
  const [remember, setRemember] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [dialog, setDialog] = useState<'register' | 'forgot' | null>(null);

  async function submit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError('');
    try {
      const { data } = await api<Session>('/developer/auth/login', { method: 'POST', body: { account: account.trim(), password, remember }, anonymous: true });
      onLogin(data, remember);
    } catch (err) {
      setError(errorText(err));
      setBusy(false);
    }
  }

  return (
    <div className="login">
      <Showcase />
      <div className="login-main">
        <div style={{ width: '100%', maxWidth: 460 }}>
          <form className="login-card" onSubmit={submit}>
            <h2>Chào mừng trở lại</h2>
            <p className="sub">Đăng nhập bằng tài khoản Việt An Express cấp cho bạn.</p>
            {expired && !error && <Notice tone="err">Phiên đăng nhập đã hết hạn — đăng nhập lại.</Notice>}
            {error && <Notice tone="err">{error}</Notice>}
            <label className="field"><span>Tài khoản</span>
              <input className="input" value={account} onChange={e => setAccount(e.target.value)} placeholder="Ví dụ: VA290774" autoComplete="username" required autoFocus />
            </label>
            <div className="field"><label htmlFor="pw"><span>Mật khẩu</span></label>
              <PasswordInput id="pw" value={password} onChange={setPassword} autoComplete="current-password" placeholder="Nhập mật khẩu" />
            </div>
            <div className="row-between" style={{ margin: '2px 0 24px', fontSize: 14 }}>
              <label style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
                <input type="checkbox" checked={remember} onChange={e => setRemember(e.target.checked)} style={{ width: 17, height: 17 }} /> Ghi nhớ đăng nhập
              </label>
              <button type="button" className="linkbtn" style={{ textDecoration: 'underline' }} onClick={() => setDialog('forgot')}>Quên mật khẩu?</button>
            </div>
            <button className="btn primary lg" type="submit" disabled={busy}>{busy ? 'Đang đăng nhập…' : 'Đăng nhập'}</button>
          </form>
          <div className="under"><button type="button" className="linkbtn" style={{ textDecoration: 'underline' }} onClick={() => setDialog('register')}>Chưa có tài khoản? Đăng ký kết nối API</button></div>
        </div>
      </div>
      {dialog === 'forgot' && (
        <Dialog title="Quên mật khẩu" onClose={() => setDialog(null)} footer={<button className="btn primary" onClick={() => setDialog(null)}>Đã hiểu</button>}>
          <p style={{ marginTop: 0 }}>Liên hệ nhân viên Việt An Express phụ trách bạn hoặc gọi tổng đài để được cấp lại mật khẩu tạm.</p>
          <p className="hint">Mật khẩu trang này khác secret key — hệ thống đang gọi API vẫn chạy bình thường.</p>
        </Dialog>
      )}
      {dialog === 'register' && <RegisterDialog onClose={() => setDialog(null)} />}
    </div>
  );
}

/** Nửa trái: giới thiệu tự chuyển 5 giây (tắt khi người dùng giảm chuyển động). */
function Showcase() {
  const [index, setIndex] = useState(0);
  const [tick, setTick] = useState(0);
  useEffect(() => {
    if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    const t = setInterval(() => setIndex(i => (i + 1) % SLIDES.length), 5000);
    return () => clearInterval(t);
  }, [tick]);
  const slide = SLIDES[index]!;
  return (
    <div className="login-side">
      <div className="logo"><span className="logo-mark">VA</span><span>Việt An <span className="acc2">Developers</span></span></div>
      <div className="slides" aria-live="polite">
        <div className="slide on" key={index}>
          <Illustration index={index} />
          <h2>{slide.title}</h2>
          <p>{slide.text}</p>
        </div>
        <div className="dots" role="group" aria-label="Chọn giới thiệu">
          {SLIDES.map((s, i) => (
            <button key={s.title} className={i === index ? 'on' : ''} aria-label={`Giới thiệu ${i + 1}`} aria-pressed={i === index}
              onClick={() => { setIndex(i); setTick(t => t + 1); }} />
          ))}
        </div>
      </div>
      <div className="side-foot">© {new Date().getFullYear()} Việt An Express | Gửi hàng quốc tế — kết nối tự động.</div>
    </div>
  );
}

const Row = ({ a = 100, b = 100, warn = false, last = false }: { a?: number; b?: number; warn?: boolean; last?: boolean }) => (
  <div className="wrow" style={last ? { border: 0 } : undefined}>
    <div className="bar" style={{ width: `${a}%` }} /><div className="bar" style={{ width: `${b}%` }} /><div className={`pill${warn ? ' w' : ''}`} />
  </div>
);

function Illustration({ index }: { index: number }) {
  return (
    <div className="ill" aria-hidden="true">
      <div className="win">
        <div className="win-bar"><i /><i /><i /></div>
        <div className="win-b">
          {index === 1 && <div className="envpill"><span className="on">Sandbox</span><span>Thật</span></div>}
          <h4>{['Đơn hàng', 'Đơn thử', 'Nhật ký API'][index]}</h4>
          <Row b={70} /><Row a={80} /><Row b={60} warn={index !== 2} /><Row a={75} b={85} /><Row a={65} b={50} last />
        </div>
      </div>
      {index === 0 && (
        <div className="pop code">
          <span className="m"># Tạo vận đơn</span><br /><span className="g">POST</span> /open/v1/shipments<br />
          {'{ '}<span className="y">"reference"</span>: <span className="y">"ORD-10045"</span>,<br />
          {'  '}<span className="y">"service"</span>: {'{ … }'} {'}'}<br />
          <span className="m">→ 200</span> <span className="g">billCode</span>
        </div>
      )}
      {index === 1 && (
        <div className="pop"><b>Khóa API</b><div className="k">VA000000-TEST</div><div className="k">••••••••••••••••</div><div className="go">Chép khóa</div></div>
      )}
      {index === 2 && (
        <div className="pop"><b>Hành trình</b>
          <ul className="tlm"><li>Đang vận chuyển<small>TP.HCM</small></li><li>Đã nhận hàng<small>Kho Việt An</small></li><li>Tạo qua API</li></ul>
        </div>
      )}
    </div>
  );
}

/** Đăng ký kết nối: gửi form liên hệ công khai (/public/contact) → Hỗ trợ & góp ý; tài khoản do quản trị tạo ở CRM. */
function RegisterDialog({ onClose }: { onClose: () => void }) {
  const [f, setF] = useState({ company: '', name: '', phone: '', email: '', system: '' });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [done, setDone] = useState(false);
  const set = (k: keyof typeof f) => (e: { target: { value: string } }) => setF({ ...f, [k]: e.target.value });

  async function send(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError('');
    const message = `[Đăng ký kết nối Open API] Công ty: ${f.company.trim()}. Hệ thống đang dùng: ${f.system.trim() || 'không ghi'}.`;
    try {
      await api('/public/contact', { method: 'POST', body: { name: f.name.trim(), phone: f.phone.trim(), email: f.email.trim(), message }, anonymous: true });
      setDone(true);
    } catch (err) {
      setError(errorText(err));
    } finally {
      setBusy(false);
    }
  }

  if (done)
    return (
      <Dialog title="Đã gửi đăng ký" onClose={onClose} footer={<button className="btn primary" onClick={onClose}>Đóng</button>}>
        <p style={{ marginTop: 0 }}>Việt An Express sẽ liên hệ để ký thỏa thuận và cấp tài khoản Sandbox cho bạn.</p>
      </Dialog>
    );
  return (
    <Dialog title="Đăng ký kết nối API" onClose={onClose}
      footer={<><button className="btn" type="button" onClick={onClose}>Hủy</button><button className="btn primary" form="register" disabled={busy}>{busy ? 'Đang gửi…' : 'Gửi đăng ký'}</button></>}>
      <form id="register" onSubmit={send}>
        {error && <Notice tone="err">{error}</Notice>}
        <label className="field"><span>Tên công ty</span><input className="input" value={f.company} onChange={set('company')} required maxLength={150} autoFocus /></label>
        <label className="field"><span>Người liên hệ</span><input className="input" value={f.name} onChange={set('name')} required maxLength={100} autoComplete="name" /></label>
        <label className="field"><span>Số điện thoại</span><input className="input" value={f.phone} onChange={set('phone')} required minLength={9} maxLength={15} inputMode="tel" autoComplete="tel" /></label>
        <label className="field"><span>Email</span><input className="input" type="email" value={f.email} onChange={set('email')} autoComplete="email" /></label>
        <label className="field"><span>Hệ thống đang dùng (không bắt buộc)</span><input className="input" value={f.system} onChange={set('system')} placeholder="Ví dụ: phần mềm kho tự viết, Haravan…" maxLength={200} /></label>
      </form>
    </Dialog>
  );
}
