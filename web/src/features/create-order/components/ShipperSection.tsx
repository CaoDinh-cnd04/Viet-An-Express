import { useEffect, useState } from 'react';
import { useFormContext, useFormState, useWatch } from 'react-hook-form';
import { AssignManagerButton, isVietAnAgent, useActableCustomers, useDuplicateCustomer, useSession, type ActableCustomer } from '@/features/auth';
import { useSearchParams } from 'react-router-dom';
import { BRANCHES } from '@/shared/config/domain';
import { useI18n } from '@/shared/i18n';
import { sanitizePhone } from '@/shared/lib/phone';
import { useDebouncedCallback } from '@/shared/lib/useDebouncedCallback';
import { cx } from '@/shared/lib/cx';
import { Button, Card, FormGrid, Icon, SelectField, TextField } from '@/shared/ui';
import { useRecentSenders } from '../api';
import { BRANCH_ENABLED, RULES, sanitizeShipperTaxId } from '@/features/order-form';
import { useCombobox } from '../hooks/useCombobox';
import { useFieldBinder } from '../hooks/useFieldBinder';
import { duplicatePhoneQuery, existingCustomerMatches, existingCustomerQuery, existingCustomerSubtitle } from '../lib/existing-customers';
import { ExistingCustomerDialog } from './ExistingCustomerDialog';
import { recentSenderQuery,recentSenderSubtitle, senderFields, type RecentSender } from '../lib/recent-senders';
import { leftoverFields, shipperFromProfile } from '../lib/shipper-profile';
import { PRIVACY_PATH } from '@/features/terms';
import { ResetButton } from './ResetButton';
import { SectionTitle } from './SectionTitle';
import { SuggestionList } from './SuggestionList';
import type { CreateOrderValues } from '@/features/order-form';
import styles from './form.module.css';

export function ShipperSection() {
  const bind = useFieldBinder();
  const { t } = useI18n();
  const { setValue, getValues, control } = useFormContext<CreateOrderValues>();
  const shipper = useWatch({ control, name: 'shipper' });
  const address = shipper?.address ?? '';
  // Thu gọn / mở rộng: mặc định thu gọn khi đã đủ thông tin bắt buộc (thường là điền sẵn từ hồ sơ khách) — trừ nhân viên Việt An (xem `expanded`).
  const [open, setOpen] = useState<boolean | null>(null);
  const complete = (['company', 'contact', 'tel', 'address', 'country', ...(BRANCH_ENABLED ? ['branch'] as const : [])] as const).every(k => (shipper?.[k] ?? '').trim());
  // Bấm Tạo đơn mà người gửi còn lỗi → tự mở ra để khách sửa.
  const { errors, submitCount } = useFormState({ control, name: 'shipper' });
  const hasErrors = !!errors.shipper;
  useEffect(() => {
    if (hasErrors) setOpen(true);
  }, [hasErrors, submitCount]);
  // Ô điện thoại: bỏ chữ cái / ký tự lạ ngay khi gõ hoặc dán.
  const keepPhone = (name: 'shipper.tel', value: string) => {
    const clean = sanitizePhone(value);
    if (clean !== value) setValue(name, clean, { shouldDirty: true });
  };

  // Điền sẵn từ hồ sơ khách. Tài khoản chính: tên công ty chỉ đọc (theo hồ sơ); tài khoản con (nhân viên) sửa được — gửi hộ người khác.
  // Khách mới (nhân viên Việt An bấm "Tạo khách mới"): hồ sơ trống, mọi ô sửa được — lưu đơn thì backend ghi người gửi vào hồ sơ khách.
  // Địa chỉ lấy hàng mọi tài khoản sửa được (05/11/2026) — lấy hàng ở địa chỉ khác hồ sơ; chỉ lưu vào đơn, hồ sơ khách không đổi.
  const session = useSession();
  const profile = session.data?.status === 'authenticated' ? session.data.user : null;
  const [params] = useSearchParams();
  const newCustomer = profile?.newCustomer === true;
  const lockCompany = profile?.accountType !== 'staff' && !params.has('from') && !newCustomer;
  // Nhân viên Việt An (02/12/2026): không tự thu gọn — gõ đủ ô bắt buộc thì khung vẫn mở, chỉ đóng khi bấm nút thu gọn.
  const expanded = open ?? (!complete || isVietAnAgent(profile));

  // Tài khoản con: gõ tên công ty / người gửi → gợi ý người gửi đã dùng ở đơn trước; chọn → điền lại cả người gửi.
  const [senderQuery, setSenderQuery] = useState<string | null>(null);
  const scheduleSender = useDebouncedCallback((value: string | null) => setSenderQuery(value), 250);
  const recentSenders = useRecentSenders(lockCompany || newCustomer ? null : senderQuery);
  const senderBox = useCombobox(!lockCompany && senderQuery ? recentSenders.data ?? [] : [], (s: RecentSender) => {
    scheduleSender.cancel();
    setSenderQuery(null);
    for (const [key, value] of senderFields(s, RULES.shipperAddressMax))
      setValue(`shipper.${key}`, value, { shouldDirty: true, shouldValidate: true });
  });
  // Khách mới (mọi nhân viên Việt An — quản trị, CS, sale; sale chỉ thấy khách mình phụ trách): gõ tên người gửi → dò khách đã có (đã có tài khoản / đã book); chọn → hỏi tiếp tục khách đó hay tạo khách mới.
  const matchExisting = newCustomer;
  const [customerQuery, setCustomerQuery] = useState<string | null>(null);
  const scheduleCustomer = useDebouncedCallback((value: string | null) => setCustomerQuery(value), 300);
  // Tìm trên mọi khách (20/11/2026) để tránh tạo trùng; khách sale khác phụ trách chỉ xem, không làm thay được.
  const existing = useActableCustomers(customerQuery ?? '', matchExisting && customerQuery !== null, true);
  const [picked, setPicked] = useState<ActableCustomer | null>(null);
  const customerBox = useCombobox(
    matchExisting && customerQuery ? existingCustomerMatches(existing.data ?? [], profile?.customerId) : [],
    (c: ActableCustomer) => {
      scheduleCustomer.cancel();
      setCustomerQuery(null);
      setPicked(c);
    }
  );
  const companyBox = matchExisting ? customerBox : senderBox;
  // Trùng khách chỉ xét số điện thoại (20/11/2026 — tên chỉ để gợi ý, khách cá nhân hay để tên thường): nhập đủ SĐT thì đối chiếu
  // mọi khách; trùng → báo dưới ô Điện thoại, không tạo khách mới được (backend cũng chặn lưu nháp / in bill).
  const [phoneQuery, setPhoneQuery] = useState<string | null>(null);
  const schedulePhone = useDebouncedCallback((value: string | null) => setPhoneQuery(value), 500);
  const phoneDuplicate = useDuplicateCustomer(phoneQuery, matchExisting).data ?? null;
  const duplicate = matchExisting && phoneQuery !== null ? phoneDuplicate : null;
  // Theo giá trị ô (cả khi mở lại nháp / điền sẵn), không chỉ lúc gõ.
  const tel = shipper?.tel;
  useEffect(() => {
    if (matchExisting) schedulePhone(duplicatePhoneQuery(tel));
  }, [matchExisting, tel, schedulePhone]);
  // MST / CCCD hồ sơ khách cũ tạm để nguyên, không báo sai định dạng (16/12/2026, schema `profileTaxId`).
  const profileTaxId = profile?.taxCode ?? '';
  useEffect(() => setValue('shipper.profileTaxId', profileTaxId), [profileTaxId, setValue]);
  useEffect(() => {
    if (!profile) return;
    // Khách mới: đang nhập người gửi dở thì không điền thêm từ hồ sơ (có thể là người khác).
    if (profile.newCustomer && (getValues('shipper.company') || getValues('shipper.tel'))) return;
    const fill = shipperFromProfile(getValues('shipper'), profile);
    for (const [key, value] of Object.entries(fill) as Array<[keyof typeof fill, string]>) setValue(`shipper.${key}`, value);
  }, [profile, getValues, setValue]);

  return (
    <Card accent
      className={cx(styles.shipperCard, styles.cleanCard)}
      title={<SectionTitle icon="user" title="Người gửi" sub="Shipper" />}
      actions={
        <>
          {/* Chi nhánh cùng hàng tiêu đề (nhãn bên trái ô) + mũi tên thu gọn / mở các ô người gửi */}
          {/* Ẩn tạm (BRANCH_ENABLED, 23/11/2026) */}
          {BRANCH_ENABLED && <SelectField className={styles.shipperBranch} label="Chi nhánh" required options={BRANCHES} placeholder="Chi nhánh" {...bind('shipper.branch')} />}
          <ResetButton section="shipper" />
          <Button size="sm" variant="ghost" className={styles.shipperToggle} aria-expanded={expanded} aria-controls="shipper-fields" aria-label={t(expanded ? 'Thu gọn' : 'Mở rộng')} title={t(expanded ? 'Thu gọn' : 'Mở rộng')} onClick={() => setOpen(!expanded)}>
            <Icon name="chevronDown" size={14} className={cx(styles.chevron, expanded && styles.chevronOpen)} />
          </Button>
        </>
      }
    >
      {!expanded && (
        <button type="button" className={styles.collapsedSummary} onClick={() => setOpen(true)} title={t('Bấm để sửa thông tin người gửi')}>
          <span className={styles.summaryMain}>
            <strong>{shipper?.company}</strong>
            {shipper?.originalShipper?.trim() && <span> · {t('Shipper gốc')}: {shipper.originalShipper}</span>}
          </span>
          <span className={styles.summarySub}>
            {[shipper?.contact, shipper?.tel, shipper?.email].filter(v => v?.trim()).join(' · ')}
          </span>
          <span className={styles.summarySub}>{shipper?.address}</span>
          <span className={styles.summaryEdit}>{t('Chỉnh sửa')}</span>
        </button>
      )}
      {/* Ô nhập luôn giữ trong form (chỉ ẩn) để giá trị và kiểm tra lỗi không bị mất khi thu gọn. */}
      {/* 2 ô 1 hàng: tên · shipper gốc / liên hệ · điện thoại / địa chỉ lấy hàng (cả hàng) / MST · email (quốc gia gửi ẩn khi là Vietnam). */}
      <div id="shipper-fields" hidden={!expanded}>
      {/* Khách mới: 1 dòng ghi chú ngắn + nút gán nhân viên phụ trách (chỉ quản trị / CS thấy) cùng hàng (26/11/2026 — trước câu dài 2 dòng, nút nằm cạnh Quốc gia gửi) */}
      {newCustomer && (
        <div className={styles.newCustomerHint}>
          <AssignManagerButton senderPhone={shipper?.tel} />
        </div>
      )}
      <FormGrid>
        <div className={styles.suggestCell}>
          <TextField
            label="Tên công ty / người gửi"
            required
            readOnly={lockCompany}
            {...(lockCompany ? {} : companyBox.inputProps)}
            {...bind('shipper.company', lockCompany ? undefined : {
              onChange: () => {
                if (matchExisting) scheduleCustomer(existingCustomerQuery(getValues('shipper.company')));
                else scheduleSender(recentSenderQuery(getValues('shipper.company')));
                companyBox.onType();
              },
              onBlur: companyBox.close
            })}
          />
          {customerBox.visible.length > 0 && (
            <SuggestionList
              id={customerBox.listId}
              label="Khách đã có trong hệ thống"
              items={customerBox.visible.map(c => ({ key: String(c.id), title: c.companyName, subtitle: existingCustomerSubtitle(c, name => t('Phụ trách: {name}', { name })) }))}
              active={customerBox.active}
              onPick={customerBox.pick}
              footer={t('Khách đã có tài khoản / đã book — chọn để tiếp tục với khách đó')}
            />
          )}
          {senderBox.visible.length > 0 && (
            <SuggestionList
              id={senderBox.listId}
              label="Người gửi đã dùng"
              items={senderBox.visible.map((s, i) => ({ key: `${i}-${s.company}`, title: s.company, subtitle: recentSenderSubtitle(s) }))}
              active={senderBox.active}
              onPick={senderBox.pick}
            />
          )}
        </div>
        <TextField
          label="Shipper gốc (nếu gửi hộ)"
          placeholder="Shipper gốc"
          maxLength={RULES.originalShipperMax}
          {...bind('shipper.originalShipper')}
        />
        <TextField label="Người liên hệ" required placeholder="Người liên hệ" {...bind('shipper.contact')} />
        <div>
          <TextField label="Điện thoại" required type="tel" {...bind('shipper.tel', {
              onChange: e => keepPhone('shipper.tel', e.target.value),
              onBlur: () => {
                if (newCustomer && profile) for (const k of leftoverFields(getValues('shipper'), profile)) setValue(`shipper.${k}`, '', { shouldDirty: true });
              }
            })} />
          {duplicate && (
            <p className={styles.sameNameError} role="alert">
              {t('Số điện thoại này đã có ở khách {name} — không tạo khách mới trùng.', { name: duplicate.code ? `${duplicate.companyName} (${duplicate.code})` : duplicate.companyName })}{' '}
              {/* Khách sale khác phụ trách: nhờ sale đó hoặc CS tạo đơn (20/11/2026). */}
              {duplicate.outOfScope && <>{t('Nhờ {manager} (phụ trách) hoặc CS tạo đơn cho khách này.', { manager: duplicate.managerName?.trim() || t('sale phụ trách') })}{' '}</>}
              <button type="button" onClick={() => setPicked(duplicate)}>{t(duplicate.outOfScope ? 'Xem khách này' : 'Tiếp tục khách này')}</button>
            </p>
          )}
        </div>
        <TextField
          label="Địa chỉ lấy hàng"
          required
          placeholder="Địa chỉ lấy hàng"
          wide
          maxLength={RULES.shipperAddressMax}
          // Bộ đếm chỉ hiện khi gần hết (26/11/2026)
          aside={address.length < RULES.shipperAddressMax - 10 ? undefined : `${address.length}/${RULES.shipperAddressMax}`}
          {...bind('shipper.address')}
        />
        <TextField label="MST / CCCD" placeholder="MST, CCCD hoặc NN-số hộ chiếu"
          {...bind('shipper.taxId', {
            onChange: e => {
              const clean = sanitizeShipperTaxId(e.target.value);
              if (clean !== e.target.value) setValue('shipper.taxId', clean, { shouldDirty: true });
            }
          })} />
        <TextField label="Email" type="email" placeholder="Email" {...bind('shipper.email')} />
        {/* Điền MST / CCCD hoặc email mới hiện lý do thu + link Chính sách bảo mật (16/12/2026) */}
        {(shipper?.taxId?.trim() || shipper?.email?.trim()) && (
          <p className={styles.privacyNotice}>
            {shipper?.taxId?.trim() && <>{t('MST / CCCD dùng để khai báo hải quan xuất khẩu theo quy định.')}{' '}</>}
            {shipper?.email?.trim() && <>{t('Email dùng để gửi thông báo về đơn hàng.')}{' '}</>}
            {t('Xem')}{' '}<a href={PRIVACY_PATH} target="_blank" rel="noreferrer">{t('Chính sách bảo mật')}</a>
          </p>
        )}
        {/* Quốc gia gửi luôn là Vietnam (mặc định) → ẩn ô (26/11/2026); nháp cũ ghi nước khác / trống thì hiện để sửa */}
        {shipper?.country !== 'Vietnam' && <TextField label="Quốc gia gửi" required {...bind('shipper.country')} />}
      </FormGrid>
      </div>
      {matchExisting && <ExistingCustomerDialog customer={picked} blocked={picked !== null && picked.id === duplicate?.id} onClose={() => setPicked(null)} />}
    </Card>
  );
}
