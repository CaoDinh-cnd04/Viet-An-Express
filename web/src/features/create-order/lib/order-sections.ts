/** 1 khung con trong 1 phần (vd "Người gửi") — `id` là id phần tử trên trang để cuộn tới. */
export interface StepSection {
  id: string;
  label: string;
}

/** Id phần tử của từng khung trong form — mục lục bấm để cuộn tới, theo dõi khung đang xem khi cuộn. */
export const secId = (key: string) => `order-sec-${key}`;

/**
 * Các khung con của từng phần trên mục lục, theo thứ tự đọc trên trang (bước đầu: cột trái người gửi → dịch vụ → thông tin đơn hàng,
 * rồi cột phải người nhận). Chứng từ (DOC) không có bảng kiện và Invoice. Hàm thuần — có test.
 */
export function stepSections(isPack: boolean): StepSection[][] {
  return [
    [
      { id: secId('shipper'), label: 'Người gửi' },
      { id: secId('service'), label: 'Dịch vụ' },
      { id: secId('shipment'), label: 'Thông tin đơn hàng' },
      { id: secId('receiver'), label: 'Người nhận' }
    ],
    [
      // Hàng hóa: nhóm hàng khai ngay trong "Chi tiết kiện hàng"; chứng từ: khung "Nội dung chứng từ"
      ...(isPack ? [{ id: secId('packages'), label: 'Chi tiết kiện hàng' }] : []),
      { id: secId('addons'), label: 'Tùy chọn dịch vụ' }
    ],
    ...(isPack ? [[{ id: secId('invoice'), label: 'Invoice (khai báo hải quan)' }]] : [])
  ];
}
