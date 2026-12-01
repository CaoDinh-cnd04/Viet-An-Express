import { useFormContext } from 'react-hook-form';
import { useActAsCustomer, useSession, type ActableCustomer } from '@/features/auth';
import { useI18n } from '@/shared/i18n';
import { Button, Modal } from '@/shared/ui';
import type { CreateOrderValues } from '@/features/order-form';
import { existingCustomerSubtitle } from '../lib/existing-customers';
import { shipperFromProfile } from '../lib/shipper-profile';
import styles from './ExistingCustomerDialog.module.css';

const PROFILE_FIELDS = ['company', 'contact', 'tel', 'address', 'taxId', 'email'] as const;

/**
 * Khách mới (quản trị / CS, 20/11/2026): gõ tên người gửi trùng khách đã có (đã có tài khoản / đã book) → chọn
 * - tiếp tục khách đã có: làm thay khách đó (như trang Chọn khách), người gửi điền lại theo hồ sơ khách; người nhận, hàng hóa giữ nguyên;
 * - tạo khách mới: đóng hộp, giữ khách mới đang làm.
 */
/** @param blocked khách này trùng số điện thoại người gửi → không có lựa chọn "Tạo khách mới" (20/11/2026). */
export function ExistingCustomerDialog({ customer, blocked = false, onClose }: { customer: ActableCustomer | null; blocked?: boolean; onClose: () => void }) {
  const { t } = useI18n();
  const { setValue, getValues } = useFormContext<CreateOrderValues>();
  const actAs = useActAsCustomer();
  // Sale (không phải quản trị / CS) thấy "Tạo bill mới" như nút ở trang Chọn khách — cùng chức năng (26/11/2026)
  const session = useSession();
  const sales = session.data?.status === 'authenticated' && session.data.user.canAssignManager !== true;

  const useExisting = () =>
    customer &&
    actAs.mutate(customer.id, {
      onSuccess: res => {
        for (const key of PROFILE_FIELDS) setValue(`shipper.${key}`, '');
        const fill = shipperFromProfile(getValues('shipper'), res.data);
        for (const [key, value] of Object.entries(fill) as Array<[keyof typeof fill, string]>)
          setValue(`shipper.${key}`, value, { shouldDirty: true, shouldValidate: true });
        onClose();
      }
    });

  return (
    <Modal
      open={customer !== null}
      title={t('Khách đã có trong hệ thống')}
      onClose={onClose}
      footer={<Button onClick={onClose} disabled={actAs.isPending}>{t('Hủy')}</Button>}
    >
      <p className={styles.lead}>
        {customer?.outOfScope
          ? t('Khách này do {name} phụ trách — bạn không làm thay được. Liên hệ người phụ trách hoặc CS để gửi đơn cho khách này.', { name: customer.managerName?.trim() || '—' })
          : t('Bạn muốn tiếp tục với khách này hay tạo khách mới?')}
      </p>
      <div className={styles.choices}>
        <button type="button" className={styles.choice} disabled={actAs.isPending || customer?.outOfScope === true} onClick={useExisting}>
          <strong>{t('Tiếp tục khách này')}</strong>
          <span>{customer?.companyName}</span>
          {customer && <small>{existingCustomerSubtitle(customer, name => t('Phụ trách: {name}', { name }))}</small>}
        </button>
        {/* Trùng số điện thoại → không cho tạo khách mới; chỉ trùng / giống tên thì vẫn tạo được (20/11/2026). */}
        {!blocked && (
          <button type="button" className={styles.choice} disabled={actAs.isPending} onClick={onClose}>
            <strong>{t(sales ? 'Tạo bill mới' : 'Tạo bill khách mới')}</strong>
            <span>{t('Khách khác, chỉ trùng tên')}</span>
            <small>{t('Giữ thông tin người gửi đang nhập cho khách mới.')}</small>
          </button>
        )}
      </div>
    </Modal>
  );
}
