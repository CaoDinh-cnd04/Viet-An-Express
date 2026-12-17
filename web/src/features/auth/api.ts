import { useCallback } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ApiError, getErrorMessage, http, isNotImplemented, waitForPendingRefresh } from '@/shared/api/http';
import { markLogin } from '@/shared/lib/login-mark';
import { clearNewCustomerAutosave } from '@/shared/lib/new-customer-autosave';
import { useToast } from '@/shared/ui';
import { runBeforeIdleLogout } from './lib/idle';
import { rememberLoginKind } from './lib/login-kind';
import { can } from './lib/permissions';
import { isVietAnAgent, STAFF_LOGIN_PATH } from './lib/session';
import type { ActableCustomer, CustomerType, LoginRequest, OtpChallenge, OtpKind, Session, SessionUser, SupportStaff } from './types';

export const sessionKey = ['session'] as const;


/** Phiên hiện tại: GET /auth/session luôn trả 200 (data null = chưa đăng nhập) nên mở trang khi chưa đăng nhập không sinh lỗi 401. */
async function fetchSession(): Promise<Session> {
  try {
    const res = await http.get<{ data: SessionUser | null }>('/auth/session');
    if (!res.data) return { status: 'anonymous' };
    rememberLoginKind(isVietAnAgent(res.data));
    return { status: 'authenticated', user: res.data };
  } catch (e) {
    if (e instanceof ApiError && e.status === 401) return { status: 'anonymous' };
    if (isNotImplemented(e)) return { status: 'open' };
    // Dev: backend chưa chạy (proxy trả 5xx / mất mạng) — vẫn cho vào portal để làm giao diện.
    if (import.meta.env.DEV) return { status: 'open' };
    throw e;
  }
}

/** Phiên đăng nhập hiện tại. 401 = chưa đăng nhập; 404/501 = backend chưa bật đăng nhập. */
export function useSession() {
  return useQuery({ queryKey: sessionKey, queryFn: fetchSession, staleTime: 5 * 60_000, retry: false });
}

/** Bật OTP khách: /auth/login trả thử thách (otpRequired) thay cho phiên. */
export const isOtpChallenge = (data: SessionUser | OtpChallenge): data is OtpChallenge => 'challengeId' in data;

/**
 * Đăng nhập khách — backend đặt cookie phiên và trả thông tin khách; khi bật OTP khách (CustomerOtp:Mode) thì trả thử thách,
 * chưa có phiên — nhập mã ở bước 2 (useVerifyOtp('customer')). Xem API_CONTRACT.md.
 */
export function useLogin() {
  const qc = useQueryClient();
  const toast = useToast();
  return useMutation({
    mutationFn: (body: LoginRequest) => http.post<{ data: SessionUser | OtpChallenge }>('/auth/login', body).then(r => r.data),
    onSuccess: data => {
      if (isOtpChallenge(data)) return;
      markLogin();
      const session: Session = { status: 'authenticated', user: data };
      qc.setQueryData(sessionKey, session);
    },
    onError: e =>
      isNotImplemented(e)
        ? toast.show('Chức năng đăng nhập đang được kết nối máy chủ')
        : toast.show(getErrorMessage(e, 'Đăng nhập không thành công'), 'error')
  });
}

/**
 * Nhân viên Việt An đăng nhập bằng tài khoản dbo.USERS — bước 1: đúng mật khẩu thì backend gửi mã OTP tới email, chưa cấp phiên.
 * Hôm nay đã nhập OTP trên trình duyệt này thì backend cấp phiên luôn, trả SessionUser.
 */
export function useVietAnLogin() {
  const qc = useQueryClient();
  const toast = useToast();
  return useMutation({
    mutationFn: (body: LoginRequest) =>
      http
        .post<{ data: SessionUser | OtpChallenge }>('/auth/vietan/login', { userName: body.username, password: body.password, remember: body.remember })
        .then(r => r.data),
    onSuccess: data => {
      if (isOtpChallenge(data)) return;
      markLogin();
      const session: Session = { status: 'authenticated', user: data };
      qc.setQueryData(sessionKey, session);
    },
    onError: e => toast.show(getErrorMessage(e, 'Đăng nhập không thành công'), 'error')
  });
}

/**
 * Lần đầu nhập email nhận mã → backend gửi mã xác nhận tới email đó (lưu email khi nhập đúng mã).
 * Khách: kèm đồng ý xử lý dữ liệu cá nhân. Nhân viên Việt An: USERS chưa có email thì tự nhập (16/11/2026).
 */
export function useSetOtpEmail(kind: OtpKind = 'customer') {
  const toast = useToast();
  return useMutation({
    mutationFn: (body: { challengeId: string; email: string; acceptTerms: boolean }) =>
      (kind === 'vietan'
        ? http.post<{ data: OtpChallenge }>('/auth/vietan/otp-email', { challengeId: body.challengeId, email: body.email })
        : http.post<{ data: OtpChallenge }>('/auth/otp-email', { ...body, termsVersion: 'BVDLCN-2026.11' })
      ).then(r => r.data),
    onError: e => toast.show(getErrorMessage(e, 'Không gửi được mã xác nhận'), 'error')
  });
}

/** Bước 2: nhập đúng mã OTP → backend đặt cookie phiên (nhân viên: chưa gắn khách, chọn khách ở /chon-khach). */
export function useVerifyOtp(kind: OtpKind) {
  const qc = useQueryClient();
  const toast = useToast();
  return useMutation({
    mutationFn: (body: { challengeId: string; code: string }) =>
      http.post<{ data: SessionUser }>(kind === 'vietan' ? '/auth/vietan/verify-otp' : '/auth/verify-otp', body),
    onSuccess: res => {
      markLogin();
      const session: Session = { status: 'authenticated', user: res.data };
      qc.setQueryData(sessionKey, session);
    },
    onError: e => toast.show(getErrorMessage(e, 'Mã OTP không đúng'), 'error')
  });
}

/** Khách nhân viên Việt An được làm thay, tìm theo mã / tên / SĐT / tên đăng nhập. */
/**
 * Khách mới: số điện thoại người gửi đã có ở khách nào (20/11/2026 — chỉ xét SĐT, không xét tên); null = chưa có.
 * Cùng kiểm tra backend làm lúc lưu nháp / in bill (`CUSTOMER_EXISTS`).
 */
export function useDuplicateCustomer(phone: string | null, enabled = true) {
  return useQuery({
    queryKey: ['vietan-customers', 'duplicate', phone],
    queryFn: () => http.get<{ data: ActableCustomer | null }>('/auth/vietan/customers/duplicate', { phone: phone ?? '' }).then(r => r.data),
    enabled: enabled && phone !== null,
    staleTime: 60_000
  });
}

/** @param all gợi ý tên công ty của khách mới (20/11/2026): tìm trên mọi khách, khách sale khác phụ trách có `outOfScope`. */
export function useActableCustomers(query: string, enabled = true, all = false) {
  return useQuery({
    queryKey: ['vietan-customers', query, all],
    queryFn: () => http.get<{ data: ActableCustomer[] }>('/auth/vietan/customers', all ? { q: query, all: true } : { q: query }).then(r => r.data),
    enabled,
    staleTime: 60_000
  });
}

/**
 * Chọn / đổi khách: backend cấp lại cookie phiên gắn khách đó. Xóa mọi dữ liệu đã tải của khách trước (đơn, nháp, sổ địa chỉ…)
 * để không lẫn sang khách mới.
 */
export function useActAsCustomer() {
  const qc = useQueryClient();
  const toast = useToast();
  return useMutation({
    mutationFn: (customerId: number) => http.post<{ data: SessionUser }>('/auth/vietan/act-as', { customerId }),
    onSuccess: res => {
      qc.clear();
      clearNewCustomerAutosave();
      const session: Session = { status: 'authenticated', user: res.data };
      qc.setQueryData(sessionKey, session);
    },
    onError: e => toast.show(getErrorMessage(e, 'Không chọn được khách'), 'error')
  });
}

/**
 * Tạo khách mới (khách lần đầu gửi): phiên "khách mới chưa lưu" (08/12/2026) — chưa tạo dòng TCustomer, lưu nháp / in / gán lần đầu
 * mới tạo (useEnsureCustomer). Như chọn khách: xóa dữ liệu đã tải của khách trước.
 */
export function useCreateNewCustomer() {
  const qc = useQueryClient();
  const toast = useToast();
  return useMutation({
    mutationFn: () => http.post<{ data: SessionUser }>('/auth/vietan/customers/new?deferred=true'),
    onSuccess: res => {
      qc.clear();
      clearNewCustomerAutosave();
      const session: Session = { status: 'authenticated', user: res.data };
      qc.setQueryData(sessionKey, session);
    },
    onError: e => toast.show(getErrorMessage(e, 'Không tạo được khách mới'), 'error')
  });
}

/** Lần tạo khách đang chạy — nhiều thao tác cùng lúc (lưu nháp + tự lưu) chỉ tạo 1 dòng. */
let creatingCustomer: Promise<number> | null = null;

/**
 * Khách mới chưa lưu → tạo dòng TCustomer ngay trước lần ghi đầu tiên (lưu nháp, gán NV kinh doanh / loại khách) và đổi phiên sang khách
 * đó — không xóa dữ liệu đã tải, đơn đang điền giữ nguyên (khóa tự lưu của khách mới không theo ID). Trả CustomerID đang làm.
 * `senderPhone`: SĐT người gửi của đơn sắp lưu — trùng khách đã có thì lỗi CUSTOMER_EXISTS, không tạo dòng.
 */
export function useEnsureCustomer() {
  const qc = useQueryClient();
  return useCallback(async (senderPhone?: string): Promise<number> => {
    const session = qc.getQueryData<Session>(sessionKey);
    const user = session?.status === 'authenticated' ? session.user : null;
    if (!user?.pendingNewCustomer) return user?.customerId ?? 0;
    // Kèm SĐT người gửi: trùng khách đã có thì backend báo CUSTOMER_EXISTS, không tạo dòng.
    const phone = senderPhone?.trim();
    creatingCustomer ??= http.post<{ data: SessionUser }>(`/auth/vietan/customers/new${phone ? `?phone=${encodeURIComponent(phone)}` : ''}`)
      .then(res => {
        const next: Session = { status: 'authenticated', user: res.data };
        qc.setQueryData(sessionKey, next);
        return res.data.customerId ?? 0;
      })
      .finally(() => { creatingCustomer = null; });
    return creatingCustomer;
  }, [qc]);
}

/** Nhân viên sales / CS để gán phụ trách khách mới — chỉ quản trị / CS gọi (`enabled`). */
export function useSupportStaff(enabled: boolean) {
  return useQuery({
    queryKey: ['vietan-support-staff'],
    queryFn: () => http.get<{ data: SupportStaff[] }>('/auth/vietan/support-staff').then(r => r.data),
    enabled,
    staleTime: 5 * 60_000
  });
}

/** Loại khách để gán cho khách mới — chỉ nhân viên Việt An gọi (`enabled`). */
export function useCustomerTypes(enabled: boolean) {
  return useQuery({
    queryKey: ['vietan-customer-types'],
    queryFn: () => http.get<{ data: CustomerType[] }>('/auth/vietan/customer-types').then(r => r.data),
    enabled,
    staleTime: 5 * 60_000
  });
}

/**
 * Gán cho khách mới rồi tải lại danh sách khách và phiên: nhân viên phụ trách (TCustomer.Staff_ID — quản trị / CS) và / hoặc
 * loại khách (TCustomer.CustomerTypeID — mỗi khách 1 lần nên gán sau cùng).
 */
export function useAssignManager() {
  const qc = useQueryClient();
  const toast = useToast();
  const ensureCustomer = useEnsureCustomer();
  return useMutation({
    mutationFn: async ({ customerId: given, senderPhone, staffId, typeId }: { customerId: number; senderPhone?: string; staffId?: number; typeId?: number }) => {
      // Khách mới chưa lưu (customerId 0): gán lần đầu thì tạo khách trước — kèm SĐT người gửi đang điền để chặn trùng khách đã có.
      const customerId = given > 0 ? given : await ensureCustomer(senderPhone);
      if (staffId !== undefined) await http.put(`/auth/vietan/customers/${customerId}/manager`, { staffId });
      if (typeId !== undefined) await http.put(`/auth/vietan/customers/${customerId}/type`, { typeId });
    },
    onSuccess: (_data, { staffId }) => toast.show(staffId === undefined ? 'Đã gán loại khách' : 'Đã gán nhân viên phụ trách', 'success'),
    onSettled: () => {
      void qc.invalidateQueries({ queryKey: ['vietan-customers'] });
      // Thanh "đang làm thay" đọc cờ chưa gán từ phiên.
      void qc.invalidateQueries({ queryKey: sessionKey });
    },
    onError: e => toast.show(getErrorMessage(e, 'Không gán được'), 'error')
  });
}

/**
 * Đăng xuất: đợi lần làm mới phiên đang chạy xong (tránh response về muộn ghi lại cookie), máy chủ thu hồi token và xoá cookie;
 * sau đó tải lại hẳn trang /login để xoá mọi dữ liệu còn trong bộ nhớ — bấm Back không hiện lại danh sách đơn cũ.
 * `idle` = tự đăng xuất vì không thao tác → trang đăng nhập báo lý do; đăng nhập lại mở `next` (mặc định trang đang xem).
 */
export function useLogout() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (options?: { idle?: boolean; next?: string; loginPath?: string }) => {
      // Bấm Đăng xuất: chạy việc trang đã đăng ký như lúc tự đăng xuất (Tạo đơn: lưu đơn đang làm vào nháp, 27/11/2026).
      // Tự đăng xuất đã chạy ở IdleLogout trước khi gọi.
      if (!options?.idle) await runBeforeIdleLogout();
      await waitForPendingRefresh();
      return http.post<{ message: string }>('/auth/logout').catch(() => undefined);
    },
    onSettled: (_data, _error, options) => {
      // Nhân viên Việt An đăng xuất → về link đăng nhập nhân viên; `loginPath` = ở lại đúng form đang mở ("Đăng nhập tài khoản khác").
      const before = qc.getQueryData<Session>(sessionKey);
      const login = options?.loginPath ?? (before?.status === 'authenticated' && isVietAnAgent(before.user) ? STAFF_LOGIN_PATH : '/login');
      qc.clear();
      const session: Session = { status: 'anonymous' };
      qc.setQueryData(sessionKey, session);
      const back = options?.next ?? `${window.location.pathname}${window.location.search}`;
      window.location.replace(options?.idle ? `${login}?idle=1&next=${encodeURIComponent(back)}` : login);
    }
  });
}

/** Kiểm tra quyền của phiên hiện tại: `const allowed = useCan(); allowed(PERMISSIONS.shipmentsCreate)`. */
export function useCan() {
  const session = useSession();
  return (permission?: string) => can(session.data, permission);
}
