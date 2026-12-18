import { useEffect, useState, type FormEvent, type ReactNode } from 'react';
import { api, errorText, type Session } from './api';
import { Notice, PasswordInput } from './ui';

const SLIDES = [
  { title: 'Tạo vận đơn bằng một lệnh gọi', text: 'Gửi đơn từ phần mềm bán hàng, kho hay website — nhận số bill, in nhãn A6 / bill A4 / invoice ngay, không phải nhập tay.' },
  { title: 'Thử thoải mái trong Sandbox', text: 'Đơn thử không vào hệ thống thật, không tính cước. Giả lập nhận hàng, giao hàng, hủy đơn để kiểm tra trước khi chạy thật.' },
  { title: 'Theo dõi mọi đơn ở một nơi', text: 'Đơn tạo qua API, hành trình, yêu cầu hủy và nhật ký từng request — tự tìm lỗi kết nối mà không cần chờ hỗ trợ.' }
];

type View = 'login' | 'register' | 'forgot';

/** Khung chung các màn chưa đăng nhập: giới thiệu bên trái, thẻ bên phải. */
export function AuthLayout({ children, below }: { children: ReactNode; below?: ReactNode }) {
  return (
    <div className="login">
      <Showcase />
      <div className="login-main">
        <div className="auth-col">
          {children}
          {below && <div className="under">{below}</div>}
        </div>
      </div>
    </div>
  );
}

export function LoginPage({ onLogin, expired }: { onLogin: (s: Session, remember: boolean) => void; expired: boolean }) {
  const [view, setView] = useState<View>('login');
  const back = <button type="button" className="linkbtn" onClick={() => setView('login')}>← Quay lại đăng nhập</button>;
  if (view === 'register') return <AuthLayout below={back}><RegisterCard onBack={() => setView('login')} /></AuthLayout>;
  if (view === 'forgot') return <AuthLayout below={back}><ForgotCard /></AuthLayout>;
  return (
    <AuthLayout below={<>Chưa có tài khoản? <button type="button" className="linkbtn" onClick={() => setView('register')}>Đăng ký kết nối API</button></>}>
      <LoginCard onLogin={onLogin} expired={expired} onForgot={() => setView('forgot')} />
    </AuthLayout>
  );
}

function LoginCard({ onLogin, expired, onForgot }: { onLogin: (s: Session, remember: boolean) => void; expired: boolean; onForgot: () => void }) {
  const [account, setAccount] = useState('');
  const [password, setPassword] = useState('');
  const [remember, setRemember] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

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
      <div className="row-between remember">
        <label><input type="checkbox" checked={remember} onChange={e => setRemember(e.target.checked)} /> Ghi nhớ đăng nhập</label>
        <button type="button" className="linkbtn" onClick={onForgot}>Quên mật khẩu?</button>
      </div>
      <button className="btn primary lg" type="submit" disabled={busy}>{busy ? 'Đang đăng nhập…' : 'Đăng nhập'}</button>
    </form>
  );
}

function ForgotCard() {
  return (
    <div className="login-card">
      <h2>Quên mật khẩu</h2>
      <p className="sub">Trang dev chưa tự gửi lại mật khẩu qua email.</p>
      <ol className="auth-steps">
        <li>Liên hệ nhân viên Việt An Express phụ trách bạn, hoặc email <a href="mailto:support@vietanexpress.com">support@vietanexpress.com</a>.</li>
        <li>Việt An cấp lại mật khẩu tạm cho tài khoản của bạn.</li>
        <li>Đăng nhập bằng mật khẩu tạm rồi đặt mật khẩu mới.</li>
      </ol>
      <p className="auth-note">Mật khẩu trang này khác secret key — hệ thống đang gọi API vẫn chạy bình thường.</p>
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
      <div className="brand"><span className="logo-mark">VA</span><div>Việt An Express<small>Developers</small></div></div>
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
function RegisterCard({ onBack }: { onBack: () => void }) {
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
      <div className="login-card">
        <h2>Đã gửi đăng ký</h2>
        <p className="sub">Việt An Express sẽ liên hệ để ký thỏa thuận và cấp tài khoản Sandbox cho bạn.</p>
        <button className="btn primary lg" type="button" onClick={onBack}>Về trang đăng nhập</button>
      </div>
    );
  return (
    <form className="login-card wide" onSubmit={send}>
      <h2>Đăng ký kết nối API</h2>
      <p className="sub">Để lại thông tin, Việt An Express sẽ liên hệ ký thỏa thuận và cấp tài khoản Sandbox.</p>
      {error && <Notice tone="err">{error}</Notice>}
      <div className="form-grid">
        <label className="field full"><span>Tên công ty</span><input className="input" value={f.company} onChange={set('company')} required maxLength={150} autoFocus /></label>
        <label className="field"><span>Người liên hệ</span><input className="input" value={f.name} onChange={set('name')} required maxLength={100} autoComplete="name" /></label>
        <label className="field"><span>Số điện thoại</span><input className="input" value={f.phone} onChange={set('phone')} required minLength={9} maxLength={15} inputMode="tel" autoComplete="tel" /></label>
        <label className="field full"><span>Email</span><input className="input" type="email" value={f.email} onChange={set('email')} autoComplete="email" /></label>
        <label className="field full"><span>Hệ thống đang dùng (không bắt buộc)</span><input className="input" value={f.system} onChange={set('system')} placeholder="Ví dụ: phần mềm kho tự viết, Haravan…" maxLength={200} /></label>
      </div>
      <button className="btn primary lg" disabled={busy}>{busy ? 'Đang gửi…' : 'Gửi đăng ký'}</button>
    </form>
  );
}
