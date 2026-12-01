/**
 * Đơn nháp vừa lưu (form tạo đơn, lưu nháp từ Excel — 23/11/2026): bảng Đơn nháp tô nổi + nhãn "Mới" trong FRESH_MS
 * để khách dễ thấy đơn vừa tạo. Nhớ trong bộ nhớ trang (mất khi tải lại trang), không lưu máy chủ.
 */
export const FRESH_MS = 10 * 60 * 1000;

const marked = new Map<string, number>();

export function markFreshDrafts(ids: ReadonlyArray<string>, now = Date.now()): void {
  for (const id of ids) marked.set(id, now);
}

export function isFreshDraft(id: string, now = Date.now()): boolean {
  const at = marked.get(id);
  return at !== undefined && now - at < FRESH_MS;
}

/** Chỉ dùng trong test. */
export function clearFreshDrafts(): void {
  marked.clear();
}
