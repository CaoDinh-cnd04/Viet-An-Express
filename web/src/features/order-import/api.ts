import { useMutation, useQueryClient } from '@tanstack/react-query';
import { http } from '@/shared/api/http';
import { orderKeys } from '@/features/orders';
import { draftKeys, markFreshDrafts } from '@/features/drafts';
import { useEnsureCustomer } from '@/features/auth';
import { buildImportForm } from './lib/import-rows';
import type { ImportDefaults, ImportResult } from './types';

interface ImportResponse {
  message?: string;
  data: ImportResult;
}

interface ImportInput {
  file: File;
  defaults: ImportDefaults;
}

/** Kiểm tra file Excel: backend đọc, đối chiếu từng dòng với file mẫu — chưa tạo đơn. */
export function usePreviewImport() {
  return useMutation({
    mutationFn: ({ file, defaults }: ImportInput) => http.post<ImportResponse>('/orders/import/preview', buildImportForm(file, defaults))
  });
}

/** Tạo đơn cho các dòng hợp lệ (backend kiểm tra lại toàn bộ file) — đơn được cấp số vận đơn ngay. */
export function useCommitImport() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: ({ file, defaults }: ImportInput) => http.post<ImportResponse>('/orders/import', buildImportForm(file, defaults)),
    onSuccess: () => void qc.invalidateQueries({ queryKey: orderKeys.all })
  });
}

/** Lưu nháp các dòng hợp lệ (23/11/2026) — đơn chưa in, chưa cấp số; xem / sửa / in ở "Đơn nháp & chưa in". */
export function useDraftImport() {
  const qc = useQueryClient();
  const ensureCustomer = useEnsureCustomer();
  return useMutation({
    // Khách mới chưa lưu (08/12/2026): tạo dòng TCustomer lúc lưu nháp đầu tiên, không phải lúc bấm "Tạo khách mới".
    mutationFn: async ({ file, defaults }: ImportInput) => {
      await ensureCustomer();
      return http.post<ImportResponse>('/orders/import/draft', buildImportForm(file, defaults));
    },
    onSuccess: res => {
      markFreshDrafts(res.data.draftIds ?? []);
      void qc.invalidateQueries({ queryKey: draftKeys.all });
    }
  });
}
