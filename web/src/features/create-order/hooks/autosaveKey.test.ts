import { afterEach, describe, expect, it, vi } from 'vitest';
import { autosaveKey, copyAutosaveKey, draftAutosaveKey, lastWorkKey, resumeTarget } from './useOrderPrefill';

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
    sessionStorage: {
      getItem: (k: string) => store.get(k) ?? null,
      setItem: (k: string, v: string) => void store.set(k, v),
      removeItem: (k: string) => void store.delete(k)
    }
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

  it('bản tự lưu đã mất (đơn đã tạo / nháp đã xóa) thì không mở lại và xóa dấu nhớ', () => {
    store.set(lastWorkKey(base), 'draft=7');
    expect(resumeTarget(base)).toBeNull();
    expect(store.has(lastWorkKey(base))).toBe(false);
    expect(resumeTarget(base)).toBeNull();
  });
});
