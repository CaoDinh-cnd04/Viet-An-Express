/**
 * Công tắc tạm ẩn chức năng trên giao diện (backend giữ nguyên).
 * NOTIFICATIONS_ENABLED: false = ẩn mục menu "Thông báo", nút chuông, trang /notifications và popup thông báo quan trọng phía khách
 * (không gọi GET /notifications). 12/11/2026 thử ẩn ở bản build; 13/11/2026 người dùng chốt giữ Thông báo như bản đang chạy → bật.
 */
export const NOTIFICATIONS_ENABLED: boolean = true;
