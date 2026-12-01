import { TERMS } from '@/features/terms';
import { LegalDocLayout } from '../components/LegalDocLayout';

/**
 * Trang công khai Điều khoản dịch vụ đầy đủ (/dieu-khoan, 13/11/2026) — không cần đăng nhập (mẫu bill A4 mới dự kiến in mã QR dẫn tới đây — mẫu chưa đưa vào in bill thật),
 * trang giới thiệu có link ở menu / chân trang. Nội dung đọc từ cùng file với hộp thoại điều khoản lúc tạo bill (features/terms).
 */
export default function TermsPage() {
  return (
    <LegalDocLayout
      title="Điều khoản dịch vụ"
      lead="Bản đầy đủ áp dụng cho mọi vận đơn của Việt An Express — là bộ phận không tách rời của vận đơn."
      doc={TERMS}
    />
  );
}
