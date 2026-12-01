/** Trang tạo đơn đang mở ghi ngay bản đang sửa (bỏ chờ debounce) trước khi đăng xuất đẩy bản tự lưu vào nháp. */
const flushers = new Set<() => void>();

export function onFlushAutosave(flush: () => void): () => void {
  flushers.add(flush);
  return () => flushers.delete(flush);
}

export function flushAutosave(): void {
  flushers.forEach(f => f());
}
