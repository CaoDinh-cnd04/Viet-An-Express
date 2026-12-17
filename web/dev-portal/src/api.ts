// Gọi backend /api/v1/developer/* — phiên ở header X-VA-Dev-Token, môi trường ở X-VA-Env (test | live).
export type Env = 'test' | 'live';

const BASE = (import.meta.env.VITE_API_BASE_URL as string | undefined) ?? '/api/v1';
/** Địa chỉ Open API khách gọi (hiện ở trang Khóa / Tổng quan). */
export const OPEN_API_URL = (import.meta.env.VITE_OPEN_API_URL as string | undefined) ?? 'https://api.vietanexpress.com.vn/open/v1';
export const DOCS_URL = '/tai-lieu.html';

const TOKEN = 'va_dev_token';
const ENV = 'va_dev_env';

export const session = {
  token: (): string | null => sessionStorage.getItem(TOKEN) ?? localStorage.getItem(TOKEN),
  /** Ghi nhớ đăng nhập = localStorage (14 ngày, backend tự hết hạn); không = sessionStorage (đóng trình duyệt là mất). */
  save(token: string, remember: boolean) {
    this.clear();
    (remember ? localStorage : sessionStorage).setItem(TOKEN, token);
  },
  /** Token mới sau khi đổi mật khẩu — giữ nơi lưu cũ. */
  replace(token: string) {
    (localStorage.getItem(TOKEN) != null ? localStorage : sessionStorage).setItem(TOKEN, token);
  },
  clear() {
    sessionStorage.removeItem(TOKEN);
    localStorage.removeItem(TOKEN);
  },
  env: (): Env => (localStorage.getItem(ENV) === 'live' ? 'live' : 'test'),
  setEnv: (env: Env) => localStorage.setItem(ENV, env)
};

export class ApiError extends Error {
  constructor(message: string, readonly status: number) {
    super(message);
  }
}

let onExpired = () => {};
export const setExpiredHandler = (fn: () => void) => {
  onExpired = fn;
};

type Options = { method?: string; body?: unknown; anonymous?: boolean };

/** Trả `{ data, message }` — dạng của cả cửa portal lẫn cửa Open API (`{ code, message, data }`). */
export async function api<T>(path: string, { method = 'GET', body, anonymous }: Options = {}): Promise<{ data: T; message?: string }> {
  const headers: Record<string, string> = { 'X-VA-Env': session.env() };
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  const token = session.token();
  if (token && !anonymous) headers['X-VA-Dev-Token'] = token;

  let res: Response;
  try {
    res = await fetch(BASE + path, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
  } catch {
    throw new ApiError('Không kết nối được máy chủ — kiểm tra mạng rồi thử lại', 0);
  }
  const json = (await res.json().catch(() => ({}))) as Record<string, unknown>;
  if (res.ok) return { data: json.data as T, message: json.message as string | undefined };
  if (res.status === 401 && !anonymous) onExpired();
  throw new ApiError(errorMessage(res.status, json), res.status);
}

export function errorMessage(status: number, json: Record<string, unknown>): string {
  if (status === 429) return 'Thao tác quá nhanh — đợi 1 phút rồi thử lại';
  const first = Array.isArray(json.errors) ? (json.errors[0] as { message?: string } | undefined)?.message : undefined;
  const main = (json.detail ?? json.message ?? json.title) as string | undefined;
  return [main, first].filter(Boolean).join(': ') || `Lỗi ${status}`;
}

export const errorText = (e: unknown) => (e instanceof Error ? e.message : 'Có lỗi xảy ra');

// ===== Kiểu dữ liệu (khớp DeveloperPortal/DevPortalDtos.cs) =====
export type Credential = { id: number; last4: string; active: boolean; createdAt: string; revokedAt: string | null; lastUsedAt: string | null };
export type EnvInfo = { enabled: boolean; account: string; credentials: Credential[] };
export type Ip = { cidr: string; note: string | null; createdAt: string };
export type Account = {
  account: string; customerName: string; customerCode: string; active: boolean; issueBill: boolean; ratePerMinute: number;
  agreementNo: string; agreementDate: string; mustChangePassword: boolean; test: EnvInfo; live: EnvInfo; ips: Ip[];
};
export type Overview = {
  ordersToday: number; orders30Days: number; requests24h: number; errors24h: number;
  steps: { keyIssued: boolean; calledApi: boolean; firstOrder: boolean; simulated: boolean; liveEnabled: boolean };
};
export type ShipmentRow = {
  id: number; reference: string; billCode: string | null; receiver: string | null; country: string | null; service: string | null;
  status: string; cancelStatus: 'PENDING' | 'REJECTED' | 'APPROVED' | null; createdAt: string;
};
export type LogRow = {
  at: string; endpoint: string; httpStatus: number; result: string; durationMs: number; detail: string | null; requestId: string; shipmentId: number | null;
};
export type Page<T> = { items: T[]; total: number; page: number; pageSize: number };
export type Session = { token: string; expiresAt: string; mustChangePassword: boolean };
