import { useState } from 'react';
import { useI18n } from '@/shared/i18n';
import { Button } from '@/shared/ui';
import { useSession } from '../api';
import { AssignManagerDialog } from './AssignManagerDialog';
import styles from './AssignManagerButton.module.css';

/**
 * Nút "Gán nhân viên" (đã gán: hiện "NV kinh doanh: tên" + nút "Đổi nhân viên", hộp đổi chọn sẵn người đó) cho khách đang làm thay — chỉ hiện khi đó là khách mới và nhân viên Việt An
 * là quản trị / CS. Đặt ở góc dưới khung người gửi của trang tạo đơn; ngoài các trường hợp trên không hiện gì.
 */
export function AssignManagerButton() {
  const { t } = useI18n();
  const session = useSession();
  const user = session.data?.status === 'authenticated' ? session.data.user : undefined;
  const [open, setOpen] = useState(false);
  if (!user?.newCustomer || !user.canAssignManager || !user.customerId) return null;

  return (
    <div className={styles.wrap}>
      {!user.managerPending && user.managerName && (
        <span className={styles.assigned}>{t('NV kinh doanh')}: <strong>{user.managerName}</strong></span>
      )}
      <Button size="sm" onClick={() => setOpen(true)}>{t(user.managerPending ? 'Gán nhân viên' : 'Đổi nhân viên')}</Button>
      <AssignManagerDialog
        customer={open ? { id: user.customerId, companyName: user.companyName, managerId: user.managerPending ? null : (user.managerId ?? null) } : null}
        reassign={!user.managerPending}
        onClose={() => setOpen(false)}
      />
    </div>
  );
}
