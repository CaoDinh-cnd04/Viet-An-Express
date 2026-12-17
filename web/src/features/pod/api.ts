import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { http } from '@/shared/api/http';

/** POD (biên bản giao hàng) CS tải lên — chỉ CS / quản trị Việt An (09/12/2026), xem API_CONTRACT.md. */
export interface PodInfo {
  bill: string;
  /** Giờ giao trên POD (giờ địa phương), "yyyy-MM-ddTHH:mm". */
  deliveredAt: string;
  receiver: string;
  location?: string | null;
  uploadedBy?: string | null;
  uploadedAt: string;
  /** Chỉ khi lưu: false = chưa ghi được vào HTML hành trình CMS (Order_TrackingDetail). */
  cmsUpdated?: boolean | null;
}

export interface PodFields {
  bill?: string | null;
  delivered: boolean;
  deliveredAt?: string | null;
  receiver?: string | null;
  location?: string | null;
}

const podKey = (bill: string) => ['pod', bill] as const;

export function usePod(bill: string, enabled: boolean) {
  return useQuery({
    queryKey: podKey(bill),
    queryFn: () => http.get<{ data: PodInfo | null }>(`/vietan/pod/${encodeURIComponent(bill)}`).then(r => r.data),
    enabled,
    retry: false
  });
}

/** Đọc file POD → điền sẵn form (chưa lưu). */
export function useReadPod() {
  return useMutation({
    mutationFn: (file: File) => {
      const body = new FormData();
      body.append('file', file);
      return http.post<{ data: PodFields }>('/vietan/pod/read', body).then(r => r.data);
    }
  });
}

export function useSavePod(bill: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (v: { file: File | null; deliveredAt: string; receiver: string; location: string }) => {
      const body = new FormData();
      if (v.file) body.append('file', v.file);
      body.append('deliveredAt', v.deliveredAt);
      body.append('receiver', v.receiver);
      body.append('location', v.location);
      return http.put<{ data: PodInfo }>(`/vietan/pod/${encodeURIComponent(bill)}`, body).then(r => r.data);
    },
    onSuccess: () => {
      void qc.invalidateQueries({ queryKey: podKey(bill) });
      void qc.invalidateQueries({ queryKey: ['public-tracking'] });
    }
  });
}

export function useDeletePod(bill: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: () => http.delete(`/vietan/pod/${encodeURIComponent(bill)}`),
    onSuccess: () => {
      void qc.invalidateQueries({ queryKey: podKey(bill) });
      void qc.invalidateQueries({ queryKey: ['public-tracking'] });
    }
  });
}

/** Mở file PDF của POD ở tab mới (cần cookie đăng nhập nên tải qua API rồi mở blob). */
export async function openPodFile(bill: string) {
  const { blob } = await http.getFile(`/vietan/pod/${encodeURIComponent(bill)}/file`);
  const url = URL.createObjectURL(blob);
  window.open(url, '_blank', 'noopener');
  setTimeout(() => URL.revokeObjectURL(url), 60_000);
}
