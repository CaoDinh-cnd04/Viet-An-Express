import { useFormContext, type FieldPath } from 'react-hook-form';
import { defaultValues, type CreateOrderValues } from '@/features/order-form';
import { useSession } from '@/features/auth';
import { useI18n } from '@/shared/i18n';
import { differsFrom, formHasData, sectionReset, type ResetSection } from '../lib/section-reset';

const QUESTION: Record<ResetSection, string> = {
  shipper: 'Làm mới thông tin người gửi (điền lại từ hồ sơ)?',
  service: 'Làm mới dịch vụ, hub, số tham chiếu và mô tả hàng?',
  packages: 'Xóa toàn bộ chi tiết kiện hàng và dịch vụ thêm để nhập lại?',
  invoice: 'Xóa toàn bộ invoice để nhập lại?'
};

/**
 * Nút "Làm mới" từng khung của form tạo đơn và "Làm mới tất cả" (11/11/2026).
 * Khung đã có dữ liệu thì hỏi xác nhận trước (như nút làm mới khung người nhận).
 */
export function useSectionReset() {
  const { t } = useI18n();
  const { getValues, setValue, clearErrors, reset } = useFormContext<CreateOrderValues>();
  const session = useSession();
  const profile = session.data?.status === 'authenticated' ? session.data.user : null;

  const resetSection = (section: ResetSection) => {
    const values = getValues();
    const entries = sectionReset(section, values, profile);
    if (!differsFrom(entries, values)) return;
    if (!window.confirm(t(QUESTION[section]))) return;
    for (const [path, value] of entries) setValue(path as FieldPath<CreateOrderValues>, value as never, { shouldDirty: true });
    clearErrors(entries.map(([path]) => path as FieldPath<CreateOrderValues>));
  };

  /** Về form trống như lúc mở trang mới: người gửi điền lại từ hồ sơ. Đang sửa nháp thì vẫn là nháp đó (lưu sẽ ghi đè). */
  const resetAll = () => {
    const values = getValues();
    if (!formHasData(values, profile)) return;
    if (!window.confirm(t('Làm mới toàn bộ đơn — xóa hết thông tin đã nhập để nhập lại?'))) return;
    reset(defaultValues(), { keepDefaultValues: true });
    for (const [path, value] of sectionReset('shipper', defaultValues(), profile))
      setValue(path as FieldPath<CreateOrderValues>, value as never, { shouldDirty: true });
  };

  return { resetSection, resetAll };
}
