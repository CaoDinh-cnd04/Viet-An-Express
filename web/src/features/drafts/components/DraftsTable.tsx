import { useState, type ReactNode } from 'react';
import { useI18n } from '@/shared/i18n';
import { Button, DataTable, Icon, LinkButton, StatusPill, type Column } from '@/shared/ui';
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
    { key: 'st', header: 'Trạng thái', width: 100, render: d => (d.stt === 'ready' ? <StatusPill tone="info">{t('Chưa in')}</StatusPill> : <StatusPill>{t('Nháp')}</StatusPill>) },
    {
      key: 'cnee',
      header: 'Người nhận',
      render: d => (
        <>
          <span className={styles.strong}>{t(d.cnee || '—')}</span>
          {isFreshDraft(d.id) && <> <StatusPill tone="success">{t('Mới')}</StatusPill></>}
          {d.createdByVietAn && <> <StatusPill tone="brand">{t('Việt An tạo giúp')}</StatusPill></>}
        </>
      )
    },
    { key: 'ct', header: 'Nước đến', render: d => d.ct },
    { key: 'svc', header: 'Dịch vụ', render: d => <span className={styles.muted}>{t(d.service)}</span> },
    { key: 'pcs', header: 'Kiện / cân', render: d => t(d.pcs) },
    { key: 'content', header: 'Nội dung', render: d => t(d.content) },
    { key: 'date', header: 'Tạo lúc', render: d => <span className={`${styles.muted} tabular`}>{d.date}</span> },
    {
      key: 'act',
      header: 'Thao tác',
      width: 380,
      render: d => {
        const ready = d.stt === 'ready';
        const printing = print.pendingId === d.id;
        return (
          <div className={styles.actions}>
            <Button size="sm" onClick={() => setViewing(d)}>{t('Xem')}</Button>
            <LinkButton size="sm" to={`/orders/new?draft=${encodeURIComponent(d.id)}`} onClick={scrollToTop}>{t(ready ? 'Sửa' : 'Tiếp tục')}</LinkButton>
            <LinkButton size="sm" to={`/orders/new?copyDraft=${encodeURIComponent(d.id)}`} onClick={scrollToTop} title={t('Tạo đơn mới chép từ đơn này')}>{t('Copy')}</LinkButton>
            <Button size="sm" variant="primary" onClick={() => setTerms({ ids: [d.id], docs: issueDocs(d.payload) })} disabled={!ready || printing || print.pendingMany} title={t(ready ? 'Cấp mã bill và in vận đơn A4, invoice, nhãn A6' : 'Hoàn thiện đơn trước khi in')}>
              {t(printing ? 'Đang in…' : 'In & cấp bill')}
            </Button>
            <Button size="sm" iconOnly variant="danger" onClick={() => remove.mutate(d.id)} aria-label={t('Xóa đơn nháp {name}', { name: d.cnee })}>
              <Icon name="trash" size={15} />
            </Button>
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
        minWidth={1080}
        onRowClick={setViewing}
        empty={
          isError
            ? { title: 'Không tải được đơn nháp', action: <Button onClick={() => void refetch()}>{t('Thử lại')}</Button> }
            : { title: 'Chưa có đơn nháp', description: 'Đơn đang làm dở hoặc chưa in sẽ hiện ở đây.' }
        }
      />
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
