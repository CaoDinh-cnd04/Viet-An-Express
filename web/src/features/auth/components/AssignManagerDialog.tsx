import { useState } from 'react';
import { useI18n } from '@/shared/i18n';
import { Button, Modal, Notice } from '@/shared/ui';
import { useAssignManager, useSession, useSupportStaff } from '../api';
import type { ActableCustomer } from '../types';
import { StaffCombobox } from './StaffCombobox';

interface Props {
  customer: Pick<ActableCustomer, 'id' | 'companyName' | 'managerId'> | null;
  /** Đã có người phụ trách (tiêu đề "Đổi…") — mặc định theo `customer.managerId`. */
  reassign?: boolean;
  onClose: () => void;
}

/**
 * Quản trị / CS gán / đổi nhân viên phụ trách (sales hoặc CS) cho khách mới — ghi TCustomer.Staff_ID. Mở từ trang chọn khách và thanh đang làm thay.
 * 1 ô chọn có tìm (StaffCombobox); dòng đầu danh sách là chính người đang gán (backend luôn thêm) — ghi "— tôi".
 */
export function AssignManagerDialog({ customer, reassign, onClose }: Props) {
  const { t } = useI18n();
  const staff = useSupportStaff(customer !== null);
  const assign = useAssignManager();
  const session = useSession();
  const me = session.data?.status === 'authenticated' ? session.data.user.agentUserName : undefined;
  const [picked, setPicked] = useState('');
  const value = picked || (customer?.managerId ? String(customer.managerId) : '');

  const close = () => {
    setPicked('');
    onClose();
  };
  const save = () => {
    if (!customer || !value) return;
    assign.mutate({ customerId: customer.id, staffId: Number(value) }, { onSuccess: close });
  };

  return (
    <Modal
      open={customer !== null}
      title={(reassign ?? !!customer?.managerId) ? 'Đổi nhân viên phụ trách' : 'Gán nhân viên phụ trách'}
      onClose={close}
      footer={
        <>
          <Button onClick={close}>{t('Hủy')}</Button>
          <Button variant="primary" disabled={!value || assign.isPending} onClick={save}>{t('Lưu')}</Button>
        </>
      }
    >
      <p>{t('Khách')}: <strong>{customer?.companyName || t('Khách mới (chưa có tên)')}</strong></p>
      {staff.isError ? (
        <Notice tone="danger">{t('Không tải được danh sách nhân viên')}</Notice>
      ) : (
        <StaffCombobox
          label="Nhân viên phụ trách (sales / CS)"
          required
          staff={staff.data ?? []}
          value={value}
          onChange={setPicked}
          me={me}
          placeholder={staff.isLoading ? 'Đang tải…' : 'Chọn hoặc gõ tên nhân viên…'}
        />
      )}
      {/* Bill A4 in "NV kinh doanh" theo TCustomer.Staff_ID (như proc in bill cũ) — gán ai thì mọi bill của khách in tên người đó. */}
      <Notice tone="warning">
        {t('Người được chọn sẽ in ở mục "NV kinh doanh" trên bill A4 của mọi đơn của khách này (cả khi in lại). Hãy chọn nhân viên kinh doanh (sale) phụ trách khách; chưa gán thì bill in tên người tạo khách.')}
      </Notice>
    </Modal>
  );
}
