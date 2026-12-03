/**
 * Máy này lần gần nhất đăng nhập bằng tài khoản nhân viên Việt An (localStorage, 02/12/2026): hết phiên mà mở trang trong portal
 * (dấu trang, link cũ) thì về link đăng nhập nhân viên /noi_bo thay cho form khách /login — lúc đó phiên đã mất nên không còn biết là ai.
 */
const KEY = 'va.staffLogin';

/** Ghi theo phiên vừa đọc được: nhân viên → nhớ, khách / tài khoản con → bỏ. */
export function rememberLoginKind(staff: boolean): void {
  try {
    if (staff) window.localStorage.setItem(KEY, '1');
    else window.localStorage.removeItem(KEY);
  } catch {
    /* storage bị chặn: hết phiên về /login như trước */
  }
}

export function lastLoginWasStaff(): boolean {
  try {
    return window.localStorage.getItem(KEY) === '1';
  } catch {
    return false;
  }
}
