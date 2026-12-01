/**
 * Mô tả chi tiết hàng hóa (PACK) tự lấy tên tiếng Anh mặt hàng đầu tiên của invoice khi khách chưa tự nhập (23/11/2026).
 * `lastAuto` = giá trị lần trước tự điền: ô còn đúng giá trị đó thì vẫn theo invoice (khách đang gõ tên hàng),
 * khách đã tự sửa thì giữ nguyên. Trả giá trị mới cần điền, hoặc null = không đổi. Hàm thuần — có test.
 */
export function autoGoodsDescription(current: string, lastAuto: string, firstItemEn: string): string | null {
  const cur = current.trim();
  if (cur && cur !== lastAuto.trim()) return null;
  const next = firstItemEn.trim();
  return next === cur ? null : next;
}
