import { useState, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { useI18n } from '@/shared/i18n';
import { Button, DataTable, LinkButton, StatusPill, type Column } from '@/shared/ui';
import { useDeleteDraft, useDrafts, type Draft } from '../api';
import { TermsDialog } from '@/features/terms';
import { useIssueAndPrint } from '../hooks/useIssueAndPrint';
import { issueDocs, issueDocsMany, type IssueDoc } from '../lib/issue-docs';
import { isFreshDraft } from '../lib/fresh-drafts';
import styles from '../pages/DraftsPage.module.css';
import { DraftDetailModal, scrollToTop } from './DraftDetailModal';

/**
 * Bảng đơn nháp & chưa in: bấm vào dòng (hoặc Xem) để xem chi tiết · Sửa · Copy (tạo đơn mới từ nháp) · In & cấp bill (mở bản in A4) · Xóa.
 * Tick chọn nhiều đơn chưa in rồi "In & cấp bill" 1 lần (19/11/2026). Dùng ở trang Đơn nháp và dưới form tạo đơn 1 trang.
 * `title` (23/11/2026, dưới form tạo đơn): tiêu đề nằm cùng hàng với nút in nhiều đơn — 1 hàng thay vì 2.
 */
export function DraftsTable({ limit, title }: { limit?: number; title?: ReactNode }) {
  const { data = [], isLoading, isError, refetch } = useDrafts();
  const print = useIssueAndPrint();
  const remove = useDeleteDraft();
  const rows = limit ? data.slice(0, limit) : data;
  const [viewing, setViewing] = useState<Draft | null>(null);
  // In & cấp bill: hiện Điều khoản dịch vụ, khách tick đồng ý mới cấp bill và in.
  const [terms, setTerms] = useState<{ ids: readonly string[]; docs: readonly IssueDoc[]; onDone?: () => void } | null>(null);
  // Đơn đã tick để in nhiều đơn 1 lần — chỉ đơn chưa in (ready) còn trong danh sách.
  const [picked, setPicked] = useState<ReadonlySet<string>>(new Set());
  const readyRows = rows.filter(d => d.stt === 'ready');
  const selected = readyRows.filter(d => picked.has(d.id));
  const allPicked = readyRows.length > 0 && selected.length === readyRows.length;
  const toggle = (id: string) => setPicked(prev => {
    const next = new Set(prev);
    if (next.has(id)) next.delete(id); else next.add(id);
    return next;
  });
  const { t } = useI18n();

  const columns: ReadonlyArray<Column<Draft>> = [
    {
      key: 'pick',
      header: (
        <input type="checkbox" className={styles.check} checked={allPicked} disabled={!readyRows.length}
          onChange={() => setPicked(allPicked ? new Set() : new Set(readyRows.map(d => d.id)))} aria-label={t('Chọn tất cả đơn chưa in')} />
      ),
      width: 44,
      render: d => (
        <input type="checkbox" className={styles.check} checked={picked.has(d.id)} disabled={d.stt !== 'ready'} onChange={() => toggle(d.id)}
          aria-label={t('Chọn đơn {name}', { name: d.cnee })} title={d.stt === 'ready' ? undefined : t('Hoàn thiện đơn trước khi in')} />
      )
    },
    {
      key: 'cnee',
      header: 'Người nhận',
      render: d => (
        <>
          <span className={styles.strong}>{t(d.cnee || '—')}</span>
          {isFreshDraft(d.id) && <> <StatusPill tone="success">{t('Mới')}</StatusPill></>}
          {/* Kiểu 3 (02/12/2026): bỏ cột Trạng thái — cả bảng đều là nháp; dưới tên ghi đơn đủ để in chưa */}
          <span className={d.stt === 'ready' ? styles.readyNote : styles.missingNote}>
            {t(d.stt === 'ready' ? 'Sẵn sàng in' : 'Còn thiếu thông tin')}
            {d.createdByVietAn && <span className={styles.byVietAn}>{t('Việt An tạo giúp')}</span>}
          </span>
        </>
      )
    },
    { key: 'ct', header: 'Nước đến', render: d => d.ct },
    { key: 'svc', header: 'Dịch vụ', render: d => <span className={styles.muted}>{t(d.service)}</span> },
    { key: 'pcs', header: 'Kiện / cân', render: d => <span className={styles.nowrap}>{t(d.pcs)}</span> },
    { key: 'content', header: 'Nội dung', render: d => t(d.content) },
    { key: 'date', header: 'Tạo lúc', render: d => <span className={`${styles.muted} tabular`}>{d.date}</span> },
    {
      key: 'act',
      header: '',
      width: 210,
      // Bảng kiểu 3, thao tác kiểu 1 (02/12/2026): link chữ Tiếp tục / Sửa · Copy · Xóa + nút nhỏ "In" cho đơn sẵn sàng; bấm dòng = Xem
      render: d => {
        const ready = d.stt === 'ready';
        const printing = print.pendingId === d.id;
        return (
          <div className={styles.linkActions}>
            <Link to={`/orders/new?draft=${encodeURIComponent(d.id)}`} onClick={scrollToTop}>{t(ready ? 'Sửa' : 'Tiếp tục')}</Link>
            <Link to={`/orders/new?copyDraft=${encodeURIComponent(d.id)}`} onClick={scrollToTop} title={t('Tạo đơn mới chép từ đơn này')}>{t('Copy')}</Link>
            <button type="button" className={styles.deleteLink} onClick={() => remove.mutate(d.id)} aria-label={t('Xóa đơn nháp {name}', { name: d.cnee })}>{t('Xóa')}</button>
            {/* Ô nút In luôn giữ chỗ (đơn chưa đủ thì trống) để các cột thao tác thẳng hàng giữa các dòng */}
            {ready ? (
              <Button size="sm" variant="primary" onClick={() => setTerms({ ids: [d.id], docs: issueDocs(d.payload) })} disabled={printing || print.pendingMany} title={t('Cấp mã bill và in vận đơn A4, invoice, nhãn A6')}>
                {t(printing ? 'Đang in…' : 'In')}
              </Button>
            ) : <span aria-hidden="true" />}
          </div>
        );
      }
    }
  ];

  return (
    <>
      {(readyRows.length > 1 || title) && (
        <div className={styles.bulk}>
          <span className={styles.bulkLead}>
            {title}
            <span className={styles.muted}>{selected.length > 0 && t('Đã chọn {n} đơn chưa in', { n: selected.length })}</span>
          </span>
          {readyRows.length > 1 && <Button size="sm" variant="primary" disabled={!selected.length || print.isPending}
            onClick={() => setTerms({ ids: selected.map(d => d.id), docs: issueDocsMany(selected.map(d => d.payload)), onDone: () => setPicked(new Set()) })}>
            {t(print.pendingMany ? 'Đang in…' : 'In & cấp bill')}
          </Button>}
        </div>
      )}
      <DataTable
        caption="Đơn nháp và chưa in"
        columns={columns}
        rows={rows}
        rowKey={d => d.id}
        // Đơn vừa lưu (form / Excel, 23/11/2026): dòng sáng lên rồi nhạt dần để khách dễ thấy.
        rowClassName={d => (isFreshDraft(d.id) ? styles.rowNew : undefined)}
        loading={isLoading}
        // 02/12/2026: co theo khung, không bắt kéo ngang (trước 1080) — cột chữ tự xuống dòng, cột thao tác giữ 1 hàng
        minWidth={720}
        onRowClick={setViewing}
        empty={
          isError
            ? { title: 'Không tải được đơn nháp', action: <Button onClick={() => void refetch()}>{t('Thử lại')}</Button> }
            : { title: 'Chưa có đơn nháp', description: 'Đơn đang làm dở hoặc chưa in sẽ hiện ở đây.' }
        }
      />
      {/* Dưới form tạo đơn chỉ hiện `limit` đơn — menu không còn mục Đơn nháp (02/12/2026) nên có link xem hết. */}
      {limit && data.length > limit && (
        <p className={styles.muted}>
          <LinkButton size="sm" variant="ghost" to="/drafts">{t('Xem tất cả {n} đơn nháp', { n: data.length })}</LinkButton>
        </p>
      )}
      <DraftDetailModal
        draft={viewing}
        onClose={() => setViewing(null)}
        printing={!!viewing && print.pendingId === viewing.id}
        onPrint={d => setTerms({ ids: [d.id], docs: issueDocs(d.payload), onDone: () => setViewing(null) })}
      />
      <TermsDialog
        open={!!terms}
        onClose={() => setTerms(null)}
        onAccept={() => {
          if (terms?.ids.length === 1) print.run(terms.ids[0]!, terms.onDone, undefined, undefined, terms.docs);
          else if (terms) print.runMany(terms.ids, terms.docs, terms.onDone);
          setTerms(null);
        }}
      />
    </>
  );
}
