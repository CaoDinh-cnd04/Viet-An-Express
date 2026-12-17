import { afterEach, describe, expect, it, vi } from 'vitest';
import { autosaveKey, clearAllAutosave, copyAutosaveKey, draftAutosaveKey, lastWorkKey, resumeTarget } from './useOrderPrefill';

describe('autosaveKey', () => {
  it('copy mỗi bill có khóa riêng và tách khỏi đơn mới/đơn nháp', () => {
    const base = autosaveKey({ customerCode: 'SGB', userName: 'admin' });
    expect(copyAutosaveKey(base, 'VA100')).not.toBe(copyAutosaveKey(base, 'VA200'));
    expect(copyAutosaveKey(base, 'VA100')).not.toBe(draftAutosaveKey(base, 'VA100'));
    expect(copyAutosaveKey(base, 'VA100')).not.toBe(base);
  });
  it('khóa riêng theo tài khoản — admin và nhân viên cùng công ty không dùng chung bản tự lưu', () => {
    const admin = autosaveKey({ customerCode: 'SGB', userName: 'admin' });
    const staff = autosaveKey({ customerCode: 'SGB', userName: 'kho.hn' });
    expect(admin).not.toBe(staff);
    expect(admin).toBe('va.createOrder.autosave:SGB:admin');
  });

  it('nhân viên Việt An làm thay khách: khóa riêng theo khách, không trùng tài khoản con cùng tên', () => {
    const agentSgb = autosaveKey({ customerCode: 'SGB', userName: 'vo.hanh', accountType: 'vietan' });
    expect(agentSgb).toBe('va.createOrder.autosave:SGB:va:vo.hanh');
    expect(agentSgb).not.toBe(autosaveKey({ customerCode: 'SCS', userName: 'vo.hanh', accountType: 'vietan' }));
    expect(agentSgb).not.toBe(autosaveKey({ customerCode: 'SGB', userName: 'vo.hanh', accountType: 'staff' }));
  });

  it('khách mới: khóa chung theo nhân viên, không đổi khi có CustomerID / mã khách (08/12/2026)', () => {
    const pending = autosaveKey({ customerCode: '', customerId: 0, userName: 'cs', accountType: 'vietan', newCustomer: true });
    expect(pending).toBe('va.createOrder.autosave:new:va:cs');
    // Lưu nháp đầu tiên cấp CustomerID, in bill đầu tiên có mã khách: khóa giữ nguyên, đơn đang điền không mất
    expect(autosaveKey({ customerCode: '', customerId: 101, userName: 'cs', accountType: 'vietan', newCustomer: true })).toBe(pending);
    expect(autosaveKey({ customerCode: 'NGUYENVANA', customerId: 101, userName: 'cs', accountType: 'vietan', newCustomer: true })).toBe(pending);
    // CS lưu hồ sơ ở CMS (hết khách mới) → khóa theo mã khách như khách thường
    expect(autosaveKey({ customerCode: 'NGUYENVANA', customerId: 101, userName: 'cs', accountType: 'vietan' })).toBe('va.createOrder.autosave:id101:va:cs');
    // Mã CMS trùng giữa 2 khách khác nhau (LEHAIDANG 289829 / 290315) → khóa khác nhau theo ID.
    expect(autosaveKey({ customerCode: 'LEHAIDANG', customerId: 289829, userName: 'cs', accountType: 'vietan' }))
      .not.toBe(autosaveKey({ customerCode: 'LEHAIDANG', customerId: 290315, userName: 'cs', accountType: 'vietan' }));
  });

  it('chưa có phiên (backend chưa bật đăng nhập) dùng khóa chung', () => {
    expect(autosaveKey(null)).toBe('va.createOrder.autosave');
  });

  it('mỗi đơn nháp có bản tự lưu riêng, không lẫn với đơn mới', () => {
    const base = autosaveKey({ customerCode: 'SGB', userName: 'admin' });
    expect(draftAutosaveKey(base, 'a1')).toBe('va.createOrder.autosave:SGB:admin:draft:a1');
    expect(draftAutosaveKey(base, 'a1')).not.toBe(draftAutosaveKey(base, 'b2'));
  });
});

describe('resumeTarget', () => {
  const store = new Map<string, string>();
  const base = autosaveKey({ customerCode: 'SGB', userName: 'admin' });
  vi.stubGlobal('window', {
    localStorage: {
      getItem: (k: string) => store.get(k) ?? null,
      setItem: (k: string, v: string) => void store.set(k, v),
      removeItem: (k: string) => void store.delete(k),
      get length() { return store.size; },
      key: (i: number) => [...store.keys()][i] ?? null
    }
  });

  it('"Tạo khách mới": xóa mọi bản tự lưu của khách đó, giữ của khách khác', () => {
    const other = autosaveKey({ customerCode: 'SCS', userName: 'admin' });
    store.set(base, '{}');
    store.set(lastWorkKey(base), 'from=6194026&all=1');
    store.set(copyAutosaveKey(base, '6194026'), '{}');
    store.set(other, '{}');
    clearAllAutosave(base);
    expect([...store.keys()]).toEqual([other]);
    expect(resumeTarget(base)).toBeNull();
  });
  afterEach(() => store.clear());

  it('vào Tạo đơn không tham số → mở lại đơn copy / nháp đang làm dở trong phiên', () => {
    store.set(lastWorkKey(base), 'from=VA 100');
    store.set(copyAutosaveKey(base, 'VA 100'), '{}');
    expect(resumeTarget(base)).toBe('from=VA%20100');
    store.set(lastWorkKey(base), 'draft=42');
    store.set(draftAutosaveKey(base, '42'), '{}');
    expect(resumeTarget(base)).toBe('draft=42');
  });

  it('đơn copy từ "Tất cả đơn hàng" mở lại giữ &all=1', () => {
    store.set(lastWorkKey(base), 'from=6194026&all=1');
    store.set(copyAutosaveKey(base, '6194026'), '{}');
    expect(resumeTarget(base)).toBe('from=6194026&all=1');
  });

  it('bản tự lưu đã mất (đơn đã tạo / nháp đã xóa) thì không mở lại và xóa dấu nhớ', () => {
    store.set(lastWorkKey(base), 'draft=7');
    expect(resumeTarget(base)).toBeNull();
    expect(store.has(lastWorkKey(base))).toBe(false);
    expect(resumeTarget(base)).toBeNull();
  });
});
