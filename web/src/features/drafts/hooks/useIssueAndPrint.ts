import { usePrintDocuments } from '@/features/orders';
import { usePrintDraft, usePrintDrafts } from '../api';
import { ISSUE_PRINT_DOCS, type IssueDoc } from '../lib/issue-docs';

/**
 * "In & cấp bill": backend cấp mã bill + khóa đơn, rồi mở luôn 1 bản in gộp: vận đơn A4, invoice, nhãn A6.
 * Tab in được mở ngay lúc bấm (tránh bị chặn pop-up); cấp mã lỗi thì tab tự đóng, lỗi báo qua toast của usePrintDraft.
 */
export function useIssueAndPrint() {
  const issue = usePrintDraft();
  const issueMany = usePrintDrafts();
  const printDocuments = usePrintDocuments();

  /**
   * <paramref>getId</paramref>: id đơn có sẵn, hoặc hàm lưu đơn trước rồi trả id (Tạo đơn & in bill) — chạy sau khi đã mở tab in.
   * onDone: cấp bill xong; onFail: lưu / cấp bill lỗi (tab in tự đóng).
   * duty: hình thức chịu thuế (DDU / DDP) khách chọn ở form tạo đơn — chỉ in lên invoice, không lưu.
   * docs: chứng từ in (mặc định bill A4 + invoice + nhãn A6; nháp chưa khai invoice bỏ invoice — lib/issue-docs).
   */
  const run = (getId: string | (() => Promise<string>), onDone?: () => void, onFail?: () => void, duty?: string,
    docs: readonly IssueDoc[] = ISSUE_PRINT_DOCS) =>
    void printDocuments(
      () =>
        (typeof getId === 'string' ? Promise.resolve(getId) : getId())
          .then(id => issue.mutateAsync(id))
          .then(res => {
            onDone?.();
            return res.billCode ? [res.billCode] : [];
          })
          .catch(() => {
            onFail?.();
            return [];
          }),
      docs,
      { duty }
    );

  /** In & cấp bill nhiều nháp 1 lần: cấp lần lượt rồi mở 1 bản in gộp (docs: lib/issue-docs issueDocsMany). */
  const runMany = (ids: readonly string[], docs: readonly IssueDoc[], onDone?: () => void) =>
    void printDocuments(
      () => issueMany.mutateAsync(ids).then(r => { onDone?.(); return r.bills; }).catch(() => [] as string[]),
      docs
    );

  return {
    run,
    runMany,
    isPending: issue.isPending || issueMany.isPending,
    pendingId: issue.isPending ? issue.variables : undefined,
    pendingMany: issueMany.isPending
  };
}
