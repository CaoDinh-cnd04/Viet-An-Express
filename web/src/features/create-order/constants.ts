/** Hằng số nghiệp vụ tạo đơn. Thêm hãng / hub / đơn vị mới: sửa ở đây, UI tự cập nhật. */

export { CARRIER_HUBS, CARRIERS, carriersFor, defaultHub, hubOptions, COUNTRIES, stateRequired } from '@/shared/config/domain';


export const PACKAGING_TYPES = ['Thùng carton', 'Bao / túi', 'Pallet', 'Kiện gỗ'] as const;
/** Quy cách (ĐVT) mặt hàng: danh sách có sẵn + "Khác" (khách tự nhập) — xem lib/units.ts. */
export { OTHER_UNIT, PRESET_UNITS } from '@/features/order-form';
import { DUTY_TERMS_ENABLED } from '@/features/order-form';
/** Hình thức chịu thuế nhập khẩu tại nước đến (Incoterm). Mặc định DDU. Bật / tắt: DUTY_TERMS_ENABLED. */
export const DUTY_TERMS = [
  { value: 'DDU', label: 'DDU — người nhận chịu thuế' },
  { value: 'DDP', label: 'DDP — người gửi chịu thuế' }
] as const;

/** Đơn vị tiền tệ của invoice — lưu mã vào MaVanDon.Loai_Tien. */
export const CURRENCIES = ['USD', 'SGD', 'EUR', 'GBP', 'AUD'] as const;

/**
 * Tùy chọn dịch vụ (Service options) — song ngữ Việt / Anh.
 * `name` là giá trị lưu vào đơn (giữ nguyên để đơn nháp cũ vẫn khớp).
 */
export const ADDONS = [
  {
    name: 'Phát có chữ ký người nhận',
    nameEn: 'Signature required',
    description: 'Người nhận ký xác nhận khi giao hàng',
    descriptionEn: 'Receiver signs to confirm delivery'
  },
  {
    name: 'Đóng gói hộ',
    nameEn: 'Packing service',
    description: 'Việt An đóng gói / gia cố kiện hàng',
    descriptionEn: 'Viet An packs or reinforces your parcels'
  },
  {
    name: 'Gửi email thông báo',
    nameEn: 'Email notification',
    description: 'Tự động gửi email trạng thái đơn cho người nhận',
    descriptionEn: 'Automatic shipment status emails to the receiver'
  },
  ...(DUTY_TERMS_ENABLED ? [{
    name: 'Đóng thuế hộ (DDP)',
    nameEn: 'Duties & taxes paid (DDP)',
    description: 'Việt An ứng và đóng thuế nhập khẩu tại nước đến',
    descriptionEn: 'Viet An pays import duties and taxes at destination'
  }] as const : []),
  {
    name: 'Khai giá / Bảo hiểm hàng',
    nameEn: 'Declared value / Insurance',
    description: 'Khai giá trị hàng để được bảo hiểm rủi ro',
    descriptionEn: 'Declare the goods value to insure against loss or damage'
  },
  {
    name: 'Dán nhãn Fragile (dễ vỡ)',
    nameEn: 'Fragile label',
    description: 'Xử lý nhẹ tay, dán nhãn cảnh báo dễ vỡ',
    descriptionEn: 'Handle with care, fragile warning label applied'
  }
] as const;

export const WIZARD_STEPS = [
  // Chữ ngắn cho vừa cột các bước 180px
  { title: 'Thông tin bill', description: 'Gửi, nhận, dịch vụ' },
  { title: 'Kiện hàng', description: 'Kích thước, tùy chọn' },
  { title: 'Invoice & phí', description: 'Khai hàng, phí ship' }
] as const;

/** Chứng từ (DOC): không khai kiện / Invoice → chỉ 2 bước. */
export const WIZARD_STEPS_DOC = [
  WIZARD_STEPS[0],
  { title: 'Tùy chọn dịch vụ', description: 'Dịch vụ cộng thêm (nếu cần)' }
] as const;

export type WizardStep = { readonly title: string; readonly description: string };

/** Lịch cutoff (giờ chốt nhận hàng) của Việt An — Google Sheet CS cập nhật; dòng dưới "Tra mã HS" ở khung Tiện ích trang tạo đơn (18/11/2026). */
/** DHL Capability Tool — khách tự kiểm tra mã bưu chính / thành phố / địa chỉ người nhận theo dữ liệu DHL. */
export const MYDHL_ADDRESS_CHECK_URL = 'https://dct.dhl.com/';
export const CUTOFF_SCHEDULE_URL = 'https://docs.google.com/spreadsheets/d/1v6Np46snNrUPqHFS8FZVVCcPZcT9YW6y12je_xqU-iw/edit?gid=0#gid=0';

/** Link "Tra cứu & hỗ trợ" (thay khung Hỗ trợ của Bill Online cũ) — mục mở / gập ở khung Tiện ích trang tạo đơn (03/12/2026, trước là nút menu cạnh tiêu đề). */
export const HELP_LINKS: ReadonlyArray<{ group: string; links: ReadonlyArray<{ label: string; url: string }> }> = [
  // Trang chính thức của hãng tại Việt Nam (kiểm tra 30/09/2026).
  {
    group: 'Phụ phí xăng dầu',
    links: [
      { label: 'DHL', url: 'https://mydhl.express.dhl/vn/vi/important-information/weekly-fuel-surcharge.html' },
      { label: 'Fedex', url: 'https://www.fedex.com/vi-vn/shipping/surcharges.html' },
      { label: 'UPS', url: 'https://www.ups.com/vn/vi/support/shipping-support/shipping-costs-rates/fuel-surcharges' }
    ]
  },
  {
    group: 'Phụ phí cộng thêm của hãng bay',
    links: [
      { label: 'UPS', url: 'https://www.ups.com/vn/vi/support/shipping-support/shipping-costs-rates' },
      { label: 'DHL', url: 'https://mydhl.express.dhl/vn/vi/ship/surcharges.html' },
      { label: 'Fedex', url: 'https://www.fedex.com/vi-vn/shipping/surcharges/other-surcharges.html' },
      { label: 'Điều kiện vận chuyển Fedex', url: 'https://www.fedex.com/vi-vn/conditions-of-carriage.html' }
    ]
  },
  {
    group: 'Kiểm tra vùng sâu vùng xa (VSVX)',
    links: [
      // DHL, UPS: trang phụ phí của hãng (mục vùng sâu vùng xa) — người dùng 03/12/2026 muốn link trang web, không tải file Excel.
      { label: 'DHL', url: 'https://mydhl.express.dhl/vn/vi/ship/surcharges.html' },
      { label: 'Fedex', url: 'https://www.fedex.com/vi-vn/customer-support/faq/invoices-and-payments/fuel-and-other-surcharges/out-of-delivery-pick-up-area-surcharge.html' },
      { label: 'UPS', url: 'https://www.ups.com/vn/vi/support/shipping-support/shipping-costs-rates' }
    ]
  }
];

