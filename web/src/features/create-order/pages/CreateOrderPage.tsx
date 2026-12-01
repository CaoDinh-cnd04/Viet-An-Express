import { useEffect, useState } from 'react';
import { FormProvider, useWatch } from 'react-hook-form';
import { useLocation, useNavigate } from 'react-router-dom';
import { getErrorMessage } from '@/shared/api/http';
import { useI18n } from '@/shared/i18n';
import { cx } from '@/shared/lib/cx';
import { Button, Card, Notice, PageHeader } from '@/shared/ui';
import { useSession } from '@/features/auth';
import { DraftsTable } from '@/features/drafts';
import { TermsDialog } from '@/features/terms';
import { AddonsSection } from '../components/AddonsSection';
import { HelpLinksMenu } from '../components/HelpLinksMenu';
import { InvoiceSection } from '../components/InvoiceSection';
import { PackagesTable } from '../components/PackagesTable';
import { QuickLookup } from '../components/QuickLookup';
import { ReceiverSection } from '../components/ReceiverSection';
import { ServiceSection } from '../components/ServiceSection';
import { ShipmentSection } from '../components/ShipmentSection';
import { ResetButton } from '../components/ResetButton';
import { SectionTitle } from '../components/SectionTitle';
import { ShipperSection } from '../components/ShipperSection';
import formStyles from '../components/form.module.css';
import { StepIndicator } from '../components/StepIndicator';
import { SurchargeConfirmDialog } from '../components/SurchargeConfirmDialog';
import { useCreateOrderForm } from '../hooks/useCreateOrderForm';
import { autosaveKey, clearAllAutosave, readAutosave, useOrderPrefill } from '../hooks/useOrderPrefill';
import { useOrderSubmit } from '../hooks/useOrderSubmit';
import { useSectionNav } from '../hooks/useSectionNav';
import { useSectionReset } from '../hooks/useSectionReset';
import { useShipmentSync } from '../hooks/useShipmentSync';
import { secId } from '../lib/order-sections';
import styles from './CreateOrderPage.module.css';

/**
 * Trang tạo đơn: mọi khối trên 1 trang, kèm bảng đơn nháp bên dưới (11/11/2026 bỏ chế độ "Từng bước").
 * Tạo đơn = lưu vào "Đơn nháp & chưa in" (status 'ready'); bấm In ở đó mới cấp mã bill (useOrderSubmit).
 * Dữ liệu tự lưu trên máy (localStorage) nên F5 / đăng xuất / tắt trình duyệt / rời trang rồi quay lại không mất.
 */
export default function CreateOrderPage() {
  const { search, pathname, state } = useLocation();
  const navigate = useNavigate();
  const { t } = useI18n();
  const session = useSession();
  const storageKey = autosaveKey(session.data?.status === 'authenticated' ? session.data.user : null);
  // Vừa bấm "Tạo khách mới" (state freshStart): form trống, bỏ đơn làm dở của dòng khách mới dùng lại.
  const freshStart = (state as { freshStart?: boolean } | null)?.freshStart === true;
  const [initial] = useState(() => {
    if (freshStart) clearAllAutosave(storageKey);
    return search ? undefined : readAutosave(storageKey);
  });
  // Bỏ dấu freshStart khỏi lịch sử — tải lại trang sau đó vẫn giữ bản đang điền.
  useEffect(() => {
    if (freshStart) navigate(`${pathname}${search}`, { replace: true, state: null });
  }, [freshStart, navigate, pathname, search]);
  const form = useCreateOrderForm(initial);
  const { draftId, finishAutosave, copyLoading, copyError, retryCopy } = useOrderPrefill(form, storageKey);
  const { onShipmentInput, onPackagesInput, onTypeChange, docConverted } = useShipmentSync(form);
  const nav = useSectionNav(form);
  // Chưa chọn nước đến → ẩn khung Hàng & dịch vụ (chỉ hiện câu nhắc), kiện hàng, dịch vụ thêm, invoice (23/11/2026).
  const noCountry = !useWatch({ control: form.control, name: 'receiver.country' })?.trim();
  const order = useOrderSubmit({ form, draftId, finishAutosave });
  const { isPack, steps } = nav;

  if (copyLoading || copyError) return <>
    <PageHeader title="Copy đơn" description="Điền sẵn toàn bộ thông tin đơn gốc để tạo đơn mới." />
    {copyError ? <Notice tone="danger">{getErrorMessage(copyError, 'Không tải được đơn gốc để copy')} <Button onClick={retryCopy}>{t('Thử lại')}</Button></Notice>
      : <p role="status">{t('Đang tải toàn bộ thông tin đơn gốc…')}</p>}
  </>;

  return (
    <FormProvider {...form}>
      <PageHeader
        title={draftId ? 'Sửa đơn nháp' : 'Tạo đơn hàng'}
        description="Điền tất cả trên 1 trang · tự lưu trên máy này"
        actions={
          <>
            {/* data-tour: mốc cho hướng dẫn từng nút của trang (features/onboarding) */}
            <span data-tour="create-help-links"><HelpLinksMenu /></span>
          </>
        }
      />

      <div className={styles.layout}>
        {/* Thanh các phần ngang trên cùng (trải 2 cột): bấm để cuộn tới phần đó */}
        <div className={styles.steps} data-tour="create-nav">
          <StepIndicator
            steps={steps}
            sections={nav.sections}
            current={nav.highlighted}
            activeSection={nav.activeSection}
            showDone={false}
            completed={nav.completed}
            onSelectStep={nav.selectStep}
            onSelectSection={(_, id) => nav.selectSection(id)}
          />
        </div>
        {/* Cột trái ghim theo khi cuộn: khung Hỗ trợ khách hàng */}
        <aside className={styles.nav}>
          <div data-tour="create-lookup"><QuickLookup /></div>
        </aside>

        <form className={styles.form} onSubmit={e => void order.submit(e)} noValidate>
          {/* Phần đầu chia 2 cột: trái người gửi → hàng & dịch vụ, phải người nhận; mỗi phần có id để thanh các phần nhảy tới */}
          <div className={styles.parties}>
              <div className={styles.column}>
                <div id={secId('shipper')} className={styles.section} data-tour="create-shipper"><ShipperSection /></div>
                <div className={cx(styles.section, styles.goods)}>
                  <Card accent className={formStyles.cleanCard} title={<SectionTitle icon="truck" title="Hàng & dịch vụ" />} actions={<ResetButton section="service" />}>
                    {noCountry ? (
                      <p className={formStyles.hint}>{t('Chọn nước đến ở khung Thông tin người nhận để hiện hàng & dịch vụ')}</p>
                    ) : <>
                      <div id={secId('service')} className={styles.section} data-tour="create-service"><ServiceSection /></div>
                      <div id={secId('shipment')} className={styles.section} data-tour="create-shipment">
                        <ShipmentSection onShipmentInput={onShipmentInput} onTypeChange={onTypeChange} docConverted={docConverted} />
                      </div>
                    </>}
                  </Card>
                </div>
              </div>
              <div id={secId('receiver')} className={cx(styles.section, styles.fillColumn)} data-tour="create-receiver"><ReceiverSection /></div>
            </div>

          {/* Hàng hóa: dịch vụ thêm là 1 dòng cuối khung kiện hàng; chứng từ (không có bảng kiện): khung riêng */}
          {/* Chưa chọn nước đến: ẩn luôn kiện hàng / dịch vụ thêm / invoice (23/11/2026) */}
          {noCountry ? null : isPack ? (
            <div id={secId('packages')} className={styles.section} data-tour="create-packages">
              <PackagesTable onPackagesInput={onPackagesInput}>
                <div id={secId('addons')} className={styles.section} data-tour="create-addons"><AddonsSection embedded /></div>
              </PackagesTable>
            </div>
          ) : (
            <div id={secId('addons')} className={styles.section} data-tour="create-addons"><AddonsSection /></div>
          )}

          {isPack && !noCountry && <div id={secId('invoice')} className={styles.section} data-tour="create-invoice"><InvoiceSection /></div>}

          <footer className={styles.footer} data-tour="create-actions">
            <ResetAllButton disabled={order.busy} />
            <span className={styles.spacer} />
            {/* Lưu nháp cạnh nút Tạo đơn & in bill (23/11/2026) */}
            <Button className={styles.draftButton} onClick={order.saveAsDraft} disabled={order.busy}>{t('Lưu nháp')}</Button>
            <Button variant="primary" type="submit" disabled={order.busy || order.printing}>
              {t(order.checkingQuote ? 'Đang kiểm tra phụ phí…' : order.saving ? 'Đang lưu…' : order.printing ? 'Đang in…' : 'Tạo đơn & in bill')}
            </Button>
          </footer>
        </form>
      </div>

      <div data-tour="create-drafts">
        {/* Tiêu đề cùng hàng với nút "In & cấp bill" các đơn đã tick (23/11/2026) */}
        <Card flush className={styles.drafts}>
          <DraftsTable limit={10} title={<span className={styles.draftsTitle}>{t('Đơn nháp & chưa in')} <small>{t('· bấm In để cấp mã bill')}</small></span>} />
        </Card>
      </div>

      <SurchargeConfirmDialog
        open={!!order.confirm}
        quote={order.confirm?.quote ?? null}
        warnings={order.confirm?.warnings ?? []}
        busy={order.saving}
        onCancel={order.cancelConfirm}
        onConfirm={order.acceptConfirm}
      />

      {/* Tạo đơn & in bill: đồng ý → lưu + cấp bill + in; Hủy / đóng → quay lại form, không lưu (11/11/2026). */}
      <TermsDialog open={order.termsOpen} onClose={order.declineTerms} onAccept={order.acceptTerms} />
    </FormProvider>
  );
}

/** "Làm mới tất cả" ở chân form: xóa hết để nhập lại (người gửi điền lại từ hồ sơ) — nằm trong FormProvider. */
function ResetAllButton({ disabled }: { disabled: boolean }) {
  const { t } = useI18n();
  const { resetAll } = useSectionReset();
  return <Button onClick={resetAll} disabled={disabled} title={t('Xóa toàn bộ thông tin đã nhập để nhập lại')}>{t('Làm mới tất cả')}</Button>;
}
