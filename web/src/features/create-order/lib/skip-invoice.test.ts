import { describe, expect, it } from 'vitest';
import type { SessionUser } from '@/features/auth';
import { canSkipInvoice } from './skip-invoice';

const user = (u: Partial<SessionUser>): SessionUser => ({ customerCode: 'KH', companyName: 'KH', ...u });

describe('canSkipInvoice', () => {
  it('khách Shop / cá nhân / chưa có loại thấy ô, khách FWD không thấy', () => {
    expect(canSkipInvoice(user({ accountType: 'customer' }))).toBe(true);
    expect(canSkipInvoice(user({ accountType: 'staff', forwarder: false }))).toBe(true);
    expect(canSkipInvoice(user({ accountType: 'customer', forwarder: true }))).toBe(false);
    expect(canSkipInvoice(user({ accountType: 'staff', forwarder: true }))).toBe(false);
  });
  it('nhân viên Việt An luôn thấy, kể cả làm thay khách FWD; chưa đăng nhập thì không', () => {
    expect(canSkipInvoice(user({ accountType: 'vietan', forwarder: true }))).toBe(true);
    expect(canSkipInvoice(null)).toBe(false);
  });
});
