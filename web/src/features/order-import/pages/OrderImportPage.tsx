import { useState } from 'react';
import { getErrorMessage } from '@/shared/api/http';
import { useI18n } from '@/shared/i18n';
import { DraftDetailSheet } from '@/features/drafts';
import { useServiceCatalog } from '@/features/order-form';
import { defaultHub, hubsFor } from '@/shared/config/domain';
import { Button, Card, DataTable, FileDrop, FormGrid, LinkButton, Modal, Notice, PageHeader, SelectField, StatusPill, type Column } from '@/shared/ui';
import { useCommitImport, useDraftImport, usePreviewImport } from '../api';
import { IMPORT_GUIDE, IMPORT_LIMITS, IMPORT_STEPS, IMPORT_TEMPLATE_URL } from '../constants';
import { formatMoney } from '@/shared/lib/format';
import { checkImportFile, formatKg, rowState, serviceHubError, sortRows } from '../lib/import-rows';
import type { ImportDefaults, ImportResult, ImportRow } from '../types';
import styles from './OrderImportPage.module.css';

const TEMPLATE_NAME = 'Mau_Excel_Tao_Don.xlsx';
/**
 * Dịch vụ / Hub chọn trên trang = mặc định cho cả file; dòng có ghi cột Service / HUB thì theo dòng đó (26/11/2026 — 23/11 đã bỏ khung này
 * mà file mẫu không có cột dịch vụ, bill import không có dịch vụ). Đơn không có dịch vụ / hub báo lỗi ở dòng đó.
 */
const NO_DEFAULTS: ImportDefaults = { service: '', hub: '', branch: '' };

export default function OrderImportPage() {
  const { t } = useI18n();
  const [file, setFile] = useState<File | null>(null);
  const [fileError, setFileError] = useState('');
  const [result, setResult] = useState<ImportResult | null>(null);
  // "Xem chi tiết" 1 dòng trước khi tạo đơn (23/11/2026).
  const [viewing, setViewing] = useState<ImportRow | null>(null);
  const [defaults, setDefaults] = useState<ImportDefaults>(NO_DEFAULTS);
  const catalog = useServiceCatalog();
  const hubError = serviceHubError(defaults);

  const preview = usePreviewImport();
  const commit = useCommitImport();
  const saveDraft = useDraftImport();
  // Đã lưu nháp (thay vì tạo đơn cấp bill) — báo khác và trỏ tới "Đơn nháp & chưa in".
  const [drafted, setDrafted] = useState(false);
  const created = (result?.created ?? 0) > 0;

  const check = (f: File, d: ImportDefaults = defaults) => {
    commit.reset();
    saveDraft.reset();
    setDrafted(false);
    setResult(null);
    preview.mutate({ file: f, defaults: d }, { onSuccess: res => setResult(res.data) });
  };

  // Đổi dịch vụ / hub sau khi đã tải file → kiểm tra lại file theo lựa chọn mới.
  const changeDefaults = (next: ImportDefaults) => {
    setDefaults(next);
    if (file && !fileError && !serviceHubError(next)) check(file, next);
  };

  const onFile = (f: File) => {
    setFile(f);
    setResult(null);
    preview.reset();
    commit.reset();
    const error = checkImportFile(f);
    setFileError(error ?? '');
    if (!error) check(f);
  };

  const create = () => {
    if (!file) return;
    commit.mutate({ file, defaults }, { onSuccess: res => setResult(res.data) });
  };

  const saveAsDraft = () => {
    if (!file) return;
    saveDraft.mutate({ file, defaults }, { onSuccess: res => { setDrafted(true); setResult(res.data); } });
  };
  const busy = commit.isPending || saveDraft.isPending || !!hubError;

  const columns: ReadonlyArray<Column<ImportRow>> = [
    { key: 'line', header: 'Dòng', width: 56, align: 'center', render: r => r.line },
    { key: 'ref', header: 'Ref_No', render: r => r.ref || <span className={styles.muted}>—</span> },
    { key: 'type', header: 'Loại', className: styles.nowrap, render: r => t(r.type === 'DOC' ? 'Chứng từ' : 'Hàng hoá') },
    {
      key: 'cnee',
      header: 'Người nhận',
      render: r => (
        <div className={styles.cnee}>
          <strong>{r.consignee || '—'}</strong>
          <span className={styles.muted}>{[r.city, r.countryCode].filter(Boolean).join(', ')}</span>
        </div>
      )
    },
    { key: 'pcs', header: 'Kiện', width: 56, align: 'right', render: r => r.pieces },
    { key: 'gw', header: 'Cân thực', align: 'right', className: styles.nowrap, render: r => formatKg(r.weightKg) },
    { key: 'cw', header: 'Cân tính cước', align: 'right', className: styles.nowrap, render: r => <strong>{formatKg(r.chargeableKg)}</strong> },
    { key: 'value', header: 'Giá trị', align: 'right', className: styles.nowrap, render: r => (r.value > 0 ? formatMoney(r.value, r.currency) : '—') },
    { key: 'products', header: 'Mặt hàng', width: 72, align: 'right', render: r => r.products || '—' },
    { key: 'result', header: 'Kết quả', width: '30%', render: r => <RowResult row={r} /> },
    {
      key: 'view',
      header: '',
      width: 64,
      render: r => (r.payload ? <Button size="sm" variant="ghost" onClick={() => setViewing(r)}>{t('Xem')}</Button> : null)
    }
  ];

  return (
    <>
      <PageHeader
        title="Tạo đơn từ Excel"
        description="Tạo nhiều đơn cùng lúc từ file Excel mẫu: tải file lên → kiểm tra → tạo đơn."
        actions={
          <LinkButton to={IMPORT_TEMPLATE_URL} reloadDocument download={TEMPLATE_NAME} size="sm">
            {t('Tải file mẫu')}
          </LinkButton>
        }
      />
      <div className="page-stack">
        <Card title="1. Dịch vụ / Hub">
          <FormGrid columns={3}>
            <SelectField
              label="Dịch vụ"
              placeholder="Chọn dịch vụ"
              options={Object.keys(catalog)}
              value={defaults.service}
              onChange={e => changeDefaults({ ...defaults, service: e.target.value, hub: defaultHub(e.target.value, undefined, catalog) })}
            />
            <SelectField
              label="Hub"
              placeholder="Chọn hub"
              required={!!defaults.service}
              disabled={!defaults.service}
              options={hubsFor(defaults.service, undefined, catalog)}
              value={defaults.hub}
              error={hubError ?? undefined}
              onChange={e => changeDefaults({ ...defaults, hub: e.target.value })}
            />
          </FormGrid>
          <p className={styles.hint}>
            {t('Áp cho mọi đơn trong file. Đơn đi dịch vụ khác thì ghi cột Service / HUB ở dòng đó trong file (đúng tên như ô chọn). Đơn không có dịch vụ / hub sẽ báo lỗi.')}
          </p>
        </Card>

        <Card title="2. Tải file lên">
          <FileDrop
            accept=".xlsx,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
            onFile={onFile}
            disabled={preview.isPending || busy}
            title={file?.name ?? 'Kéo & thả file Excel hoặc bấm để chọn'}
            hint={t('File .xlsx theo mẫu · tối đa {rows} đơn / lần, {mb} MB', { rows: IMPORT_LIMITS.maxRows, mb: IMPORT_LIMITS.maxMb })}
          />
          <p className={styles.hint}>
            {t('Chưa có file?')} <a href={IMPORT_TEMPLATE_URL} download={TEMPLATE_NAME}>{t('Tải xuống file mẫu import')}</a>{' '}
            {t('— điền từ dòng 3 của sheet DATA, giữ nguyên dòng tiêu đề.')}
          </p>
          {fileError && <Notice tone="danger">{t(fileError)}</Notice>}
          {preview.isPending && <Notice tone="info">{t('Đang kiểm tra file…')}</Notice>}
          {preview.isError && <Notice tone="danger">{getErrorMessage(preview.error)}</Notice>}
        </Card>

        {result && (
          <Card
            flush
            title="3. Kiểm tra & tạo đơn"
            subtitle={
              result.invalid
                ? t('· {total} dòng: {valid} hợp lệ, {invalid} lỗi', { total: result.total, valid: result.valid, invalid: result.invalid })
                : t('· {total} dòng: {valid} hợp lệ', { total: result.total, valid: result.valid })
            }
            actions={
              <div className={styles.actions}>
                {!created && file && (
                  <Button size="sm" onClick={() => check(file)} disabled={preview.isPending || busy}>
                    {t('Kiểm tra lại')}
                  </Button>
                )}
                {!created && (
                  <Button size="sm" className={styles.draftButton} disabled={!result.valid || busy} onClick={saveAsDraft}>
                    {t(saveDraft.isPending ? 'Đang lưu…' : 'Lưu nháp')}
                  </Button>
                )}
                <Button variant="primary" size="sm" disabled={!result.valid || busy || created} onClick={create}>
                  {commit.isPending
                    ? t('Đang tạo đơn…')
                    : created
                      ? t(drafted ? 'Đã lưu {n} đơn nháp' : 'Đã tạo {n} đơn', { n: result.created })
                      : t('Tạo {n} đơn', { n: result.valid })}
                </Button>
              </div>
            }
          >
            <div className={styles.pad}>
              {created && drafted ? (
                <Notice tone="success" title={t('Đã lưu {n} đơn nháp', { n: result.created })}>
                  {t('Đơn chưa in, chưa cấp số vận đơn — xem, sửa rồi "In & cấp bill" ở "Đơn nháp & chưa in".')}{' '}
                  <LinkButton to="/drafts" size="sm" variant="ghost">{t('Xem đơn nháp')}</LinkButton>
                </Notice>
              ) : created ? (
                <Notice tone="success" title={t('Đã tạo {n} đơn và cấp số vận đơn', { n: result.created })}>
                  {t('Đơn nằm trong "Đơn hàng của tôi" — in bill, invoice ngay tại đó.')}{' '}
                  <LinkButton to="/orders" size="sm" variant="ghost">{t('Xem đơn hàng')}</LinkButton>
                </Notice>
              ) : result.invalid > 0 ? (
                <Notice tone="warning">
                  {result.valid ? t('Chỉ {n} dòng hợp lệ được tạo đơn; dòng lỗi bị bỏ qua.', { n: result.valid }) : t('Chưa có dòng nào hợp lệ.')}{' '}
                  {t('Sửa lỗi trong file rồi tải lên lại.')}
                </Notice>
              ) : (
                <Notice tone="success">{t('Tất cả dòng hợp lệ. Kiểm tra cảnh báo (nếu có) rồi bấm "Tạo {n} đơn".', { n: result.valid })}</Notice>
              )}
              {commit.isError && <Notice tone="danger">{getErrorMessage(commit.error)}</Notice>}
              {saveDraft.isError && <Notice tone="danger">{getErrorMessage(saveDraft.error)}</Notice>}
            </div>
            <DataTable caption="Kết quả kiểm tra từng dòng" columns={columns} rows={sortRows(result.rows)} rowKey={r => String(r.line)} minWidth={1140} />
            {viewing?.payload && (
              <Modal open size="lg" title={t('Dòng {line} — {name}', { line: viewing.line, name: viewing.consignee || t('chưa có người nhận') })} onClose={() => setViewing(null)}>
                <DraftDetailSheet payload={viewing.payload} />
              </Modal>
            )}
          </Card>
        )}

        <Card>
          <details className={styles.guide}>
            <summary>{t('Hướng dẫn điền file mẫu')}</summary>
            <p>
              {t('Công cụ giúp tạo nhiều đơn cùng lúc: điền file mẫu, tải lên, hệ thống kiểm tra từng dòng rồi tạo đơn cho các dòng hợp lệ.')}{' '}
              {t('Mỗi đơn là 1 dòng trong sheet DATA, dữ liệu bắt đầu từ dòng 3 (dòng 2 là chú thích).')}
            </p>
            {IMPORT_GUIDE.map(section => (
              <section key={section.title}>
                <h3>{t(section.title)}</h3>
                <table className={styles.guideTable}>
                  <thead>
                    <tr><th>{t('Cột')}</th><th>{t('Mô tả')}</th></tr>
                  </thead>
                  <tbody>
                    {section.columns.map(c => (
                      <tr key={c.name}>
                        <td><code>{c.name}</code></td>
                        <td>{t(c.description)}{c.required && <strong className={styles.required}> — {t('bắt buộc')}</strong>}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
                {section.note && <p className={styles.note}>{t(section.note)}</p>}
              </section>
            ))}
            <h3>{t('Quy trình thực hiện')}</h3>
            <ol>
              {IMPORT_STEPS.map(step => <li key={step}>{t(step)}</li>)}
            </ol>
          </details>
        </Card>
      </div>
    </>
  );
}

function RowResult({ row }: { row: ImportRow }) {
  const { t } = useI18n();
  const state = rowState(row);
  return (
    <div className={styles.result}>
      {state === 'created' && <StatusPill tone="success">Bill {row.bill}</StatusPill>}
      {state === 'ok' && <StatusPill tone="brand">{'Hợp lệ'}</StatusPill>}
      {row.errors.length > 0 && (
        <ul className={styles.errors}>
          {row.errors.map(e => <li key={e}>{t(e)}</li>)}
        </ul>
      )}
      {row.warnings.length > 0 && (
        <ul className={styles.warnings}>
          {row.warnings.map(w => <li key={w}>{t(w)}</li>)}
        </ul>
      )}
    </div>
  );
}
