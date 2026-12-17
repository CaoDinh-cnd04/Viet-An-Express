import { useState } from 'react';
import { useI18n } from '@/shared/i18n';
import { Button } from '@/shared/ui';
import { useCustomerTypes, useSession } from '../api';
import { AssignManagerDialog } from './AssignManagerDialog';
import styles from './AssignManagerButton.module.css';

/**
 * Nút "Gán nhân viên" (đã gán: hiện "NV kinh doanh: tên" + nút "Đổi nhân viên", hộp đổi chọn sẵn người đó) cho khách đang làm thay — chỉ hiện khi đó là khách mới và nhân viên Việt An
 * là quản trị / CS. Sale thấy nút "Gán loại khách" thay chỗ đó; gán rồi chỉ còn chữ, không sửa được ở đây (04/12/2026). Đặt ở góc dưới khung người gửi của trang tạo đơn; ngoài các trường hợp trên không hiện gì.
 */
export function AssignManagerButton({ senderPhone }: { senderPhone?: string }) {
  const { t } = useI18n();
  const session = useSession();
  const user = session.data?.status === 'authenticated' ? session.data.user : undefined;
  const [open, setOpen] = useState(false);
  const typeId = user?.customerTypeId ?? null;
  const types = useCustomerTypes(user?.newCustomer === true && typeId !== null);
  // Khách mới chưa lưu (customerId 0): gán lần đầu thì tạo khách trước (useAssignManager).
  if (!user?.newCustomer || (!user.customerId && !user.pendingNewCustomer)) return null;
  const typeName = types.data?.find(x => x.id === typeId)?.name;
  const canAssignStaff = user.canAssignManager === true;

  return (
    <div className={styles.wrap}>
      {typeName && <span className={styles.assigned}>{t('Loại khách')}: <strong>{typeName}</strong></span>}
      {canAssignStaff && !user.managerPending && user.managerName && (
        <span className={styles.assigned}>{t('NV kinh doanh')}: <strong>{user.managerName}</strong></span>
      )}
      {(canAssignStaff || typeId === null) && (
        <Button size="sm" onClick={() => setOpen(true)}>
          {t(!canAssignStaff ? 'Gán loại khách' : user.managerPending ? 'Gán nhân viên' : 'Đổi nhân viên')}
        </Button>
      )}
      <AssignManagerDialog
        customer={open ? { id: user.customerId ?? 0, senderPhone, companyName: user.companyName, managerId: user.managerPending ? null : (user.managerId ?? null), customerTypeId: typeId } : null}
        reassign={!user.managerPending}
        onClose={() => setOpen(false)}
      />
    </div>
  );
}
