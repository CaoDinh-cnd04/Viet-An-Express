import { useEffect, useRef } from 'react';
import { onBeforeIdleLogout, useSession } from '@/features/auth';
import { useSaveDraft, useUpdateDraft } from '@/features/drafts';
import { buildDraftPayload } from '@/features/order-form';
import { flushAutosave } from '../lib/autosave-flush';
import { formHasData } from '../lib/section-reset';
import { autosaveKey, clearAllAutosave, readAutosave } from './useOrderPrefill';

/** Bản tự lưu nào ứng với đơn nháp nào: ":draft:<id>" = cập nhật nháp đó; khóa gốc / ":copy:<bill>" = nháp mới; ":last" bỏ qua. Hàm thuần — có test. */
export function autosaveTarget(storageKey: string, key: string): { draftId: string | null } | null {
  if (key === storageKey || key.startsWith(`${storageKey}:copy:`)) return { draftId: null };
  if (key.startsWith(`${storageKey}:draft:`)) return { draftId: key.slice(`${storageKey}:draft:`.length) };
  return null;
}

/**
 * Đăng xuất ở bất kỳ trang nào (bấm nút hoặc tự đăng xuất — 27/11/2026): đơn tạo dở còn trong bản tự lưu của tài khoản
 * (đơn mới, đơn copy, nháp đang sửa) → lưu vào Đơn nháp rồi xóa bản tự lưu, đăng nhập lại trang tạo đơn trống.
 * Lưu lỗi (mất mạng) thì giữ bản tự lưu — đăng nhập lại form vẫn điền lại. Đặt 1 lần trong khung trang đã đăng nhập.
 */
export function useLogoutDraftSaver() {
  const session = useSession();
  const saveDraft = useSaveDraft();
  const updateDraft = useUpdateDraft();
  const run = useRef<() => Promise<string | void>>(async () => undefined);
  run.current = async () => {
    if (session.data?.status !== 'authenticated') return;
    const profile = session.data.user;
    const storageKey = autosaveKey(profile);
    flushAutosave();
    const keys = Object.keys(window.localStorage);
    let saved = 0;
    for (const key of keys) {
      const target = autosaveTarget(storageKey, key);
      const values = target ? readAutosave(key) : undefined;
      if (!target || !values || !formHasData(values, profile)) continue;
      const draft = buildDraftPayload(values, 'draft');
      // Nháp đang sửa đã bị in / xóa ở nơi khác → lưu thành nháp mới, không mất dữ liệu.
      if (target.draftId) await updateDraft.mutateAsync({ id: target.draftId, draft }).catch(() => saveDraft.mutateAsync(draft));
      else await saveDraft.mutateAsync(draft);
      window.localStorage.removeItem(key);
      saved++;
    }
    clearAllAutosave(storageKey);
    return saved ? '/drafts' : undefined;
  };
  useEffect(() => onBeforeIdleLogout(() => run.current()), []);
}
