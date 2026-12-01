import { PRIVACY } from '@/features/terms';
import { LegalDocLayout } from '../components/LegalDocLayout';

/**
 * Trang công khai Chính sách bảo vệ dữ liệu cá nhân (/bao-ve-du-lieu-ca-nhan, 27/11/2026) — không cần đăng nhập; Điều khoản dịch vụ
 * khoản 38.6 dẫn chiếu tới. Link ở chân trang giới thiệu, form "Gửi lời nhắn" và bước đồng ý xử lý dữ liệu khi đăng nhập OTP.
 */
export default function PrivacyPage() {
  return (
    <LegalDocLayout
      title="Chính sách bảo mật"
      lead="Theo Luật Bảo vệ dữ liệu cá nhân 2025 — là bộ phận không tách rời của Điều khoản dịch vụ."
      doc={PRIVACY}
    />
  );
}
