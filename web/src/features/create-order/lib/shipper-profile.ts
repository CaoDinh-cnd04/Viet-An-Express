import { isPhone, sanitizePhone } from '@/shared/lib/phone';
import { RULES } from '@/features/order-form';
import type { CreateOrderValues } from '@/features/order-form';

type Shipper = CreateOrderValues['shipper'];

/**
 * Hồ sơ người đang đăng nhập (GET /me). Tài khoản chính: lấy từ dbo.TCustomer.
 * Tài khoản con: công ty / địa chỉ / MST của công ty, người liên hệ / SĐT / email của nhân viên (trống nếu chưa khai).
 */
export interface CustomerProfile {
  companyName: string;
  contactName?: string | null;
  phone?: string | null;
  address?: string | null;
  taxCode?: string | null;
  email?: string | null;
}

const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

/**
 * Người gửi điền sẵn từ hồ sơ khách (dbo.TCustomer): tên công ty, người liên hệ, điện thoại, địa chỉ, MST, email.
 * Khách vẫn sửa được. Chỉ điền ô đang trống (đơn nhân bản / mở lại nháp giữ nguyên dữ liệu đã có)
 * và bỏ qua dữ liệu cũ không hợp lệ (SĐT lẫn chữ, email sai) để không gây lỗi form.
 */
export function shipperFromProfile(current: Shipper, profile: CustomerProfile): Partial<Shipper> {
  const phone = sanitizePhone(profile.phone ?? '').trim();
  const email = (profile.email ?? '').trim();
  const source: Partial<Shipper> = {
    company: profile.companyName,
    contact: profile.contactName ?? '',
    tel: isPhone(phone) ? phone : '',
    address: (profile.address ?? '').trim().slice(0, RULES.shipperAddressMax),
    taxId: profile.taxCode ?? '',
    email: EMAIL.test(email) ? email : ''
  };
  const fill: Partial<Shipper> = {};
  for (const [key, value] of Object.entries(source) as Array<[keyof Shipper, string]>) {
    const v = value.trim();
    if (v && !(current[key] ?? '').trim()) fill[key] = v;
  }
  return fill;
}

/**
 * Khách mới: SĐT người gửi khác hồ sơ khách mới đang làm = người khác (backend tách hồ sơ riêng khi in) → các ô còn nguyên
 * thông tin điền sẵn của người trước phải xóa, không thì email / MST / địa chỉ người trước dính sang khách này.
 */
export function leftoverFields(current: Shipper, profile: CustomerProfile): Array<'contact' | 'address' | 'taxId' | 'email'> {
  const key = (v?: string | null) => (v ?? '').replace(/\D/g, '').slice(-9);
  if (key(profile.phone).length < 9 || key(current.tel).length < 9 || key(current.tel) === key(profile.phone)) return [];
  const old = shipperFromProfile({ ...current, contact: '', address: '', taxId: '', email: '' }, profile);
  return (['contact', 'address', 'taxId', 'email'] as const).filter(k => !!old[k] && old[k] === (current[k] ?? '').trim());
}
