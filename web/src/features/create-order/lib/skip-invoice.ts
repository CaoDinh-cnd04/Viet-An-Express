import { isVietAnAgent, type SessionUser } from '@/features/auth';

/**
 * Ô "Bỏ qua invoice — nhân viên Việt An sẽ khai hộ" (07/12/2026): nhân viên Việt An luôn thấy; khách Shop / cá nhân cũng thấy
 * (thường không biết khai invoice); khách loại FWD (`forwarder`, theo loại khách ở CMS) tự khai nên ẩn.
 */
export function canSkipInvoice(user: SessionUser | null | undefined): boolean {
  if (!user) return false;
  return isVietAnAgent(user) || !user.forwarder;
}
