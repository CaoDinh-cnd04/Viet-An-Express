/** Chứng từ in ngay khi cấp bill — in lần lượt trong 1 hộp thoại. */
export const ISSUE_PRINT_DOCS = ['bill-a4', 'invoice', 'label-a6'] as const;
export type IssueDoc = (typeof ISSUE_PRINT_DOCS)[number];

/**
 * Chứng từ in khi "In & cấp bill" 1 đơn nháp: nháp chưa khai dòng hàng invoice nào (cấp bill khi chưa khai invoice như phần mềm cũ)
 * thì bỏ invoice — không in tờ invoice trống (11/11/2026). In invoice riêng sau đó vẫn được (bảng hàng trống để ghi tay).
 * Hàm thuần — có test.
 */
export function issueDocs(payload: unknown): readonly IssueDoc[] {
  const items = (payload as { invoice?: { items?: Array<{ descEn?: unknown; descVi?: unknown }> } } | null)?.invoice?.items ?? [];
  const declared = items.some(i => [i.descEn, i.descVi].some(v => typeof v === 'string' && v.trim() !== ''));
  return declared ? ISSUE_PRINT_DOCS : ISSUE_PRINT_DOCS.filter(d => d !== 'invoice');
}

/**
 * Chứng từ khi in nhiều nháp 1 lần (19/11/2026): có ít nhất 1 nháp đã khai invoice thì in invoice (nháp chưa khai ra tờ bảng hàng trống
 * để ghi tay, như in invoice riêng); không nháp nào khai thì bỏ invoice. Hàm thuần — có test.
 */
export function issueDocsMany(payloads: readonly unknown[]): readonly IssueDoc[] {
  return payloads.some(p => issueDocs(p).includes('invoice')) ? ISSUE_PRINT_DOCS : ISSUE_PRINT_DOCS.filter(d => d !== 'invoice');
}
