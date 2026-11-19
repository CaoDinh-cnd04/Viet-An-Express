/**
 * Chép chữ vào clipboard. `navigator.clipboard` chỉ có trên https (hoặc localhost);
 * site chạy http thì dùng cách cũ: ô textarea ẩn + execCommand('copy') (gắn trong hộp thoại đang mở nếu có).
 */
export async function copyText(text: string): Promise<void> {
  if (window.isSecureContext && navigator.clipboard) {
    await navigator.clipboard.writeText(text);
    return;
  }
  const area = document.createElement('textarea');
  area.value = text;
  area.setAttribute('readonly', '');
  area.style.position = 'fixed';
  area.style.opacity = '0';
  const focused = document.activeElement as HTMLElement | null;
  // Đang mở hộp thoại (<dialog> showModal, vd Tra cứu mã HS): phần ngoài hộp thoại bị khóa (inert) — ô ẩn gắn vào body không chọn được,
  // execCommand không chép gì (11/11/2026). Gắn ô ẩn vào trong hộp thoại đang mở.
  const host = focused?.closest('dialog[open]') ?? document.querySelector('dialog[open]') ?? document.body;
  host.appendChild(area);
  area.select();
  try {
    if (!document.execCommand('copy')) throw new Error('Trình duyệt không cho phép sao chép');
  } finally {
    area.remove();
    focused?.focus();
  }
}
