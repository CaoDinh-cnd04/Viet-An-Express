import { Card, PageHeader } from '@/shared/ui';
import { PodForm } from '../components/PodForm';

/**
 * Cập nhật POD (09/12/2026) — chỉ CS / quản trị (quyền vietan.pod). Thả file PDF → portal đọc số bill, giờ giao, người nhận, nơi giao →
 * CS xem lại rồi Lưu: hành trình portal + cột POD (Orders.BOD) + ô hành trình HTML của CMS (Order_TrackingDetail) thêm dòng Delivered.
 * Khách chỉ thấy dòng đó, không thấy file. Trên dòng đơn ở "Tất cả đơn hàng" cũng có icon POD (PodDialog).
 */
export default function PodPage() {
  return (
    <>
      <PageHeader title="Cập nhật POD"
        description="Thả file POD (PDF) của hãng / đại lý: portal đọc số bill, giờ giao, người ký nhận. Xem lại rồi bấm Lưu — hành trình bill thêm dòng Delivered (cả cột POD trên CMS). Khách chỉ thấy dòng đó, không thấy file." />
      <Card>
        <PodForm />
      </Card>
    </>
  );
}
