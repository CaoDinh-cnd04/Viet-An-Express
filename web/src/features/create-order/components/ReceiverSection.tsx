import { useEffect, useMemo, useRef, useState } from 'react';
import { useFormContext, useWatch } from 'react-hook-form';
import { useQueryClient } from '@tanstack/react-query';
import { Button, Card, FormGrid, Icon, TextField, type TextFieldProps } from '@/shared/ui';
import { useI18n } from '@/shared/i18n';
import { cx } from '@/shared/lib/cx';
import { useDebouncedCallback } from '@/shared/lib/useDebouncedCallback';
import { sanitizePhone } from '@/shared/lib/phone';
import { euCountryCode, isEuCountry } from '@/shared/config/eu';
import { fetchRecentReceivers, useAddressSuggestions, useCountries, usePostalSearch, useReceiverBook, useRecentReceivers, useRemoteAreas } from '../api';
import { COUNTRIES, MYDHL_ADDRESS_CHECK_URL, stateRequired } from '../constants';
import { RULES, defaultValues, type CreateOrderValues } from '@/features/order-form';
import { useCombobox } from '../hooks/useCombobox';
import { usePostalPlaceBox } from '../hooks/usePostalPlaceBox';
import { useFieldBinder } from '../hooks/useFieldBinder';
import { splitAddressLines } from '../lib/address';
import { remoteAreaCarriers } from '../lib/remote-area';
import { NEW_RECEIVER_CLEARED_FIELDS, receiverFields, recentReceiverQuery, recentReceiverSubtitle, shouldOfferNewReceiver, type RecentReceiver } from '../lib/recent-receivers';
import { addressQuery, findCountry, normalizePostal, pickedPostalCode, repairCountryText, shouldResetAddress, suggestionFields, type AddressSuggestion } from '../lib/geo';
import { AddressPickerDialog } from './AddressPickerDialog';
import { SectionTitle } from './SectionTitle';
import { SuggestionList } from './SuggestionList';
import styles from './form.module.css';

const MAX = RULES.receiverAddressMax;

/** Thêm vào ô địa chỉ: xử lý gõ / rời ô và thuộc tính của ô nhập (combobox gợi ý ở Địa chỉ 1). */
interface AddressFieldExtra {
  onChange?: () => void;
  onBlur?: () => void;
  input?: Partial<TextFieldProps>;
}

export function ReceiverSection() {
  const bind = useFieldBinder();
  const { t } = useI18n();
  const { control, setValue, getValues, clearErrors, setFocus, trigger, watch } = useFormContext<CreateOrderValues>();
  const [addr1 = '', addr2 = '', addr3 = ''] = useWatch({ control, name: ['receiver.addr1', 'receiver.addr2', 'receiver.addr3'] });
  const [picking, setPicking] = useState(false);
  // Sổ địa chỉ = người nhận gần nhất lấy từ đơn cũ (tải khi mở hộp thoại).
  const book = useReceiverBook(picking);

  // ---------- Nước đến → mã điện thoại ----------
  const countries = useCountries();
  const [countryText = '', postalText = '', cityText = ''] = useWatch({ control, name: ['receiver.country', 'receiver.postal', 'receiver.city'] });
  // API lỗi → dùng danh sách tĩnh (không có mã điện thoại) để vẫn nhận ra nước, tự xoá địa chỉ khi đổi nước.
  const countryList = useMemo(
    () => (countries.data?.length ? countries.data : COUNTRIES.map(name => ({ code: name, name }))),
    [countries.data]
  );
  const country = findCountry(countryList, countryText);
  const countryCode = country?.code.length === 2 ? country.code : euCountryCode(countryText);
  const showEuTaxFields = isEuCountry(countryCode);
  useEffect(() => {
    setValue('receiver.countryCode', countryCode ?? '', { shouldDirty: true });
    if (!isEuCountry(countryCode)) {
      setValue('receiver.iossNo', '', { shouldDirty: true });
      setValue('receiver.eoriNo', '', { shouldDirty: true });
      clearErrors(['receiver.iossNo', 'receiver.eoriNo']);
    }
  }, [countryCode, setValue, clearErrors]);
  const dialCode = country?.dialCode ?? '';
  useEffect(() => {
    if (!dialCode) return; // Keep the copied prefix while the country catalogue loads or has no match.
    if ((getValues('receiver.phoneCode') ?? '') !== dialCode) setValue('receiver.phoneCode', dialCode, { shouldDirty: true });
  }, [dialCode, getValues, setValue]);

  // ---------- Mã bưu chính: khách gõ → gợi ý mã + thành phố (GeoNames), chọn → điền mã + thành phố ----------
  const [postalQuery, setPostalQuery] = useState<string | null>(null);
  const schedulePostal = useDebouncedCallback((value: string | null) => setPostalQuery(value), 400);
  useEffect(() => schedulePostal(normalizePostal(postalText)), [postalText, schedulePostal]);
  const postal = usePostalSearch(country?.code, postalQuery);
  /** Mã bưu chính vừa điền từ gợi ý địa chỉ / sổ địa chỉ (để biết đơn cũ đã có thành phố đúng). */
  const pickedPostal = useRef<string | null>(null);
  const postalBox = usePostalPlaceBox(postal.data, o => {
    const opts = { shouldDirty: true, shouldValidate: true } as const;
    // Anh / Canada: nguồn chỉ có phần đầu ("SW1A") — đã gõ đủ "SW1A 1AA" thì giữ mã đầy đủ, chỉ điền thành phố.
    setValue('receiver.postal', pickedPostalCode(getValues('receiver.postal'), o.postalCode), opts);
    setValue('receiver.city', o.city, opts);
  });

  // ---------- VSVX: mã bưu chính + thành phố thuộc vùng phụ phí của hãng nào (tra khi khách ngừng gõ) ----------
  const [remoteQuery, setRemoteQuery] = useState<{ postal: string; city: string } | null>(null);
  const scheduleRemote = useDebouncedCallback((value: { postal: string; city: string } | null) => setRemoteQuery(value), 500);
  useEffect(() => {
    const p = normalizePostal(postalText);
    scheduleRemote(p ? { postal: p, city: cityText.trim() } : null);
  }, [postalText, cityText, scheduleRemote]);
  const remote = useRemoteAreas(country?.code, remoteQuery?.postal ?? null, remoteQuery?.city ?? '');
  const remoteHits = remoteQuery && normalizePostal(postalText) === remoteQuery.postal ? remote.data ?? [] : [];

  // ---------- Khách đổi sang nước khác → xoá mã bưu chính, thành phố, tỉnh / bang của nước cũ ----------
  /**
   * Nước nhận ra gần nhất.
   * Điền sẵn bằng code (sổ địa chỉ, mở nháp, copy đơn) đặt trước giá trị này → không bị xoá nhầm địa chỉ vừa điền.
   */
  // Khách đổi sang nước khác → xoá mã bưu chính / thành phố / tỉnh của nước cũ. CHỈ khi chính khách gõ / chọn ô Nước đến
  // (type 'change'), không khi form nạp nháp / chép đơn / sổ địa chỉ (18/11/2026 — trước so mọi lần đổi giá trị: mở lại nháp bị mất
  // 3 ô vì danh sách nước tải xong đổi mã "Australia" (danh sách dự phòng) → "AU", hoặc form đang giữ nước của đơn khác trước khi nạp nháp).
  const lastCountryCode = useRef<string | undefined>(undefined);
  const countryKey = country?.code;
  useEffect(() => {
    if (countryKey) lastCountryCode.current = countryKey;
  }, [countryKey]);
  useEffect(() => {
    const sub = watch((values, { name, type }) => {
      if (name !== 'receiver.country' || type !== 'change') return;
      // Bộ gõ tiếng Việt gõ lại chữ đang giữ sau khi chọn nước ("Chinachin") → đưa về đúng tên nước.
      const repaired = repairCountryText(countryList, values.receiver?.country);
      if (repaired) setValue('receiver.country', repaired, { shouldDirty: true, shouldValidate: true });
      const next = findCountry(countryList, repaired ?? values.receiver?.country)?.code;
      if (!shouldResetAddress(lastCountryCode.current, next)) return;
      const opts = { shouldDirty: true } as const;
      setValue('receiver.postal', '', opts);
      setValue('receiver.city', '', opts);
      setValue('receiver.state', '', opts);
      clearErrors(['receiver.postal', 'receiver.city', 'receiver.state']);
      setPostalQuery(null);
      lastCountryCode.current = next;
    });
    return () => sub.unsubscribe();
  }, [watch, countryList, setValue, clearErrors]);

  const postalHint = country && postalQuery && !postal.isFetching && postal.data?.length === 0
    ? 'Không tìm thấy mã này — vẫn nhận mã đã nhập, vui lòng tự nhập thành phố, tỉnh / bang'
    : undefined;

  /** Xoá toàn bộ thông tin người nhận để nhập lại từ đầu (hỏi lại khi đã có dữ liệu). */
  const clearReceiver = () => {
    const current = getValues('receiver');
    const filled = Object.entries(current).some(([k, v]) => k !== 'phoneCode' && k !== 'countryCode' && typeof v === 'string' && v.trim() !== '');
    if (filled && !window.confirm(t('Xóa toàn bộ thông tin người nhận để nhập lại?'))) return;
    setValue('receiver', defaultValues().receiver, { shouldDirty: true });
    clearErrors('receiver');
    setPostalQuery(null);
    lastCountryCode.current = undefined;
    pickedPostal.current = null;
    companyOwner.current = '';
  };

  /** Chọn 1 người nhận cũ (ô gợi ý tên công ty hoặc sổ địa chỉ) → điền lại toàn bộ thông tin người nhận. */
  const applyReceiver = (r: RecentReceiver) => {
    const opts = { shouldDirty: true, shouldValidate: true } as const;
    receiverFields(r).forEach(([field, value]) => setValue(`receiver.${field}`, value, opts));
    companyOwner.current = r.company?.trim() ?? '';
    // Nước đổi theo người nhận đã chọn: thành phố / mã bưu chính lấy từ đơn cũ, không để tra mã ghi đè.
    lastCountryCode.current = findCountry(countryList, r.country ?? '')?.code ?? lastCountryCode.current;
    pickedPostal.current = normalizePostal(r.postalCode ?? '');
  };

  // Địa chỉ 1 / 2 quá giới hạn ký tự → tự cắt ở khoảng trắng gần nhất, phần thừa dồn xuống dòng sau (như Bill Online cũ)
  const ADDR = ['addr1', 'addr2', 'addr3'] as const;
  const onAddressInput = (name: (typeof ADDR)[number]) => {
    const current = ADDR.map(k => getValues(`receiver.${k}`) ?? '');
    const { lines, overflowFrom } = splitAddressLines(current, MAX);
    if (overflowFrom === null) return;
    lines.forEach((line, i) => line !== current[i] && setValue(`receiver.${ADDR[i]!}`, line, { shouldDirty: true, shouldValidate: true }));
    // Đang gõ ở dòng bị tràn → chuyển con trỏ xuống cuối phần vừa dồn sang dòng sau
    const from = ADDR.indexOf(name);
    if (from === overflowFrom && from < ADDR.length - 1) {
      const next = ADDR[from + 1]!;
      const moved = lines[from + 1]!.length - (current[from + 1] ?? '').trim().length - ((current[from + 1] ?? '').trim() ? 1 : 0);
      setFocus(`receiver.${next}`);
      requestAnimationFrame(() => {
        const el = document.activeElement as HTMLInputElement | null;
        el?.setSelectionRange?.(moved, moved);
      });
    }
  };
  const addressField = (name: (typeof ADDR)[number], label: string, value: string, required: boolean, extra?: AddressFieldExtra) => (
    <TextField
      label={label}
      required={required}
      // Địa chỉ 1 cả hàng (gợi ý địa chỉ), địa chỉ 2 | 3 cùng hàng (26/11/2026 — trước 1 | 2 cùng hàng, 3 cả hàng)
      wide={name === 'addr1'}
      // Địa chỉ 3 nhận phần dồn xuống từ địa chỉ 1 / 2: giới hạn theo cột database (250), không hiện bộ đếm.
      maxLength={name === 'addr3' ? RULES.receiverAddress3Max : undefined}
      placeholder={label}
      // Bộ đếm chỉ hiện khi gần hết (26/11/2026 — trước luôn hiện "0/30")
      aside={name === 'addr3' || value.length < MAX - 5 ? undefined : `${value.length}/${MAX}`}
      {...extra?.input}
      {...bind(`receiver.${name}`, { onChange: () => { onAddressInput(name); extra?.onChange?.(); }, onBlur: extra?.onBlur })}
    />
  );

  // ---------- Gợi ý địa chỉ (Geoapify) khi khách gõ Địa chỉ 1 → điền địa chỉ; thành phố, tỉnh / bang, mã bưu chính chỉ điền ô trống ----------
  const [addrQuery, setAddrQuery] = useState<string | null>(null);
  const scheduleAddr = useDebouncedCallback((value: string | null) => setAddrQuery(value), 350);
  const addressSuggestions = useAddressSuggestions(countryCode, addrQuery, postalText.trim());
  const addrBox = useCombobox(addrQuery ? addressSuggestions.data ?? [] : [], (s: AddressSuggestion) => {
    scheduleAddr.cancel();
    const opts = { shouldDirty: true, shouldValidate: true } as const;
    const current = { city: getValues('receiver.city'), state: getValues('receiver.state'), postal: getValues('receiver.postal') };
    const fields = suggestionFields(s, current);
    fields.forEach(([field, value]) => setValue(`receiver.${field}`, value, opts));
    if (fields.some(([field]) => field === 'postal')) pickedPostal.current = normalizePostal(s.postalCode ?? '');
    setAddrQuery(null);
  });
  const addr1Extra: AddressFieldExtra = {
    onChange: () => {
      scheduleAddr(addressQuery(getValues('receiver.addr1')));
      addrBox.onType();
    },
    onBlur: addrBox.close,
    input: addrBox.inputProps
  };

  // ---------- Gõ tên công ty → người nhận đã gửi trước đây (đơn cũ của khách) → điền lại toàn bộ thông tin người nhận ----------
  const [companyQuery, setCompanyQuery] = useState<string | null>(null);
  const scheduleCompany = useDebouncedCallback((value: string | null) => setCompanyQuery(value), 250);
  const recentReceivers = useRecentReceivers(companyQuery);
  const companyBox = useCombobox(companyQuery ? recentReceivers.data ?? [] : [], (r: RecentReceiver) => {
    scheduleCompany.cancel();
    setCompanyQuery(null);
    applyReceiver(r);
  });

  // ---------- Đổi sang người nhận mới (vd chép đơn cũ rồi gõ tên khác, 12/11/2026) ----------
  // Tên công ty mà các ô còn lại đang thuộc về: ghi lúc vào ô, khi chọn người nhận cũ, khi xóa. Rời ô với tên mới không có
  // trong người nhận cũ → hỏi xóa liên hệ / địa chỉ cũ (giữ nước đến vì nước quyết định dịch vụ / hub đã chọn).
  const queryClient = useQueryClient();
  const companyOwner = useRef('');
  const onCompanyBlur = async () => {
    companyBox.close();
    const previous = companyOwner.current;
    const next = getValues('receiver.company') ?? '';
    const receiver = getValues('receiver');
    if (!shouldOfferNewReceiver(previous, next, receiver, [])) return;
    const query = recentReceiverQuery(next);
    const matches = query ? await fetchRecentReceivers(queryClient, query).catch(() => []) : [];
    if (!shouldOfferNewReceiver(previous, next, getValues('receiver'), matches)) return;
    if (!window.confirm(t('Người nhận mới "{name}" chưa có trong người nhận cũ. Xóa liên hệ, điện thoại, địa chỉ của người nhận cũ để nhập lại? (Nước đến giữ nguyên)', { name: next.trim() }))) {
      companyOwner.current = next;
      return;
    }
    const opts = { shouldDirty: true } as const;
    NEW_RECEIVER_CLEARED_FIELDS.forEach(field => setValue(`receiver.${field}`, '', opts));
    clearErrors(NEW_RECEIVER_CLEARED_FIELDS.map(field => `receiver.${field}` as const));
    setPostalQuery(null);
    pickedPostal.current = null;
    companyOwner.current = next;
  };

  return (
    <Card accent
      title={<SectionTitle icon="mapPin" title="Người nhận" />}
      className={cx(styles.fill, styles.cleanCard)}
      actions={
        <div className={styles.cardActions} data-tour="create-address-book">
          <Button size="sm" iconOnly onClick={clearReceiver} title={t('Làm mới — xóa toàn bộ thông tin người nhận')} aria-label={t('Làm mới — xóa toàn bộ thông tin người nhận')}>
            <Icon name="refresh" size={15} />
          </Button>
          <Button size="sm" onClick={() => setPicking(true)}>{t('Sổ địa chỉ')}</Button>
        </div>
      }
    >
      {/* 23/11/2026: Nước đến đầu khung · liên hệ (tên công ty | liên hệ · điện thoại | email · Tax ID, nước EU thêm IOSS | EORI
          cùng hàng) · địa chỉ (địa chỉ 1 | 2 · 3 → mã bưu chính | thành phố | tỉnh cùng hàng). 26/11/2026 bỏ số "01 /", "02 /". */}
      <FormGrid>
        {/* Nước đến chỉ nhập ở đây (23/11/2026 bỏ ô ở khung Hàng & dịch vụ) — Dịch vụ / Hub lọc theo nước này */}
        <TextField label="Nước đến" required list="va-countries" autoComplete="country-name" placeholder="Nước đến" {...bind('receiver.country')} />
      </FormGrid>
      <hr className={styles.partDivider} />
      <FormGrid>
        <div className={styles.suggestCell}>
          <TextField
            label="Tên công ty"
            required
            placeholder="Tên công ty"
            {...companyBox.inputProps}
            onFocus={() => { companyOwner.current = getValues('receiver.company') ?? ''; }}
            {...bind('receiver.company', {
              onChange: () => {
                scheduleCompany(recentReceiverQuery(getValues('receiver.company')));
                companyBox.onType();
              },
              onBlur: () => void onCompanyBlur()
            })}
          />
          {companyBox.visible.length > 0 && (
            <SuggestionList
              id={companyBox.listId}
              label="Người nhận đã gửi"
              items={companyBox.visible.map((r, i) => ({ key: `${i}-${r.company}`, title: r.company, subtitle: recentReceiverSubtitle(r) }))}
              active={companyBox.active}
              onPick={companyBox.pick}
            />
          )}
        </div>
        <TextField label="Người liên hệ" required placeholder="Người liên hệ" {...bind('receiver.contact')} />
      </FormGrid>
      <div className={styles.rowGap}>
        {/* Điện thoại | Email | Tax ID cùng 1 hàng (26/11/2026 — trước Tax ID nằm riêng, trống nửa hàng) */}
        <FormGrid columns={3}>
          <TextField label="Điện thoại" required type="tel" prefix={dialCode || undefined} {...bind('receiver.tel', { onChange: e => { const clean = sanitizePhone(e.target.value); if (clean !== e.target.value) setValue('receiver.tel', clean, { shouldDirty: true }); } })} />
          <TextField label="Email" type="email" placeholder="Email" {...bind('receiver.email')} />
          <TextField label="Tax ID" placeholder="Tax ID" {...bind('receiver.taxId')} />
        </FormGrid>
      </div>
      {/* Nước EU: IOSS | EORI hàng dưới */}
      {showEuTaxFields && (
        <div className={styles.rowGap}>
          <FormGrid>
            <TextField label="IOSS No" placeholder="IOSS No" {...bind('receiver.iossNo', { onBlur: () => void trigger('receiver.iossNo') })} />
            <TextField label="EORI No" placeholder="EORI No" {...bind('receiver.eoriNo', { onBlur: () => void trigger('receiver.eoriNo') })} />
          </FormGrid>
        </div>
      )}
      <hr className={styles.partDivider} />
      <FormGrid>
        <div className={cx(styles.suggestCell, styles.wideCell)}>
          {addressField('addr1', 'Địa chỉ 1', addr1, true, addr1Extra)}
          {addrBox.visible.length > 0 && (
            <SuggestionList
              id={addrBox.listId}
              label="Gợi ý địa chỉ"
              items={addrBox.visible.map(s => ({ key: s.label, title: s.label }))}
              active={addrBox.active}
              onPick={addrBox.pick}
              footer="Powered by Geoapify · © OpenStreetMap contributors"
            />
          )}
        </div>
        {addressField('addr2', 'Địa chỉ 2', addr2, true)}
        {addressField('addr3', 'Địa chỉ 3', addr3, false)}
      </FormGrid>
      <div className={styles.rowGap}>
        <FormGrid columns={3}>
          <div className={styles.suggestCell}>
            <TextField label="Mã bưu chính" placeholder="Mã bưu chính" hint={postalHint} {...postalBox.inputProps} {...bind('receiver.postal', { onChange: postalBox.onType, onBlur: postalBox.onBlur })} />
            {postalBox.list}
          </div>
          <TextField label="Thành phố" required placeholder="Thành phố" {...bind('receiver.city')} />
          <TextField label="Tỉnh / bang" required={stateRequired(countryText, countryCode)} placeholder="Tỉnh / bang" {...bind('receiver.state')} />
        </FormGrid>
      </div>
      {/* Gợi ý mã / địa chỉ lấy từ GeoNames, Geoapify — có thể khác dữ liệu hãng; sai địa chỉ hãng thu phí chỉnh sửa */}
      <div className={styles.addressCheck}>
        <Icon name="help" size={16} />
        <b>{t('Chưa chắc thông tin địa chỉ gửi hàng?')}</b>
        <a href={MYDHL_ADDRESS_CHECK_URL} target="_blank" rel="noopener noreferrer">{t('Kiểm tra trên MyDHL')}</a>
      </div>
      <datalist id="va-countries">
        {countryList.map(c => <option key={c.code} value={c.name} />)}
      </datalist>

      {/* Chỉ báo khi địa chỉ thuộc vùng sâu vùng xa (kèm lưu ý chỉ mang tính tham khảo) */}
      {remoteHits.length > 0 && remoteQuery && (
        <div className={styles.remoteArea} role="alert">
          <span>
            <strong>{t('Khu vực VSVX: {carriers}', { carriers: remoteAreaCarriers(remoteHits) })}</strong> {t('· có thể bị hãng thu phụ phí ODA')}
          </span>
          <small>{t('Hệ thống kiểm tra VSVX chỉ mang tính chất tham khảo. Vui lòng tự kiểm tra VSVX với hãng trước khi gửi hàng.')}</small>
        </div>
      )}

      <AddressPickerDialog
        open={picking}
        title="Sổ địa chỉ người nhận"
        onClose={() => setPicking(false)}
        loading={book.isLoading}
        items={(book.data ?? []).map((r, i) => ({
          key: `${i}-${r.company}`,
          title: r.company,
          subtitle: [recentReceiverSubtitle(r), r.contact].filter(Boolean).join(' · '),
          onPick: () => applyReceiver(r)
        }))}
      />
    </Card>
  );
}
