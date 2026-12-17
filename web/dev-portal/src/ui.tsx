import { useEffect, useRef, useState, type ReactNode } from 'react';
import { errorText } from './api';
import type { Tone } from './format';

export const Chip = ({ tone = '', children }: { tone?: Tone; children: ReactNode }) => <span className={`chip ${tone}`}>{children}</span>;

/** Nút chép: đổi chữ "Đã chép" 1,5 giây. */
export function CopyButton({ text, label = 'Chép', className = 'btn sm' }: { text: string; label?: string; className?: string }) {
  const [done, setDone] = useState(false);
  useEffect(() => {
    if (!done) return;
    const t = setTimeout(() => setDone(false), 1500);
    return () => clearTimeout(t);
  }, [done]);
  return (
    <button type="button" className={className} onClick={() => void navigator.clipboard.writeText(text).then(() => setDone(true))}>
      {done ? 'Đã chép' : label}
    </button>
  );
}

/** Tải dữ liệu theo `key`; đổi key (môi trường, bộ lọc) hoặc gọi reload() thì tải lại. */
export function useLoad<T>(load: () => Promise<T>, key: string) {
  const [state, setState] = useState<{ data?: T; error?: string; loading: boolean }>({ loading: true });
  const [tick, setTick] = useState(0);
  // Hàm tải mới nhất giữ ở ref — chỉ key / reload mới làm tải lại, không phải mỗi lần render.
  const loadRef = useRef(load);
  useEffect(() => {
    loadRef.current = load;
  });
  useEffect(() => {
    let alive = true;
    setState(s => ({ data: s.data, loading: true }));
    loadRef.current().then(
      data => alive && setState({ data, loading: false }),
      (e: unknown) => alive && setState({ loading: false, error: errorText(e) })
    );
    return () => {
      alive = false;
    };
  }, [key, tick]);
  return { ...state, reload: () => setTick(t => t + 1) };
}

/** Hộp thoại dùng <dialog> gốc: Esc đóng, giữ focus trong hộp. */
export function Dialog({ title, onClose, children, footer }: { title: string; onClose: () => void; children: ReactNode; footer: ReactNode }) {
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const d = ref.current;
    d?.showModal();
    return () => d?.close();
  }, []);
  return (
    <dialog ref={ref} className="dialog" onCancel={e => { e.preventDefault(); onClose(); }} aria-label={title}>
      <div className="dialog-h"><h3>{title}</h3></div>
      <div className="dialog-b">{children}</div>
      <div className="dialog-f">{footer}</div>
    </dialog>
  );
}

export const Notice = ({ tone, children }: { tone: 'ok' | 'err'; children: ReactNode }) => (
  <div className={`notice ${tone}`} role={tone === 'err' ? 'alert' : 'status'}>{children}</div>
);

/** Ô mật khẩu có nút Hiện / Ẩn. */
export function PasswordInput(props: { id: string; value: string; onChange: (v: string) => void; autoComplete: string; placeholder?: string; autoFocus?: boolean }) {
  const [shown, setShown] = useState(false);
  return (
    <div className="pw">
      <input id={props.id} className="input" type={shown ? 'text' : 'password'} value={props.value} autoComplete={props.autoComplete}
        placeholder={props.placeholder} autoFocus={props.autoFocus} onChange={e => props.onChange(e.target.value)} required />
      <button type="button" onClick={() => setShown(s => !s)} aria-label={shown ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'}>{shown ? 'Ẩn' : 'Hiện'}</button>
    </div>
  );
}

export function Pager({ page, pageSize, total, onPage }: { page: number; pageSize: number; total: number; onPage: (p: number) => void }) {
  const from = total === 0 ? 0 : (page - 1) * pageSize + 1;
  const to = Math.min(page * pageSize, total);
  return (
    <div className="row-between pager">
      <span className="hint">{from}–{to} trong {total}</span>
      <div className="acts">
        <button className="btn sm" disabled={page <= 1} onClick={() => onPage(page - 1)}>Trước</button>
        <button className="btn sm" disabled={to >= total} onClick={() => onPage(page + 1)}>Sau</button>
      </div>
    </div>
  );
}
