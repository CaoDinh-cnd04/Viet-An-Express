import { useState } from 'react';
import { api, type LogRow, type Page } from '../api';
import { dateTime, resultTone, shortId } from '../format';
import { Icon } from '../icons';
import { Chip, CopyButton, Notice, Pager, useLoad } from '../ui';
import type { PageProps } from './props';

/** "POST /open/v1/shipments" → phương thức + đường dẫn; dòng không theo dạng đó (vd xem secret) để nguyên ở cột đường dẫn. */
const splitEndpoint = (endpoint: string) => {
  const m = /^(GET|POST|PUT|PATCH|DELETE) (.+)$/.exec(endpoint);
  return m ? { method: m[1], path: m[2] } : { method: '', path: endpoint };
};

export function LogsPage({ env }: PageProps) {
  const [errors, setErrors] = useState(false);
  const [date, setDate] = useState('');
  const [q, setQ] = useState('');
  const [query, setQuery] = useState('');
  const [page, setPage] = useState(1);
  const qs = new URLSearchParams({ errors: String(errors), date, q: query, page: String(page) });
  const list = useLoad(() => api<Page<LogRow>>(`/developer/logs?${qs}`).then(r => r.data), `${env}?${qs}`);
  const items = list.data?.items ?? [];

  return (
    <section>
      <div className="ph"><div><h1>Nhật ký API</h1><p>Tra cứu yêu cầu API theo thời gian, mã yêu cầu và trạng thái phản hồi. Gửi mã yêu cầu cho Việt An khi cần hỗ trợ.</p></div></div>
      {list.error && <Notice tone="err">{list.error}</Notice>}
      <div className="card">
        <form className="filters" onSubmit={e => { e.preventDefault(); setQuery(q.trim()); setPage(1); }}>
          <input className="input grow" placeholder="Tìm theo mã yêu cầu hoặc mã đơn…" aria-label="Tìm" value={q} onChange={e => setQ(e.target.value)} onBlur={() => { if (q.trim() !== query) { setQuery(q.trim()); setPage(1); } }} />
          <input className="input" type="date" aria-label="Ngày" value={date} onChange={e => { setDate(e.target.value); setPage(1); }} />
          <select className="input" aria-label="Trạng thái" value={String(errors)} onChange={e => { setErrors(e.target.value === 'true'); setPage(1); }}>
            <option value="false">Mọi trạng thái</option><option value="true">Chỉ lỗi</option>
          </select>
        </form>
        <div className="tblwrap"><table>
          <thead><tr><th>Thời gian</th><th>Phương thức</th><th>Đường dẫn</th><th>Trạng thái</th><th className="num">Thời lượng</th><th>Mã yêu cầu</th></tr></thead>
          <tbody>
            {items.length === 0 && (
              <tr><td colSpan={6}>
                {list.loading ? <div className="empty">Đang tải…</div> : (
                  <div className="empty-state">
                    <span className="empty-ic"><Icon name="file" size={18} /></span>
                    <b>Chưa có dữ liệu nhật ký</b>
                    <p>Khi có yêu cầu API, kết quả sẽ xuất hiện tại đây.</p>
                  </div>
                )}
              </td></tr>
            )}
            {items.map(l => {
              const { method, path } = splitEndpoint(l.endpoint);
              return (
                <tr key={l.requestId}>
                  <td style={{ whiteSpace: 'nowrap' }}>{dateTime(l.at, true)}</td>
                  <td>{method && <span className={`method ${method.toLowerCase()}`}>{method}</span>}</td>
                  <td><span className={method ? 'mono' : undefined}>{path}</span>{l.detail && <div className="hint">{l.detail}</div>}</td>
                  <td><Chip tone={resultTone(l.httpStatus)}>{l.httpStatus} · {l.result}</Chip></td>
                  <td className="num">{l.durationMs} ms</td>
                  <td><CopyButton text={l.requestId} label={shortId(l.requestId)} className="linkbtn mono" /></td>
                </tr>
              );
            })}
          </tbody>
        </table></div>
        {list.data && list.data.total > 0 && <Pager page={list.data.page} pageSize={list.data.pageSize} total={list.data.total} onPage={setPage} />}
      </div>
    </section>
  );
}
