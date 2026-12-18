import { useEffect, useState, type ReactNode } from 'react';
import { api, DOCS_URL, session, setExpiredHandler, type Account, type Env } from './api';
import { FirstPassword } from './FirstPassword';
import { Icon, type IconName } from './icons';
import { initials } from './format';
import { LoginPage } from './LoginPage';
import { AccountPage } from './pages/AccountPage';
import { IpsPage } from './pages/IpsPage';
import { KeysPage } from './pages/KeysPage';
import { LogsPage } from './pages/LogsPage';
import { OrdersPage } from './pages/OrdersPage';
import { OverviewPage } from './pages/OverviewPage';
import { useLoad } from './ui';

type PageId = 'overview' | 'keys' | 'ips' | 'orders' | 'logs' | 'account';
const NAV: { group: string; items: (readonly [PageId, string, IconName])[] }[] = [
  { group: '', items: [['overview', 'Tổng quan', 'home']] },
  { group: 'Kết nối', items: [['keys', 'Khóa API', 'key'], ['ips', 'IP được phép', 'shield']] },
  { group: 'Vận hành', items: [['orders', 'Đơn hàng', 'box'], ['logs', 'Nhật ký API', 'file']] },
  { group: 'Tài khoản', items: [['account', 'Thông tin & bảo mật', 'user']] }
];
const PAGE_IDS: string[] = NAV.flatMap(g => g.items.map(i => i[0]));

const readHash = (): PageId => {
  const h = location.hash.replace(/^#\/?/, '');
  return (PAGE_IDS.includes(h) ? h : 'overview') as PageId;
};
const go = (page: PageId) => {
  location.hash = '/' + page;
};

export function App() {
  const [token, setToken] = useState(session.token());
  const [expired, setExpired] = useState(false);
  useEffect(() => setExpiredHandler(() => { session.clear(); setExpired(true); setToken(null); }), []);

  if (!token)
    return <LoginPage expired={expired} onLogin={(s, remember) => { session.save(s.token, remember); setExpired(false); setToken(s.token); }} />;
  const logout = () => { session.clear(); setExpired(false); setToken(null); };
  return <Portal key={token} onLogout={logout} onToken={t => { session.replace(t); setToken(t); }} />;
}

function Portal({ onLogout, onToken }: { onLogout: () => void; onToken: (token: string) => void }) {
  const me = useLoad(() => api<Account>('/developer/me').then(r => r.data), 'me');
  const [env, setEnv] = useState<Env>(session.env());
  const [page, setPage] = useState<PageId>(readHash());
  useEffect(() => {
    const onHash = () => { setPage(readHash()); window.scrollTo(0, 0); };
    window.addEventListener('hashchange', onHash);
    return () => window.removeEventListener('hashchange', onHash);
  }, []);

  const account = me.data;
  // Môi trường đang chọn chưa mở mà môi trường kia mở thì tự chuyển (vd tài khoản mới chỉ có Sandbox).
  const shown: Env = account && !account[env].enabled && account[env === 'test' ? 'live' : 'test'].enabled ? (env === 'test' ? 'live' : 'test') : env;
  useEffect(() => session.setEnv(shown), [shown]);

  if (!account) return <div className="empty" style={{ paddingTop: 80 }}>{me.error ?? 'Đang tải…'}</div>;
  if (account.mustChangePassword) return <FirstPassword account={account.account} onDone={onToken} onLogout={onLogout} />;

  const props = { account, env: shown, reloadAccount: me.reload, onToken };
  const pages: Record<PageId, ReactNode> = {
    overview: <OverviewPage {...props} />, keys: <KeysPage {...props} />, ips: <IpsPage {...props} />,
    orders: <OrdersPage {...props} />, logs: <LogsPage {...props} />, account: <AccountPage {...props} />
  };
  const switchEnv = (e: Env) => { session.setEnv(e); setEnv(e); };

  const group = NAV.find(g => g.items.some(i => i[0] === page));
  const pageLabel = group?.items.find(i => i[0] === page)?.[1];

  return (
    <div className="shell">
      <aside className="side" aria-label="Menu">
        <div className="brand"><span className="logo-mark">VA</span><div>Việt An Express<small>Developers</small></div></div>
        <nav className="nav">
          {NAV.map(g => (
            <div key={g.group}>
              {g.group && <div className="grp">{g.group}</div>}
              {g.items.map(([id, label, icon]) => (
                <a key={id} href={`#/${id}`} className={page === id ? 'on' : ''} aria-current={page === id ? 'page' : undefined}>
                  <Icon name={icon} /><span>{label}</span>{page === id && <Icon name="chevron" size={14} className="chev" />}
                </a>
              ))}
            </div>
          ))}
        </nav>
        <a href="#" className="logout" onClick={e => { e.preventDefault(); onLogout(); }}><Icon name="logout" /><span>Đăng xuất</span></a>
      </aside>
      <div className="content">
        <header className="top">
          {page !== 'account' && <>
          <span className="top-label">Môi trường</span>
          <div className="envsw" role="group" aria-label="Môi trường">
            {(['test', 'live'] as const).map(e => (
              <button key={e} className={`${e}${shown === e ? ' on' : ''}`} aria-pressed={shown === e} disabled={!account[e].enabled}
                title={account[e].enabled ? undefined : 'Chưa mở — Việt An Express mở sau khi bạn thử xong trong Sandbox'} onClick={() => switchEnv(e)}>
                <span className="dot" />{e === 'test' ? 'Sandbox' : 'Thật'}
              </button>
            ))}
          </div>
          </>}
          <div className="spacer" />
          <a className="docs" href={DOCS_URL} target="_blank" rel="noreferrer"><Icon name="book" /><span>Tài liệu API</span><Icon name="external" size={13} /></a>
          <div className="avatar" aria-hidden="true">{initials(account.customerName)}</div>
          <div className="who">{account.customerName}<small className="mono">{account.account}</small></div>
        </header>
        <nav className="mobile-nav" aria-label="Menu">
          <select className="input" value={page} onChange={e => go(e.target.value as PageId)}>
            {NAV.flatMap(g => g.items).map(([id, label]) => <option key={id} value={id}>{label}</option>)}
          </select>
        </nav>
        <main className="main" key={shown}>
          {group?.group && <div className="crumb">{group.group}<Icon name="chevron" size={12} /><b>{pageLabel}</b></div>}
          {pages[page]}
        </main>
      </div>
    </div>
  );
}

