import { describe, expect, it } from 'vitest';
import type { SessionUser } from '../types';
import { CHOOSE_CUSTOMER_PATH, initialsOf, isVietAnAgent, loginPath, needsCustomer, PORTAL_HOME, safeNextPath } from './session';

describe('needsCustomer', () => {
  const agent: SessionUser = { accountType: 'vietan', customerCode: '', companyName: '', agentName: 'Võ Hạnh' };
  it('nhân viên Việt An chưa chọn khách phải chọn trước khi vào trang của khách', () => {
    expect(isVietAnAgent(agent)).toBe(true);
    expect(needsCustomer(agent, '/orders/new')).toBe(true);
    expect(needsCustomer(agent, CHOOSE_CUSTOMER_PATH)).toBe(false);
    expect(needsCustomer(agent, '/troubles')).toBe(false); // trang quản lý hỗ trợ không cần khách
  });
  it('đã chọn khách hoặc là tài khoản khách thì không', () => {
    expect(needsCustomer({ ...agent, customerCode: 'SGB' }, '/orders/new')).toBe(false);
    expect(needsCustomer({ accountType: 'customer', customerCode: 'SGB', companyName: 'SGB' }, '/orders/new')).toBe(false);
    expect(needsCustomer(undefined, '/orders/new')).toBe(false);
  });
  it('khách mới chưa lưu (chưa có mã khách) vào được trang tạo đơn (08/12/2026)', () => {
    expect(needsCustomer({ ...agent, customerId: 0, newCustomer: true, pendingNewCustomer: true }, '/orders/new')).toBe(false);
  });
  it('trang chọn khách không dùng làm đích quay lại sau đăng nhập', () => {
    expect(safeNextPath(CHOOSE_CUSTOMER_PATH)).toBe(PORTAL_HOME);
  });
});

describe('safeNextPath', () => {
  it('giữ đường dẫn nội bộ kèm query', () => {
    expect(safeNextPath('/orders?status=new')).toBe('/orders?status=new');
  });
  it('trống hoặc không hợp lệ thì về trang chủ portal', () => {
    expect(safeNextPath(null)).toBe(PORTAL_HOME);
    expect(safeNextPath('')).toBe(PORTAL_HOME);
    expect(safeNextPath('orders')).toBe(PORTAL_HOME);
  });
  it('chặn chuyển hướng ra ngoài', () => {
    expect(safeNextPath('https://evil.com')).toBe(PORTAL_HOME);
    expect(safeNextPath('//evil.com')).toBe(PORTAL_HOME);
    expect(safeNextPath('/\\evil.com')).toBe(PORTAL_HOME);
  });
  it('không quay lại trang ngoài', () => {
    expect(safeNextPath('/')).toBe(PORTAL_HOME);
    expect(safeNextPath('/login?next=/orders')).toBe(PORTAL_HOME);
    expect(safeNextPath('/noi_bo?idle=1')).toBe(PORTAL_HOME);
  });
});

describe('loginPath', () => {
  it('mã hóa trang cần quay lại', () => {
    expect(loginPath('/orders?status=new')).toBe('/login?next=%2Forders%3Fstatus%3Dnew');
  });
  it('bỏ next khi là trang mặc định hoặc trang ngoài', () => {
    expect(loginPath(PORTAL_HOME)).toBe('/login');
    expect(loginPath('/')).toBe('/login');
    expect(loginPath('/orders')).toBe('/login?next=%2Forders');
    expect(loginPath()).toBe('/login');
  });
  it('máy của nhân viên Việt An → link đăng nhập nhân viên', () => {
    expect(loginPath('/orders/managed', true)).toBe('/noi_bo?next=%2Forders%2Fmanaged');
    expect(loginPath(PORTAL_HOME, true)).toBe('/noi_bo');
  });
});

describe('initialsOf', () => {
  it('bỏ tiền tố loại hình công ty', () => {
    expect(initialsOf('Công ty TNHH ABC')).toBe('AB');
    expect(initialsOf('Công ty cổ phần Hải Nam')).toBe('HN');
    expect(initialsOf('CTY TNHH MTV Thương Mại Sao Việt')).toBe('TV');
  });
  it('bỏ đuôi pháp lý tiếng Anh', () => {
    expect(initialsOf('SCS CO., LTD')).toBe('SC');
    expect(initialsOf('SGB EXPRESS HN')).toBe('SH');
    expect(initialsOf('Linex Trading JSC')).toBe('LT');
    expect(initialsOf('Acme Company Limited')).toBe('AC');
  });
  it('tên thường', () => {
    expect(initialsOf('nguyễn văn an')).toBe('NA');
    expect(initialsOf('')).toBe('');
    expect(initialsOf(undefined)).toBe('');
  });
});
