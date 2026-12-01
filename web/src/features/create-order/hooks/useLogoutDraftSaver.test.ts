import { describe, expect, it } from 'vitest';
import { autosaveTarget } from './useLogoutDraftSaver';

describe('autosaveTarget', () => {
  const base = 'va.createOrder.autosave:SGB:admin';
  it('đơn mới / đơn copy → nháp mới; nháp đang sửa → cập nhật đúng nháp đó', () => {
    expect(autosaveTarget(base, base)).toEqual({ draftId: null });
    expect(autosaveTarget(base, `${base}:copy:6194026`)).toEqual({ draftId: null });
    expect(autosaveTarget(base, `${base}:draft:a1`)).toEqual({ draftId: 'a1' });
  });
  it('bỏ dấu nhớ ":last" và khóa của tài khoản khác', () => {
    expect(autosaveTarget(base, `${base}:last`)).toBeNull();
    expect(autosaveTarget(base, 'va.createOrder.autosave:SCS:admin')).toBeNull();
    expect(autosaveTarget(base, 'va.lastActivity')).toBeNull();
  });
});
