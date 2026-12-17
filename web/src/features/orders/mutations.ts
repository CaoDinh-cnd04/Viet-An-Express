import { useCallback } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { ApiError, http } from '@/shared/api/http';
import { downloadBlob, fileNameFromDisposition } from '@/shared/lib/files';
import { uuid } from '@/shared/lib/uuid';
import { useToast } from '@/shared/ui';
import { fetchOrdersExport, orderKeys } from './api';
import type { BILL_A4_NO_SHIPPER_COPY, BILL_A4_SLIPS_ONLY, PRINT_DOCUMENTS } from './constants';
import { writePrintJob } from './lib/print-job';
import { orderDetailPath, ordersApiBase, useOrdersSource } from './source';
import type { ExportScope, OrderFilters } from './types';

export type PrintDoc = (typeof PRINT_DOCUMENTS)[number]['key'] | typeof BILL_A4_NO_SHIPPER_COPY | typeof BILL_A4_SLIPS_ONLY;

const errorMessage = (e: unknown) => (e instanceof ApiError ? e.message : 'Có lỗi xảy ra, vui lòng thử lại');

/**
 * In chứng từ cho 1 hoặc nhiều đơn, 1 hoặc nhiều loại (nhiều loại → backend trả trang gộp xếp theo từng đơn):
 * mở tab /print/:job NGAY khi bấm (trình duyệt không chặn pop-up), rồi chuyển lệnh in qua localStorage — tab tự tải và mở hộp thoại in.
 * Tab mở bằng noopener (tiến trình riêng): hộp thoại in đang mở không khóa trang portal, khách bấm in tiếp được ngay.
 * `bills` có thể là hàm async (vd cấp mã bill rồi mới in); trả mảng rỗng = hủy, tab tự đóng (lỗi đã báo ở nơi gọi).
 */
export function usePrintDocuments() {
  // Trang "Đơn các khách hàng": tab in gọi /vietan/orders/print (đơn của khách khác khách đang chọn).
  const managed = useOrdersSource() === 'managed';
  return useCallback(
    async (bills: readonly string[] | (() => Promise<readonly string[]>), doc: PrintDoc | readonly PrintDoc[], options?: { duty?: string; managed?: boolean }) => {
      if (Array.isArray(bills) && bills.length === 0) return;
      const id = uuid();
      const docs = typeof doc === 'string' ? doc : doc.join(',');
      // Hình thức chịu thuế (lúc tạo đơn) đi kèm lệnh in — backend in lên invoice, không lưu.
      const duty = { ...(options?.duty ? { duty: options.duty } : {}), ...(managed || options?.managed ? { managed: true as const } : {}) };
      if (Array.isArray(bills)) writePrintJob(id, { bills: [...bills], doc: docs, ...duty });
      window.open(`${import.meta.env.BASE_URL}print/${id}`, '_blank', 'noopener');
      if (Array.isArray(bills)) return;
      const list = await (bills as () => Promise<readonly string[]>)().catch(() => [] as readonly string[]);
      writePrintJob(id, list.length === 0 ? { cancel: true } : { bills: [...list], doc: docs, ...duty });
    },
    [managed]
  );
}

/** Xuất bảng kê gửi hàng (.xlsx) theo bộ lọc đang áp dụng: trang đang xem hoặc toàn bộ. */
export function useExportOrders() {
  const toast = useToast();
  const source = useOrdersSource();
  return useMutation({
    mutationFn: async ({ filters, scope }: { filters: OrderFilters; scope: ExportScope }) => {
      const { blob, disposition } = await fetchOrdersExport(filters, scope, source);
      downloadBlob(fileNameFromDisposition(disposition, 'bang-ke-gui-hang.xlsx'), blob);
    },
    onSuccess: () => toast.show('Đã xuất bảng kê gửi hàng', 'success'),
    onError: e => toast.show(errorMessage(e), 'error')
  });
}

/**
 * Nhân viên Việt An xóa đơn chưa đi (12/11/2026): POST {gốc}/{bill}/delete { reason } → MaVanDon.Status 2, đơn sang mục "Đơn đã xóa".
 * Khách không có nút này (gửi yêu cầu xóa đơn cho CS).
 */
export function useDeleteOrder() {
  const qc = useQueryClient();
  const toast = useToast();
  const source = useOrdersSource();
  return useMutation({
    mutationFn: ({ bill, reason }: { bill: string; reason: string }) =>
      http.post<{ message: string }>(`${ordersApiBase(source)}/${encodeURIComponent(bill)}/delete`, { reason: reason.trim() }),
    onSuccess: res => {
      toast.show(res.message, 'success');
      void qc.invalidateQueries({ queryKey: orderKeys.all });
    },
    onError: e => toast.show(errorMessage(e), 'error')
  });
}

/** Nhân viên Việt An khôi phục đơn đã xóa: POST {gốc}/deleted/{bill}/restore → Status 1, giữ số bill. */
export function useRestoreOrder() {
  const qc = useQueryClient();
  const toast = useToast();
  const source = useOrdersSource();
  return useMutation({
    mutationFn: (bill: string) => http.post<{ message: string }>(`${orderDetailPath(source, true, bill)}/restore`),
    onSuccess: res => {
      toast.show(res.message, 'success');
      void qc.invalidateQueries({ queryKey: orderKeys.all });
    },
    onError: e => toast.show(errorMessage(e), 'error')
  });
}
