// Hàm thuần hiển thị: giờ Việt Nam, trạng thái đơn, mã kết quả.
const TZ = 'Asia/Ho_Chi_Minh';

/** Giờ backend trả (UTC, có hoặc không có "Z") → "dd/MM/yyyy HH:mm" giờ Việt Nam. */
export function dateTime(value: string | null | undefined, withSeconds = false): string {
  if (!value) return '';
  const d = new Date(/[zZ]|[+-]\d\d:\d\d$/.test(value) ? value : value + 'Z');
  if (Number.isNaN(d.getTime())) return value;
  const parts = Object.fromEntries(
    new Intl.DateTimeFormat('en-GB', {
      timeZone: TZ, day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit', second: '2-digit', hourCycle: 'h23'
    }).formatToParts(d).map(p => [p.type, p.value])
  );
  return `${parts.day}/${parts.month}/${parts.year} ${parts.hour}:${parts.minute}${withSeconds ? ':' + parts.second : ''}`;
}

export const date = (value: string | null | undefined) => dateTime(value).slice(0, 10);

export type Tone = 'ok' | 'err' | 'warn' | 'info' | '';

const STATUS: Record<string, [string, Tone]> = {
  DRAFT: ['Nháp chờ duyệt', 'warn'],
  PROCESSING: ['Đang xử lý', ''],
  ISSUED: ['Đã cấp bill', ''],
  CREATED: ['Đã cấp bill', ''],
  RECEIVED: ['Đã nhận hàng', 'info'],
  IN_TRANSIT: ['Đang vận chuyển', 'info'],
  DELIVERED: ['Đã giao', 'ok'],
  CANCEL_REQUESTED: ['Chờ duyệt hủy', 'warn'],
  CANCELLED: ['Đã hủy', 'err']
};

/** Trạng thái đơn; yêu cầu hủy đang chờ thì hiện "Chờ duyệt hủy" thay trạng thái vận chuyển (trừ khi đã hủy). */
export function shipmentStatus(status: string, cancelStatus?: string | null): [string, Tone] {
  if (cancelStatus === 'PENDING' && status !== 'CANCELLED') return STATUS.CANCEL_REQUESTED!;
  return STATUS[status] ?? [status, ''];
}

export const resultTone = (httpStatus: number): Tone => (httpStatus < 400 ? 'ok' : 'err');

/** Mã request dài → "9f2c…41ab" để vừa bảng (bấm vẫn chép đủ). */
export const shortId = (id: string) => (id.length > 12 ? `${id.slice(0, 4)}…${id.slice(-4)}` : id);

export const masked = (last4: string) => '•'.repeat(32) + last4;

export const initials = (name: string) =>
  name.replace(/^(CÔNG TY|CTY)\s+(TNHH|CP|CỔ PHẦN)?\s*/i, '').split(/\s+/).filter(Boolean).slice(0, 2).map(w => w[0]!.toUpperCase()).join('') || 'VA';
