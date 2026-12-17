import { Modal } from '@/shared/ui';
import { PodForm } from './PodForm';

/** Hộp thoại POD của 1 bill — icon tải lên trên dòng đơn ở "Tất cả đơn hàng" (CS / quản trị). */
export function PodDialog({ bill, onClose }: { bill: string; onClose: () => void }) {
  return (
    <Modal open title={`Cập nhật POD bill ${bill}`} onClose={onClose} size="lg">
      <PodForm fixedBill={bill} onSaved={onClose} />
    </Modal>
  );
}
