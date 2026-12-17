import { useCallback, useEffect, useRef } from 'react';
import { useWatch, type UseFormReturn } from 'react-hook-form';
import { useLocation, useNavigate, useSearchParams } from 'react-router-dom';
import { defaultHub } from '@/shared/config/domain';
import { NEW_CUSTOMER_AUTOSAVE_PREFIX } from '@/shared/lib/new-customer-autosave';
import { useDebouncedCallback } from '@/shared/lib/useDebouncedCallback';
import { useToast } from '@/shared/ui';
import { useDrafts } from '@/features/drafts';
import { useOrderCopy } from '../api';
import { onFlushAutosave } from '../lib/autosave-flush';
import { cleanLoadedContacts, copyOrderValues, withFreshPackages } from '../lib/copy-order';
import { defaultValues, useServiceCatalog, type CreateOrderValues } from '@/features/order-form';

/**
 * Khóa bản tự lưu theo tài khoản đang đăng nhập (mã khách + tên đăng nhập) — admin đăng xuất, nhân viên đăng nhập
 * cùng tab sẽ không thấy đơn đang điền dở (kèm người gửi) của tài khoản trước. Nhân viên Việt An làm thay khách: thêm tiền tố "va:"
 * (không trùng tài khoản con cùng tên) và đổi khách là đổi khóa — không hiện nhầm đơn dở của khách trước.
 */
export function autosaveKey(user?: { customerCode: string; customerId?: number; userName?: string; accountType?: string; newCustomer?: boolean } | null): string {
  if (!user) return 'va.createOrder.autosave';
  const who = `${user.accountType === 'vietan' ? 'va:' : ''}${user.userName ?? ''}`;
  // Khách mới: khóa chung theo nhân viên (08/12/2026) — CustomerID chỉ có lúc lưu nháp / in đầu tiên, theo ID / mã thì khóa đổi giữa lúc
  // đang nhập đơn. Đổi khách / tạo khách mới khác thì xóa khóa này (clearNewCustomerAutosave) nên không mở nhầm đơn của khách mới trước.
  if (user.newCustomer) return `${NEW_CUSTOMER_AUTOSAVE_PREFIX}${who}`;
  // Theo CustomerID (08/12/2026): mã khách CMS có thể trùng (LEHAIDANG của 2 người khác nhau) → trước theo mã thì nhân viên đổi giữa 2 khách
  // trùng mã sẽ mở nhầm đơn đang điền của người kia. Không có ID mới dùng mã.
  const customer = user.customerId ? `id${user.customerId}` : user.customerCode;
  return `va.createOrder.autosave:${customer}:${who}`;
}

/** Khóa bản tự lưu của 1 đơn nháp đang sửa — tách khỏi bản tự lưu của đơn mới. Hàm thuần — có test. */
export function draftAutosaveKey(storageKey: string, draftId: string): string {
  return `${storageKey}:draft:${draftId}`;
}

export const copyAutosaveKey = (storageKey: string, bill: string): string => `${storageKey}:copy:${bill}`;

/** Khóa ghi tham số đơn đang làm dở gần nhất ("draft=…" / "from=…") — xem useOrderPrefill. */
export const lastWorkKey = (storageKey: string): string => `${storageKey}:last`;

/**
 * Tham số URL để mở lại đơn copy / nháp đang làm dở khi vào "Tạo đơn" không tham số; null = không có hoặc bản tự lưu đã mất
 * (đơn đã tạo / nháp đã xóa) — khi đó xóa luôn dấu nhớ. Hàm có test.
 */
export function resumeTarget(storageKey: string): string | null {
  try {
    const last = window.localStorage.getItem(lastWorkKey(storageKey));
    // "&all=1": đơn copy từ trang "Tất cả đơn hàng" — đơn gốc của khách khác, mở lại phải giữ tham số này mới đọc được.
    const m = last ? /^(draft|from)=(.+?)(&all=1)?$/.exec(last) : null;
    if (!m) return null;
    const saved = m[1] === 'draft' ? draftAutosaveKey(storageKey, m[2]!) : copyAutosaveKey(storageKey, m[2]!);
    if (window.localStorage.getItem(saved)) return `${m[1]}=${encodeURIComponent(m[2]!)}${m[3] ?? ''}`;
    window.localStorage.removeItem(lastWorkKey(storageKey));
  } catch { /* storage unavailable */ }
  return null;
}

/**
 * Xóa mọi bản tự lưu của tài khoản / khách này (đơn mới, đơn copy, nháp đang sửa, dấu nhớ đơn làm dở). Dùng khi bấm "Tạo khách mới":
 * backend dùng lại dòng khách mới trống của nhân viên (cùng ID) nên không xóa thì mở lại đơn làm dở của lần trước (vd đơn copy).
 */
export function clearAllAutosave(storageKey: string): void {
  try {
    const keys = Array.from({ length: window.localStorage.length }, (_, i) => window.localStorage.key(i));
    for (const k of keys) if (k && (k === storageKey || k.startsWith(`${storageKey}:`))) window.localStorage.removeItem(k);
  } catch { /* storage unavailable */ }
}

/**
 * Bản tự lưu (localStorage từ 27/11/2026, trước sessionStorage) — giữ dữ liệu khi F5, rời trang, đăng xuất / đăng nhập lại,
 * đóng tab hay trình duyệt bị tắt ngang. Khóa theo tài khoản nên tài khoản khác cùng máy không thấy.
 */
export function readAutosave(key: string): CreateOrderValues | undefined {
  try {
    const raw = window.localStorage.getItem(key);
    // Ghép từng nhóm với mặc định — bản tự lưu cũ có thể thiếu trường mới của form (vd goods.multi).
    return raw ? copyOrderValues(JSON.parse(raw) as Partial<CreateOrderValues>) : undefined;
  } catch {
    return undefined;
  }
}

export function clearAutosave(key: string): void {
  try {
    window.localStorage.removeItem(key);
  } catch {
    /* storage bị chặn */
  }
}

const looksLikeForm = (v: unknown): v is CreateOrderValues =>
  !!v && typeof v === 'object' && 'shipper' in v && 'receiver' in v && 'shipment' in v;

/**
 * Nguồn dữ liệu ban đầu của form tạo đơn (ưu tiên theo thứ tự):
 * - ?draft=<id>   : mở lại đơn nháp để sửa — có thay đổi chưa lưu trong phiên (tải lại trang giữa chừng) thì khôi phục bản đó,
 *                   không thì dùng payload đã lưu.
 * - ?from=<bill>  : nhân bản từ đơn đã tạo.
 * - ?carrier=&country= : chọn dịch vụ từ trang Giá & gợi ý.
 * - không có tham số: khôi phục bản tự lưu trong phiên.
 * Trả về id đơn nháp đang sửa (nếu có) để trang gọi cập nhật thay vì tạo mới.
 */
export function useOrderPrefill(form: UseFormReturn<CreateOrderValues>, storageKey: string): {
  draftId: string | null;
  finishAutosave: (opts?: { startNew?: CreateOrderValues }) => void;
  copyLoading: boolean;
  copyError: unknown;
  retryCopy: () => void;
} {
  const [params] = useSearchParams();
  const navigate = useNavigate();
  const { pathname, search, state } = useLocation();
  /**
   * Bấm "Copy đơn" ở danh sách / chi tiết đơn (state freshCopy, 12/11/2026): luôn chép lại đúng đơn gốc, bỏ bản đang sửa dở
   * của lần chép trước (vd đã đổi người nhận). Tải lại trang / vào lại qua menu "Tạo đơn" không có dấu này nên vẫn giữ bản sửa dở.
   */
  const freshCopy = (state as { freshCopy?: boolean } | null)?.freshCopy === true;
  const toast = useToast();
  const catalog = useServiceCatalog();
  const draftId = params.get('draft');
  // Đơn mới và từng đơn nháp có bản tự lưu riêng.
  const fromBill = params.get('from');
  const key = draftId ? draftAutosaveKey(storageKey, draftId) : fromBill ? copyAutosaveKey(storageKey, fromBill) : storageKey;
  const carrier = params.get('carrier');
  const country = params.get('country');
  const drafts = useDrafts();
  // Copy từ trang "Tất cả đơn hàng" (nhân viên Việt An, 19/11/2026): ?all=1 đọc đơn gốc trong mọi khách phụ trách;
  // ?newSender=1 = vừa tạo khách mới cho đơn copy → chỉ chép invoice (20/11/2026; trước chép cả đơn trừ người gửi).
  const allCustomers = params.get('all') === '1';
  const source = useOrderCopy(draftId ? null : fromBill, allCustomers);
  const blankSender = params.get('newSender') === '1';
  const applied = useRef<string | null>(null);
  /**
   * Đơn đang làm dở gần nhất (11/11/2026): đơn copy / đơn nháp đang sửa có bản tự lưu ở khóa riêng (?from= / ?draft=) — rời sang
   * trang khác rồi bấm menu "Tạo đơn" (không tham số) trước đây chỉ đọc khóa đơn mới nên mất hết (cả người nhận).
   * Ghi lại tham số của đơn đang làm; vào "Tạo đơn" không tham số thì mở lại đúng đơn đó (còn bản tự lưu).
   */
  const lastKey = lastWorkKey(storageKey);
  const rememberWork = useCallback(() => {
    try {
      if (draftId) window.localStorage.setItem(lastKey, `draft=${draftId}`);
      else if (fromBill) window.localStorage.setItem(lastKey, `from=${fromBill}${allCustomers ? '&all=1' : ''}`);
      else window.localStorage.removeItem(lastKey);
    } catch { /* storage unavailable */ }
  }, [draftId, fromBill, allCustomers, lastKey]);
  const writeCopy = useCallback((v: unknown) => {
    try { window.localStorage.setItem(key, JSON.stringify(v)); } catch { /* storage unavailable */ }
    rememberWork();
  }, [key, rememberWork]);

  // Vào "Tạo đơn" không tham số mà còn đơn copy / nháp đang làm dở trong phiên → mở lại đơn đó.
  const resumed = useRef(false);
  useEffect(() => {
    if (resumed.current) return;
    resumed.current = true;
    if (draftId || fromBill || carrier || country || params.has('copyDraft')) return;
    const target = resumeTarget(storageKey);
    if (target) navigate(`${pathname}?${target}`, { replace: true });
  }, [draftId, fromBill, carrier, country, params, storageKey, navigate, pathname]);

  // Mở đơn nháp
  useEffect(() => {
    if (!draftId || applied.current === `draft:${draftId}`) return;
    const draft = drafts.data?.find(d => d.id === draftId);
    if (!draft) return;
    applied.current = `draft:${draftId}`;
    const unsaved = readAutosave(draftAutosaveKey(storageKey, draftId));
    if (unsaved) {
      form.reset(unsaved);
      toast.show('Đã khôi phục thay đổi chưa lưu của đơn nháp này.');
    // Ghép từng nhóm với giá trị mặc định: nháp đọc từ dbo.MaVanDon thiếu trường form (vd goods.multi) → không báo lỗi ô ẩn.
    } else if (looksLikeForm(draft.payload)) form.reset(cleanLoadedContacts(copyOrderValues(draft.payload)));
    else form.reset({ ...defaultValues(), receiver: { ...defaultValues().receiver, company: draft.cnee, country: draft.ct }, service: { ...defaultValues().service, reference: draft.ref } });
  }, [draftId, drafts.data, form, storageKey, toast]);

  // Copy đơn nháp thành đơn mới (?copyDraft=<id>, nút Copy ở "Đơn nháp & chưa in", 19/11/2026): chép như Copy đơn đã tạo
  // (để trống chi tiết kiện), ghi vào bản tự lưu của đơn mới rồi bỏ tham số — từ đó là đơn mới bình thường, nháp gốc giữ nguyên.
  const copyDraftId = draftId || fromBill ? null : params.get('copyDraft');
  useEffect(() => {
    if (!copyDraftId || applied.current === `copyDraft:${copyDraftId}`) return;
    const draft = drafts.data?.find(d => d.id === copyDraftId);
    if (!draft) return;
    applied.current = `copyDraft:${copyDraftId}`;
    const values = looksLikeForm(draft.payload)
      ? withFreshPackages(cleanLoadedContacts(copyOrderValues(draft.payload)))
      : { ...defaultValues(), receiver: { ...defaultValues().receiver, company: draft.cnee, country: draft.ct } };
    form.reset(values);
    try { window.localStorage.setItem(storageKey, JSON.stringify(values)); } catch { /* storage unavailable */ }
    navigate(pathname, { replace: true });
  }, [copyDraftId, drafts.data, form, storageKey, navigate, pathname]);

  // Nháp không còn (đã xoá hoặc đã in bill, vd xoá ở "Đơn nháp & chưa in" rồi bấm Back): bỏ ?draft khỏi URL để trang
  // về chế độ tạo đơn mới — không giữ tiêu đề "Sửa đơn nháp" và không gửi cập nhật vào nháp đã mất.
  // Chỉ kết luận khi danh sách nháp đã tải xong (không đang tải lại) — tránh báo nhầm ngay sau khi vừa lưu nháp mới.
  useEffect(() => {
    if (!draftId || applied.current === `draft:${draftId}` || !drafts.isSuccess || drafts.isFetching) return;
    if (drafts.data.some(d => d.id === draftId)) return;
    clearAutosave(draftAutosaveKey(storageKey, draftId));
    toast.show('Đơn nháp này không còn (đã xóa hoặc đã in bill) — chuyển sang tạo đơn mới.');
    navigate(pathname, { replace: true });
  }, [draftId, drafts.isSuccess, drafts.isFetching, drafts.data, storageKey, toast, navigate, pathname]);

  // Copy toàn bộ form; bản đang sửa có khóa riêng để tải lại/đổi chế độ không mất thay đổi.
  useEffect(() => {
    const appliedKey = `from:${storageKey}:${fromBill}`;
    if (draftId || !fromBill || !source.data || applied.current === appliedKey) return;
    applied.current = appliedKey;
    const saved = freshCopy ? undefined : readAutosave(key);
    // Bản đang sửa dở (lưu tạm) giữ nguyên; lần đầu chép thì để trống chi tiết kiện hàng như đơn mới (12/11/2026).
    const copied = withFreshPackages(cleanLoadedContacts(copyOrderValues(source.data)));
    // Khách mới (20/11/2026): chỉ chép invoice — người gửi, người nhận, dịch vụ, hàng để trống như đơn mới.
    const values = saved ? copyOrderValues(saved) : blankSender ? { ...defaultValues(), invoice: copied.invoice } : copied;
    form.reset(values);
    writeCopy(values);
    // Bỏ dấu "chép mới" khỏi lịch sử trình duyệt: tải lại trang sau đó phải giữ bản đang sửa, không chép lại từ đầu.
    if (freshCopy) navigate(`${pathname}${search}`, { replace: true, state: null });
  }, [draftId, fromBill, source.data, form, key, storageKey, writeCopy, freshCopy, navigate, pathname, search, blankSender]);

  // Chọn dịch vụ từ trang Giá
  useEffect(() => {
    if (draftId || fromBill || !carrier || applied.current === `carrier:${carrier}`) return;
    applied.current = `carrier:${carrier}`;
    const name = Object.keys(catalog).find(c => carrier.startsWith(c)) ?? carrier;
    // Hub tự được chọn theo hãng trong ServiceSection
    if (catalog[name]) {
      form.setValue('service.carrier', name, { shouldDirty: true });
      form.setValue('service.hub', defaultHub(name, undefined, catalog), { shouldDirty: true });
    }
    if (country) form.setValue('receiver.country', country);
  }, [draftId, fromBill, carrier, country, form, catalog]);

  // Tự lưu trong phiên — cả đơn mới lẫn đơn nháp đang sửa (mỗi nháp 1 khóa), chỉ khi có thay đổi chưa lưu.
  const values = useWatch({ control: form.control });
  const stopped = useRef(false);
  const save = useDebouncedCallback((target: string, v: unknown) => {
    if (stopped.current) return;
    try {
      window.localStorage.setItem(target, JSON.stringify(v));
    } catch {
      /* storage bị chặn */
    }
  }, 600);
  useEffect(() => {
    if (stopped.current || !form.formState.isDirty) return;
    if (fromBill && !draftId && applied.current === `from:${storageKey}:${fromBill}`) {
      writeCopy(form.getValues());
    } else {
      save(key, values);
      rememberWork();
    }
  }, [values, key, form.formState.isDirty, save, fromBill, draftId, storageKey, form, writeCopy, rememberWork]);

  // Đăng xuất: ghi ngay bản đang sửa (không đợi debounce) để useLogoutDraftSaver đẩy vào nháp.
  useEffect(() => onFlushAutosave(() => {
    if (stopped.current || !form.formState.isDirty) return;
    save.cancel();
    try { window.localStorage.setItem(key, JSON.stringify(form.getValues())); } catch { /* storage unavailable */ }
  }), [form, key, save]);

  // Đã lưu đơn: huỷ lần tự lưu còn chờ rồi xoá bản tạm. Nếu không, lần tự lưu còn chờ có thể chạy SAU khi xoá
  // (trang kế tiếp tải chậm nên form cũ vẫn còn) và lần mở "Tạo đơn" sau bị điền sẵn đơn vừa tạo.
  // startNew: vừa "Lưu nháp" (27/11/2026) → form về giá trị truyền vào (trống, giữ người gửi) để tạo tiếp bill khác, vẫn tự lưu;
  // quên đơn vừa áp dụng để mở lại đúng nháp đó từ bảng vẫn nạp lại. Không có → rời trang, dừng hẳn.
  const finishAutosave = useCallback((opts?: { startNew?: CreateOrderValues }) => {
    save.cancel();
    clearAutosave(key);
    if (key !== storageKey) clearAutosave(storageKey);
    clearAutosave(lastWorkKey(storageKey));
    if (opts?.startNew) {
      applied.current = null;
      form.reset(opts.startNew);
    } else stopped.current = true;
  }, [save, key, storageKey, form]);

  return { draftId, finishAutosave, copyLoading: !draftId && !!fromBill && source.isPending,
    copyError: !draftId && fromBill ? source.error : null, retryCopy: () => { void source.refetch(); } };
}
