import { useState } from 'react';
import { api, type LogRow, type Page } from '../api';
import { dateTime, resultTone, shortId } from '../format';
import { Chip, CopyButton, Notice, Pager, useLoad } from '../ui';
import type { PageProps } from './props';

export function LogsPage({ env }: PageProps) {
  const [errors, setErrors] = useState(false);
  const [date, setDate] = useState('');
  const [q, setQ] = useState('');
  const [query, setQuery] = useState('');
  const [page, setPage] = useState(1);
  const qs = new URLSearchParams({ errors: String(errors), date, q: query, page: String(page) });
  const list = useLoad(() => api<Page<LogRow>>(`/developer/logs?${qs}`).then(r => r.data), `${env}?${qs}`);

  return (
    <section>
      <div className="ph"><div><h1>Nhật ký API</h1><p>Request gọi vào {env === 'test' ? 'Sandbox' : 'môi trường thật'}. Gửi <b>Mã request</b> cho Việt An khi cần hỗ trợ.</p></div></div>
      {list.error && <Notice tone="err">{list.error}</Notice>}
      <div className="card">
        <form className="filters" onSubmit={e => { e.preventDefault(); setQuery(q.trim()); setPage(1); }}>
          <select className="input" aria-label="Kết quả" value={String(errors)} onChange={e => { setErrors(e.target.value === 'true'); setPage(1); }}>
            <option value="false">Mọi kết quả</option><option value="true">Chỉ lỗi</option>
          </select>
          <input className="input" type="date" aria-label="Ngày" value={date} onChange={e => { setDate(e.target.value); setPage(1); }} />
          <input className="input" placeholder="Mã request / mã đơn" aria-label="Tìm" value={q} onChange={e => setQ(e.target.value)} />
          <button className="btn">Tìm</button>
        </form>
        <div className="tblwrap"><table>
          <thead><tr><th>Thời gian</th><th>API</th><th>HTTP</th><th>Kết quả</th><th className="num">ms</th><th>Chi tiết</th><th>Mã request</th></tr></thead>
          <tbody>
            {list.data?.items.length === 0 && <tr><td colSpan={7} className="empty">{list.loading ? 'Đang tải…' : 'Chưa có request'}</td></tr>}
            {list.data?.items.map(l => (
              <tr key={l.requestId}>
                <td style={{ whiteSpace: 'nowrap' }}>{dateTime(l.at, true)}</td>
                <td className={/^(GET|POST|PUT|DELETE) /.test(l.endpoint) ? "mono" : undefined}>{l.endpoint}</td>
                <td>{l.httpStatus}</td>
                <td><Chip tone={resultTone(l.httpStatus)}>{l.result}</Chip></td>
                <td className="num">{l.durationMs}</td>
                <td>{l.detail}</td>
                <td><CopyButton text={l.requestId} label={shortId(l.requestId)} className="linkbtn mono" /></td>
              </tr>
            ))}
          </tbody>
        </table></div>
        {list.data && <Pager page={list.data.page} pageSize={list.data.pageSize} total={list.data.total} onPage={setPage} />}
      </div>
    </section>
  );
}
