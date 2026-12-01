import { useEffect } from 'react';
import { useFormContext, useWatch } from 'react-hook-form';
import { SelectField, TextField } from '@/shared/ui';
import { carriersFor, defaultHub, hubOptions } from '../constants';
import { useFieldBinder } from '../hooks/useFieldBinder';
import { useServiceCatalog, type CreateOrderValues } from '@/features/order-form';
import styles from './form.module.css';

/**
 * Dịch vụ · Hub + Số tham chiếu — đầu khung "Hàng & dịch vụ". Nước đến nhập ở khung Địa chỉ nhận hàng (23/11/2026, trước nằm ở đây).
 * Chưa có nước thì cả khung Hàng & dịch vụ ẩn (CreateOrderPage, 23/11/2026); danh sách vẫn trống khi chưa có nước; có nước thì chỉ hiện hãng / hub đi được nước đó
 * (bảng CS điền + nước hãng không phục vụ, shared/config/hub-countries.ts). Đổi nước làm dịch vụ / hub đang chọn không còn hợp → bỏ chọn.
 */
export function ServiceSection() {
  const bind = useFieldBinder();
  // Danh mục hãng → hub đọc từ bảng hệ thống cũ (dự phòng: danh sách chép tay khi chưa đọc được).
  const catalog = useServiceCatalog();
  const { control, setValue, getValues } = useFormContext<CreateOrderValues>();
  const [carrier, hub, countryText, countryCode] = useWatch({
    control,
    name: ['service.carrier', 'service.hub', 'receiver.country', 'receiver.countryCode']
  });
  const noCountry = !countryText?.trim();
  const code = countryCode && countryCode.length === 2 ? countryCode : undefined;
  // Chưa chọn nước: danh sách trống (không dùng disabled — react-hook-form bỏ giá trị ô bị khóa khi kiểm tra).
  const available = noCountry ? [] : carriersFor(code, catalog);
  // Đơn copy / nháp cũ giữ dịch vụ đã lưu dù không còn trong danh sách (khách tự đổi nếu muốn).
  const carriers = available.includes(carrier) || !carrier ? available : [...available, carrier];
  const hubs = noCountry ? [] : hubOptions(carrier, code, catalog);
  if (hub && !hubs.some(o => o.value === hub)) hubs.push({ value: hub, label: hub });

  useEffect(() => {
    if (!code) return;
    const current = getValues('service.carrier');
    if (current && !carriersFor(code, catalog).includes(current)) {
      setValue('service.carrier', '', { shouldDirty: true });
      setValue('service.hub', '', { shouldDirty: true });
    } else if (current && !hubOptions(current, code, catalog).some(o => o.value === getValues('service.hub'))) {
      setValue('service.hub', defaultHub(current, code, catalog), { shouldDirty: true });
    }
  }, [code, catalog, getValues, setValue]);

  return (
    <div className={styles.serviceGrid}>
      <SelectField
        label="Dịch vụ"
        required
        placeholder="Chọn dịch vụ"
        options={carriers}
        {...bind('service.carrier', { onChange: () => setValue('service.hub', defaultHub(getValues('service.carrier'), code, catalog), { shouldDirty: true }) })}
        value={carrier ?? ''}
      />
      {/* value theo form (13/11/2026): mở nháp / chép đơn, form nạp giá trị khi danh sách hãng / hub còn trống (chưa có nước)
          → ô <select> không điều khiển hiện trống dù form vẫn giữ dịch vụ / hub, khách tưởng mất phải chọn lại. */}
      <SelectField label="Hub" required placeholder="Chọn hub" options={hubs} {...bind('service.hub')} value={hub ?? ''} />
      <TextField className={styles.serviceRef} label="Số tham chiếu" placeholder="Mã đơn hàng của bạn" {...bind('service.reference')} />
    </div>
  );
}
