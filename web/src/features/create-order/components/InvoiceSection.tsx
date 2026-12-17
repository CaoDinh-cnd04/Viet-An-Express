import { Fragment, useEffect, useState } from 'react';
import { get, useFieldArray, useFormContext, useWatch } from 'react-hook-form';
import { hubCurrency, isPerPackageInvoice } from '@/shared/config/domain';
import { useSession } from '@/features/auth';
import { useI18n } from '@/shared/i18n';
import { cx } from '@/shared/lib/cx';
import { Button, Card, Icon, Notice, SelectField, TextField } from '@/shared/ui';
import { CURRENCIES, DUTY_TERMS } from '../constants';
import { DUTY_TERMS_ENABLED, EXPORT_OTHER_MAX, EXPORT_TYPES, OTHER_EXPORT_TYPE, RULES, invoiceTotal, lineTotal, copyPreviousPackage, invoicePackageCount, packageGroups, syncPackageItems, emptyInvoiceItem, writeInvoiceItems, type CreateOrderValues } from '@/features/order-form';
import { useFieldBinder } from '../hooks/useFieldBinder';
import { canSkipInvoice } from '../lib/skip-invoice';
import { HsLookupDialog } from './HsLookupDialog';
import { InvoiceExcelImport } from './InvoiceExcelImport';
import type { HsCountry } from '../lib/hs-lookup';
import { InvoicePaste } from './InvoicePaste';
import { ResetButton } from './ResetButton';
import { SectionTitle } from './SectionTitle';
import { UnitCell } from './UnitCell';
import { decimalField, onCellArrows } from '../hooks/cellNavigation';
import styles from './form.module.css';

type ItemKey = keyof ReturnType<typeof emptyInvoiceItem>;

/** Ô nhiều dòng tự giãn theo nội dung (trình duyệt chưa hỗ trợ field-sizing thì chỉnh chiều cao khi gõ). */
const autoGrow = (e: React.FormEvent<HTMLTextAreaElement>) => {
  const el = e.currentTarget;
  el.style.height = 'auto';
  el.style.height = `${el.scrollHeight + 2}px`;
};

export function InvoiceSection() {
  const bind = useFieldBinder();
  const { t } = useI18n();
  const { control, register, formState, trigger, getValues, setValue } = useFormContext<CreateOrderValues>();
  const { fields, append, remove, replace } = useFieldArray({ control, name: 'invoice.items' });
  const [type, items = [], currency, shippingFee] = useWatch({ control, name: ['shipment.type', 'invoice.items', 'invoice.currency', 'invoice.shippingFee'] });
  const [hub, packages = [], pieces] = useWatch({ control, name: ['service.hub', 'packages', 'shipment.pieces'] });
  // Tuyến khai invoice riêng từng kiện (PER_PACKAGE_INVOICE_HUBS): số invoice = tổng số kiện dự kiến (chưa nhập thì theo bảng kiện).
  const perPackage = type !== 'DOC' && isPerPackageInvoice(hub);
  const count = invoicePackageCount(pieces, packages);
  useEffect(() => {
    const next = syncPackageItems(getValues('invoice.items') ?? [], perPackage, count, emptyInvoiceItem);
    if (next) replace(next);
  }, [perPackage, count, getValues, replace]);
  const rootError = get(formState.errors, 'invoice.items.root')?.message as string | undefined;
  // Ô "Dán dữ liệu Excel" (như hệ thống cũ): copy các ô trong Excel rồi dán → thêm dòng invoice.
  const [pasting, setPasting] = useState(false);
  const addPasted = (list: ReturnType<typeof emptyInvoiceItem>[], pkg: number) =>
    replace(writeInvoiceItems(getValues('invoice.items') ?? [], list, 'append', perPackage ? Math.min(pkg, count) : undefined));
  const exportType = useWatch({ control, name: 'invoice.exportType' });
  const otherExport = exportType === OTHER_EXPORT_TYPE;
  // Bỏ qua invoice — nhân viên Việt An khai hộ (12/11/2026): ẩn bảng mặt hàng, vẫn in & cấp bill được.
  // 20/11/2026 chỉ nhân viên Việt An thấy; từ 07/12/2026 khách Shop / cá nhân cũng thấy, chỉ khách FWD ẩn (`canSkipInvoice`)
  // — khách FWD mở lại đơn không có dòng invoice (tự tích) thì bỏ tích.
  const byVietAn = useWatch({ control, name: 'invoice.byVietAn' }) === true;
  const session = useSession();
  const user = session.data?.status === 'authenticated' ? session.data.user : null;
  const skipAllowed = canSkipInvoice(user);
  useEffect(() => {
    if (!user || skipAllowed || !byVietAn) return;
    setValue('invoice.byVietAn', false);
    if ((getValues('invoice.items') ?? []).length === 0) replace([emptyInvoiceItem()]);
  }, [user, skipAllowed, byVietAn, setValue, getValues, replace]);
  const exportTypes = [...EXPORT_TYPES, ...(exportType && !EXPORT_TYPES.some(o => o.value === exportType) ? [{ value: exportType, label: exportType }] : [])];
  // Chuyên tuyến Singapore / Úc / EU: tiền tệ khóa SGD / AUD / EUR (23/11/2026) — chỉ còn 1 lựa chọn, tự đổi khi chọn hub.
  // Không dùng disabled: react-hook-form bỏ giá trị ô bị khóa khi kiểm tra.
  const lockedCurrency = hubCurrency(hub);
  useEffect(() => {
    if (lockedCurrency && getValues('invoice.currency') !== lockedCurrency) setValue('invoice.currency', lockedCurrency, { shouldDirty: true, shouldValidate: true });
  }, [lockedCurrency, getValues, setValue]);
  const currencies = lockedCurrency ? [lockedCurrency] : CURRENCIES.some(c => c === currency) || !currency ? CURRENCIES : [...CURRENCIES, currency];
  const fmt = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 2 });
  // Tra mã HS từ ô Mã HS (02/12/2026): dòng đang tra; tên hàng của dòng làm chữ tra, nước đến US / UK / AU chọn sẵn
  const [hsRow, setHsRow] = useState<number | null>(null);
  const receiverCountry = (useWatch({ control, name: 'receiver.country' }) ?? '').trim().toLowerCase();
  const hsCountry: HsCountry | undefined = /^(united states|usa|us|hoa kỳ|mỹ)$/.test(receiverCountry) ? 'US'
    : /^(united kingdom|uk|great britain|anh)$/.test(receiverCountry) ? 'GB'
    : /^(australia|úc)$/.test(receiverCountry) ? 'AU'
    : receiverCountry ? 'ALL' : undefined; // nước khác: mã HS quốc tế (03/12/2026)
  const hsQuery = hsRow === null ? '' : (getValues(`invoice.items.${hsRow}.descEn`) || getValues(`invoice.items.${hsRow}.descVi`) || '').trim();
  const err = (i: number, key: ItemKey) => get(formState.errors, `invoice.items.${i}.${key}`)?.message as string | undefined;
  // numeric: chỉ nhận số; maxDecimals: số chữ số sau dấu chấm tối đa (đơn giá: 2).
  const cell = (i: number, key: ItemKey, props: Record<string, unknown> = {}, numeric = false, maxDecimals?: number) => (
    <input
      className={cx(styles.cell, err(i, key) && styles.cellInvalid)}
      title={err(i, key)}
      {...props}
      {...(numeric
        // Số lượng: báo lỗi ngay khi gõ (số nguyên với ĐVT có sẵn), không đợi rời ô.
        ? decimalField(register(`invoice.items.${i}.${key}`, key === 'qty' ? { onChange: () => void trigger(`invoice.items.${i}.qty`) } : undefined), false, maxDecimals)
        : register(`invoice.items.${i}.${key}`))}
    />
  );
  // Tên / nhà sản xuất: Enter để xuống dòng (vd "Nhà sản xuất" ↵ "Địa chỉ"); dòng dài tự xuống dòng.
  const area = (i: number, key: ItemKey, props: Record<string, unknown> = {}) => (
    <textarea
      rows={1}
      className={cx(styles.cell, styles.cellArea, err(i, key) && styles.cellInvalid)}
      title={err(i, key)}
      aria-invalid={err(i, key) ? true : undefined}
      onInput={autoGrow}
      {...props}
      {...register(`invoice.items.${i}.${key}`)}
    />
  );

  // 1 dòng mặt hàng: `no` = số thứ tự hiển thị (trong kiện khi khai riêng từng kiện); `removable` = còn dòng khác thì cho xóa.
  const row = (i: number, no: number, removable: boolean) => (
    <tr key={fields[i]?.id ?? i}>
      <td className={cx(styles.rowNo, styles.rowHead)} data-label={t('Mặt hàng')}>{no}</td>
      <td className={styles.spanAll} data-label={`${t('Mô tả hàng hóa')} *`}>
        <div className={styles.stack}>
          {area(i, 'descEn', { placeholder: t('Tên tiếng Anh'), 'aria-label': t('Tên EN mặt hàng {n}', { n: i + 1 }) })}
          {area(i, 'descVi', { placeholder: t('Tên tiếng Việt'), 'aria-label': t('Tên VN mặt hàng {n}', { n: i + 1 }) })}
          {area(i, 'manufacturer', { placeholder: t('Nhà sản xuất, địa chỉ'), 'aria-label': t('Nhà sản xuất mặt hàng {n}', { n: i + 1 }) })}
        </div>
      </td>
      <td data-label={t('Xuất xứ')}>{cell(i, 'origin', { 'aria-label': t('Xuất xứ mặt hàng {n}', { n: i + 1 }) })}</td>
      <td className={styles.span4} data-label={t('Mã HS')}>
        <div className={styles.hsCell}>
          {cell(i, 'hs', { placeholder: '6204.43', 'aria-label': t('Mã HS mặt hàng {n}', { n: i + 1 }) })}
          <button type="button" className={styles.hsSearch} onClick={() => setHsRow(i)} title={t('Tra mã HS theo tên hàng')} aria-label={t('Tra mã HS mặt hàng {n}', { n: i + 1 })}>
            <Icon name="search" size={14} />
          </button>
        </div>
      </td>
      <td className={styles.span4} data-label={`${t('SL')} * / ${t('ĐVT')}`}>
        <div className={styles.qtyUnit}>
          {cell(i, 'qty', { 'aria-label': t('Số lượng mặt hàng {n}', { n: i + 1 }) }, true)}
          <UnitCell index={i} error={err(i, 'unit')} />
        </div>
      </td>
      <td data-label={`${t('Đơn giá')} *`}>{cell(i, 'price', { 'aria-label': t('Đơn giá mặt hàng {n}', { n: i + 1 }) }, true, RULES.priceDecimals)}</td>
      <td className={styles.spanAll} data-label={t('Thành tiền')}><span className={styles.readBox}>{items[i] ? fmt.format(lineTotal(items[i])) : 0} <small>{currency}</small></span></td>
      <td className={styles.rowDel}>
        <Button size="sm" iconOnly variant="ghost" aria-label={t('Xóa mặt hàng {n}', { n: i + 1 })} disabled={!removable} onClick={() => remove(i)}>
          <Icon name="trash" size={15} />
        </Button>
      </td>
    </tr>
  );

  return (
    <Card accent className={styles.cleanCard} title={<SectionTitle icon="file" title="Invoice" />}
      actions={<ResetButton section="invoice" />}>
      {type === 'DOC' ? (
        <p className={styles.hint}>{t('Đơn chứng từ (DOC) không cần khai invoice. Chỉ khai shipping fee bên dưới nếu có.')}</p>
      ) : (
        <>
          {/* Xuất khẩu · (khác) · chịu thuế (rộng) · tiền tệ (hẹp) trên 1 hàng, nhãn phía trên. Ô chịu thuế bật / tắt: DUTY_TERMS_ENABLED. */}
          <div className={cx(styles.invoiceHead, DUTY_TERMS_ENABLED && styles.invoiceHeadDuty, otherExport && styles.invoiceHeadOther)}>
            <SelectField label="Hình thức xuất khẩu" required placeholder="Hình thức xuất khẩu" options={exportTypes} {...bind('invoice.exportType')} />
            {/* Chọn "khác": nhập nội dung riêng ngay cạnh (in lên invoice, lưu MaVanDon.Ly_Do_Xuat_Hang) */}
            {otherExport && (
              <TextField label="Hình thức xuất khẩu khác" required maxLength={EXPORT_OTHER_MAX} placeholder="Hình thức xuất khẩu khác"
                {...bind('invoice.exportOther')} />
            )}
            {DUTY_TERMS_ENABLED && (
              <SelectField label="Hình thức chịu thuế" required placeholder="Hình thức chịu thuế" options={DUTY_TERMS} {...bind('invoice.dutyTerms')} />
            )}
            <SelectField label="Tiền tệ" required placeholder="Tiền tệ" options={currencies} {...bind('invoice.currency')} />
          </div>
          {skipAllowed && (
            <label className={styles.skipInvoice}>
              <input type="checkbox" {...register('invoice.byVietAn', { onChange: () => void trigger('invoice') })} />
              {t('Bỏ qua invoice — nhân viên Việt An sẽ khai hộ')}
            </label>
          )}
          {byVietAn ? (
            <p className={styles.notice}>
              {t('Không cần khai mặt hàng: đơn vẫn tạo và in bill được, chưa kèm invoice. Nhân viên Việt An sẽ khai invoice giúp bạn.')}
            </p>
          ) : (<>
          {perPackage && (
            <p className={styles.notice}>
              {t('Tuyến này mỗi kiện 1 bill: {count} kiện = {count} bill, khai invoice riêng cho từng kiện.', { count })}
            </p>
          )}
          <div className={cx(styles.tableScroll, styles.tableClean, styles.spaced)}>
            <table className={cx(styles.table, styles.invoiceTable, styles.cardRows)} onKeyDown={onCellArrows}>
              <thead>
                <tr>
                  <th className={styles.colNo}>#</th>
                  <th className={styles.colDesc}>{t('Mô tả hàng hóa')} <span className={styles.required}>*</span></th>
                  <th className={styles.colNum}>{t('Xuất xứ')}</th>
                  <th className={styles.colHs}>{t('Mã HS')}</th>
                  <th className={styles.colQtyUnit}>{t('SL')} <span className={styles.required}>*</span> / {t('ĐVT')}</th>
                  <th className={styles.colNum}>{t('Đơn giá')} <span className={styles.required}>*</span></th>
                  <th className={cx(styles.colNum, styles.amountHeader)}>{t('Thành tiền')}</th>
                  <th className={styles.colDel}><span className="visually-hidden">{t('Xóa')}</span></th>
                </tr>
              </thead>
              <tbody>
                {perPackage
                  ? packageGroups(items, count).map(g => (
                    <Fragment key={`pkg-${g.pkg}`}>
                      <tr className={cx(styles.packageHead, g.extra && styles.packageHeadExtra)}>
                        <td colSpan={8}>
                          <div className={styles.packageHeadRow}>
                            <b>{g.extra ? t('Invoice kiện {n} (đã bớt)', { n: g.pkg }) : t('Invoice kiện {n}/{count}', { n: g.pkg, count })}</b>
                            <span className={styles.packageSubtotal}>
                              {fmt.format(g.indices.reduce((s, i) => s + (items[i] ? lineTotal(items[i]) : 0), 0))} {currency}
                            </span>
                            {!g.extra && g.pkg > 1 && (
                              <Button size="sm" variant="primary" onClick={() => replace(copyPreviousPackage(getValues('invoice.items') ?? [], g.pkg))}>
                                {t('Chép từ kiện trước')}
                              </Button>
                            )}
                          </div>
                        </td>
                      </tr>
                      {g.indices.map((i, n) => row(i, n + 1, g.extra || g.indices.length > 1))}
                      {!g.extra && (
                        <tr className={styles.packageFoot}>
                          <td colSpan={8}>
                            <Button size="sm" onClick={() => append({ ...emptyInvoiceItem(), package: String(g.pkg) })}>
                              {t('Thêm mặt hàng')}
                            </Button>
                          </td>
                        </tr>
                      )}
                    </Fragment>
                  ))
                  : fields.map((_, i) => row(i, i + 1, fields.length > 1))}
              </tbody>
            </table>
          </div>
          {rootError && (
            <div className={styles.spaced}>
              <Notice tone="danger" title={t('Invoice từng kiện chưa đủ')}>{t(rootError)}</Notice>
            </div>
          )}

          <div className={styles.tableFooter}>
            {!perPackage && (
              <Button size="sm" onClick={() => append(emptyInvoiceItem())}>
                {t('Thêm mặt hàng')}
              </Button>
            )}
            {!pasting && (
              <Button size="sm" onClick={() => setPasting(true)} title={t('Copy các ô trong Excel rồi dán vào để thêm nhiều mặt hàng')}>
                {t('Dán từ Excel')}
              </Button>
            )}
            {/* Nhập từ Excel · Tải mẫu Excel: chỉ hiện sau khi bấm "Dán từ Excel" (20/11/2026) */}
            {pasting && <InvoiceExcelImport onItems={list => addPasted(list, 1)} />}
          </div>
          {pasting && <InvoicePaste onItems={addPasted} packageCount={perPackage ? count : undefined} onClose={() => setPasting(false)} />}
          </>)}
        </>
      )}

      {/* Shipping fee và tổng giá trị invoice trên cùng 1 hàng */}
      {/* Shipping fee bên trái · tổng giá trị invoice in to bên phải, ngăn với bảng bằng đường kẻ */}
      <div className={cx(styles.spaced, styles.feeRow)}>
        <TextField label="Shipping fee (nếu khai)" type="number" min={0} step="any" suffix={currency} {...bind('invoice.shippingFee')} />
        {type !== 'DOC' && !byVietAn && (
          <div className={styles.invoiceTotal}>
            <span>{t('Tổng giá trị invoice · {n} mặt hàng', { n: items.length })}</span>
            <strong>{fmt.format(invoiceTotal(items, shippingFee))}<small>{currency}</small></strong>
          </div>
        )}
      </div>
      <HsLookupDialog
        open={hsRow !== null}
        onClose={() => setHsRow(null)}
        initialQuery={hsQuery}
        initialCountry={hsCountry}
        onPick={hs => { if (hsRow !== null) setValue(`invoice.items.${hsRow}.hs`, hs, { shouldDirty: true, shouldValidate: true }); }}
      />
    </Card>
  );
}
