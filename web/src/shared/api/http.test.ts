import { afterEach, describe, expect, it, vi } from 'vitest';
import { http, refreshRetryDelayMs, resolveApiUrl } from './http';

describe('refreshRetryDelayMs', () => {
  it('theo header Retry-After (giây), tối thiểu 1 giây, tối đa 15 giây', () => {
    expect(refreshRetryDelayMs('5', 0)).toBe(5000);
    expect(refreshRetryDelayMs('0', 0)).toBe(1000);
    expect(refreshRetryDelayMs('60', 0)).toBe(15_000);
  });

  it('không có / sai header: 2 → 4 → 8 giây', () => {
    expect([0, 1, 2].map(a => refreshRetryDelayMs(null, a))).toEqual([2000, 4000, 8000]);
    expect(refreshRetryDelayMs('abc', 0)).toBe(2000);
    expect(refreshRetryDelayMs('', 1)).toBe(4000);
  });
});

describe('làm mới phiên bị 429', () => {
  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  const json = (status: number, headers: Record<string, string> = {}) =>
    new Response(JSON.stringify({ data: { ok: true } }), { status, headers: { 'Content-Type': 'application/json', ...headers } });

  it('đợi rồi thử lại, không coi là hết phiên', async () => {
    vi.useFakeTimers();
    vi.stubGlobal('window', { location: new URL('http://localhost/') });
    const calls: string[] = [];
    let refreshes = 0;
    let orders = 0;
    vi.stubGlobal('fetch', vi.fn(async (url: string) => {
      const path = new URL(url, 'http://x').pathname;
      calls.push(path);
      if (path.endsWith('/auth/refresh')) return ++refreshes === 1 ? json(429, { 'Retry-After': '1' }) : json(200);
      return ++orders === 1 ? json(401) : json(200);
    }));

    const pending = http.get('/orders');
    await vi.advanceTimersByTimeAsync(1000);
    await expect(pending).resolves.toEqual({ data: { ok: true } });
    expect(calls.map(c => c.replace(/^.*\/v1/, ''))).toEqual(['/orders', '/auth/refresh', '/auth/refresh', '/orders']);
  });
});

describe('resolveApiUrl', () => {
  const page = 'http://beta.vietanexpress.com.vn';

  it('backend cùng tên miền: đường dẫn tương đối', () => {
    expect(resolveApiUrl('/api/v1', '/orders', { page: 2, q: '' }, page)).toBe('/api/v1/orders?page=2');
  });

  it('backend ở tên miền riêng: giữ tên miền backend', () => {
    expect(resolveApiUrl('http://api.vietanexpress.com.vn/api/v1', '/auth/session', undefined, page))
      .toBe('http://api.vietanexpress.com.vn/api/v1/auth/session');
    expect(resolveApiUrl('http://api.vietanexpress.com.vn/api/v1', '/orders/print', { bills: 'A,B', doc: 'invoice' }, page))
      .toBe('http://api.vietanexpress.com.vn/api/v1/orders/print?bills=A%2CB&doc=invoice');
  });
});
