import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getErrorMessage, http } from '@/shared/api/http';
import { useI18n } from '@/shared/i18n';
import { useToast } from '@/shared/ui';
import { useEnsureCustomer, useSession } from '@/features/auth';
import { orderKeys } from '@/features/orders';
import { TERMS, termsVersion } from '@/features/terms';
import { markFreshDrafts } from './lib/fresh-drafts';

/** Đơn nháp — docs/API_CONTRACT.md §2. 'draft' = đang làm dở, 'ready' = đã xong, chờ in. */
export interface Draft {
  id: string;
  stt: 'draft' | 'ready';
  cnee: string;
  ct: string;
  service: string;
  branch: string;
  ref: string;
  pcs: string;
  content: string;
  date: string;
  payload?: Record<string, unknown>;
  /** Nhân viên Việt An tạo giúp khách (MaVanDon.CreateUser > 0). */
  createdByVietAn?: boolean;
}

export type NewDraft = Omit<Draft, 'id' | 'date'>;

export const draftKeys = { all: ['drafts'] as const };

export function useDrafts() {
  // Khách mới chưa lưu (08/12/2026) chưa có nháp — chưa có CustomerID, API từ chối.
  const session = useSession();
  const pending = session.data?.status === 'authenticated' && session.data.user.pendingNewCustomer === true;
  return useQuery({
    queryKey: draftKeys.all,
    queryFn: () => http.get<{ data: Draft[] }>('/drafts').then(r => r.data),
    enabled: !pending,
    placeholderData: pending ? [] : undefined
  });
}

export function useSaveDraft() {
  const qc = useQueryClient();
  const ensureCustomer = useEnsureCustomer();
  return useMutation({
    // Khách mới chưa lưu: lưu nháp đầu tiên thì tạo khách (cấp CustomerID) rồi mới lưu.
    mutationFn: async (draft: NewDraft) => {
      await ensureCustomer((draft.payload?.shipper as { tel?: string } | undefined)?.tel);
      return http.post<{ data: Draft }>('/drafts', draft).then(r => r.data);
    },
    onSuccess: res => {
      markFreshDrafts([res.id]);
      void qc.invalidateQueries({ queryKey: draftKeys.all });
    }
  });
}

/** Cập nhật đơn nháp đang sửa (mở từ nút Sửa). Endpoint mới — xem API_CONTRACT.md. */
export function useUpdateDraft() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: ({ id, draft }: { id: string; draft: NewDraft }) => http.put<{ data: Draft }>(`/drafts/${encodeURIComponent(id)}`, draft).then(r => r.data),
    // Lỗi cũng tải lại: nháp có thể vừa được in / xóa ở nơi khác (DRAFT_CHANGED).
    onSettled: () => void qc.invalidateQueries({ queryKey: draftKeys.all })
  });
}

export function useDeleteDraft() {
  const qc = useQueryClient();
  const toast = useToast();
  return useMutation({
    mutationFn: (id: string) => http.delete(`/drafts/${encodeURIComponent(id)}`),
    onSuccess: () => toast.show('Đã xóa đơn nháp', 'success'),
    onError: e => toast.show(getErrorMessage(e), 'error'),
    // Lỗi cũng tải lại: nháp có thể vừa được in ở nơi khác (DRAFT_CHANGED).
    onSettled: () => void qc.invalidateQueries({ queryKey: draftKeys.all })
  });
}

/**
 * In & cấp bill nhiều đơn nháp 1 lần (19/11/2026, khách tạo 3-4 đơn rồi in luôn): cấp lần lượt từng đơn qua cùng API 1 đơn,
 * đơn lỗi thì bỏ qua và báo 1 lần cuối cùng; trả danh sách mã bill đã cấp để mở 1 bản in gộp.
 */
export function usePrintDrafts() {
  const qc = useQueryClient();
  const toast = useToast();
  const { t } = useI18n();
  return useMutation({
    mutationFn: async (ids: readonly string[]) => {
      const bills: string[] = [];
      const errors: string[] = [];
      for (const id of ids) {
        try {
          const res = await http.post<{ message: string; billCodes: string[] }>(`/drafts/${encodeURIComponent(id)}/print`, {
            acceptTerms: true,
            termsVersion: termsVersion(TERMS)
          });
          bills.push(...res.billCodes);
        } catch (e) {
          errors.push(getErrorMessage(e));
        }
      }
      return { bills, errors };
    },
    onSuccess: ({ bills, errors }) => {
      if (bills.length) toast.show(t('Đã cấp {n} mã bill: {bills}', { n: bills.length, bills: bills.join(', ') }), 'success');
      if (errors.length) toast.show(t('{n} đơn chưa in được: {reason}', { n: errors.length, reason: errors[0] ?? '' }), 'error');
    },
    onSettled: () => {
      void qc.invalidateQueries({ queryKey: draftKeys.all });
      void qc.invalidateQueries({ queryKey: orderKeys.all });
    }
  });
}

/** In đơn: backend cấp mã bill, khóa đơn và chuyển sang "Đơn hàng của tôi". Khách đã đồng ý Điều khoản dịch vụ (bắt buộc). */
export function usePrintDraft() {
  const qc = useQueryClient();
  const toast = useToast();
  return useMutation({
    mutationFn: (id: string) =>
      http.post<{ message: string; billCodes: string[] }>(`/drafts/${encodeURIComponent(id)}/print`, {
        acceptTerms: true,
        termsVersion: termsVersion(TERMS)
      }),
    onSuccess: res => toast.show(res.message, 'success'),
    onError: e => toast.show(getErrorMessage(e), 'error'),
    // Lỗi cũng tải lại: người khác vừa in / xóa đơn này thì danh sách cập nhật theo.
    onSettled: () => {
      void qc.invalidateQueries({ queryKey: draftKeys.all });
      void qc.invalidateQueries({ queryKey: orderKeys.all });
    }
  });
}
