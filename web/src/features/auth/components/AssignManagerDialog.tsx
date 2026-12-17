import { useState } from 'react';
import { useI18n } from '@/shared/i18n';
import { Button, Modal, Notice, SelectField } from '@/shared/ui';
import { useAssignManager, useCustomerTypes, useSession, useSupportStaff } from '../api';
import type { ActableCustomer } from '../types';
import { StaffCombobox } from './StaffCombobox';

interface Props {
  customer: (Pick<ActableCustomer, 'id' | 'companyName' | 'managerId' | 'customerTypeId'> & { senderPhone?: string }) | null;
  /** Đã có người phụ trách (tiêu đề "Đổi…") — mặc định theo `customer.managerId`. */
  reassign?: boolean;
  onClose: () => void;
}

/**
 * Quản trị / CS gán / đổi nhân viên phụ trách (sales hoặc CS) cho khách mới — ghi TCustomer.Staff_ID. Mở từ trang chọn khách và thanh đang làm thay.
 * Kèm ô loại khách (04/12/2026): mỗi khách gán 1 lần, sửa thì CS làm trong CMS. Sale không gán nhân viên — hộp chỉ còn ô loại khách.
 * 1 ô chọn có tìm (StaffCombobox); dòng đầu danh sách là chính người đang gán (backend luôn thêm) — ghi "— tôi".
 */
export function AssignManagerDialog({ customer, reassign, onClose }: Props) {
  const { t } = useI18n();
  const session = useSession();
  const user = session.data?.status === 'authenticated' ? session.data.user : undefined;
  const me = user?.agentUserName;
  const canAssignStaff = user?.canAssignManager === true;
  const staff = useSupportStaff(customer !== null && canAssignStaff);
  const types = useCustomerTypes(customer !== null);
  const assign = useAssignManager();
  const [picked, setPicked] = useState('');
  const [type, setType] = useState('');
  const typeId = customer?.customerTypeId ?? null;
  const value = picked || (customer?.managerId ? String(customer.managerId) : '');

  const close = () => {
    setPicked('');
    setType('');
    onClose();
  };
  const ready = canAssignStaff ? value !== '' : type !== '';
  const save = () => {
    if (!customer || !ready) return;
    assign.mutate(
      { customerId: customer.id, senderPhone: customer.senderPhone, staffId: canAssignStaff ? Number(value) : undefined, typeId: type === '' ? undefined : Number(type) },
      { onSuccess: close }
    );
  };

  return (
    <Modal
      open={customer !== null}
      title={!canAssignStaff ? 'Gán loại khách' : (reassign ?? !!customer?.managerId) ? 'Đổi nhân viên phụ trách' : 'Gán nhân viên phụ trách'}
      onClose={close}
      footer={
        <>
          <Button onClick={close}>{t('Hủy')}</Button>
          <Button variant="primary" disabled={!ready || assign.isPending} onClick={save}>{t('Lưu')}</Button>
        </>
      }
    >
      <p>{t('Khách')}: <strong>{customer?.companyName || t('Khách mới (chưa có tên)')}</strong></p>
      {typeId !== null ? (
        <p>{t('Loại khách')}: <strong>{types.data?.find(x => x.id === typeId)?.name ?? '—'}</strong></p>
      ) : types.isError ? (
        <Notice tone="danger">{t('Không tải được danh sách loại khách')}</Notice>
      ) : (
        <SelectField
          label="Loại khách"
          required={!canAssignStaff}
          placeholder="Chọn loại khách"
          hint="Chỉ gán được 1 lần. Muốn sửa, báo CS sửa trong CMS."
          options={(types.data ?? []).map(x => ({ value: String(x.id), label: x.name }))}
          value={type}
          onChange={e => setType(e.target.value)}
        />
      )}
      {canAssignStaff && (staff.isError ? (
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
      ))}
    </Modal>
  );
}
