/** File mẫu — Mau_Excel_Tao_Don.xlsx mẫu gọn 20/11/2026 (27 cột, dòng cùng STT = 1 đơn) (sheet DATA + VÍ DỤ + HƯỚNG DẪN), khớp backend Import/ExcelOrderParser.cs. */
export const IMPORT_TEMPLATE_URL = '/templates/Mau_Excel_Tao_Don.xlsx';

/** Khớp giới hạn backend (ImportOrdersCommand). */
export const IMPORT_LIMITS = { maxRows: 100, maxMb: 5, maxProducts: 50, addressMax: 30, descriptionMax: 150, shipperAddressMax: 500 } as const;

export interface GuideColumn {
  name: string;
  description: string;
  required?: boolean;
}

export interface GuideSection {
  title: string;
  columns: readonly GuideColumn[];
  note?: string;
}

/** Các bước tạo đơn từ Excel (phần hướng dẫn cuối trang). */
export const IMPORT_STEPS: readonly string[] = [
  'Tải file mẫu Excel.',
  'Điền mỗi đơn 1 dòng (cột tiêu đề xanh là bắt buộc); đơn nhiều kiện / mặt hàng thêm dòng cùng STT.',
  'Tải file lên.',
  'Xem kết quả kiểm tra, sửa dòng lỗi (nếu có).',
  'Bấm "Tạo đơn" — đơn được cấp số vận đơn và có trong "Đơn hàng của tôi".'
];

/** Bảng hướng dẫn cột — mẫu gọn 20/11/2026 (27 cột + Service / HUB 26/11/2026, sheet "HƯỚNG DẪN" của file mẫu). */
export const IMPORT_GUIDE: readonly GuideSection[] = [
  {
    title: '1. Đơn và người nhận',
    columns: [
      { name: 'STT', description: 'Số thứ tự đơn — đơn nhiều kiện / nhiều mặt hàng: thêm dòng ngay dưới, ghi cùng STT', required: true },
      { name: 'Ref_No', description: 'Mã đơn của shop (nếu có) — trùng đơn cũ thì cảnh báo' },
      { name: 'Cnee_country_Code', description: 'Mã nước đến 2 ký tự, ví dụ: US, AU, SG', required: true },
      { name: 'Cnee_company', description: 'Tên công ty hoặc người nhận', required: true },
      { name: 'Cnee_contact_name', description: 'Tên người nhận hàng', required: true },
      { name: 'Cnee_Tel', description: 'Số điện thoại người nhận', required: true },
      { name: 'Cnee_Postalcode', description: 'Mã bưu chính (ZIP / postal code)' },
      { name: 'Cnee_City', description: 'Tên thành phố', required: true },
      { name: 'Cnee_State', description: 'Bang / tỉnh — bắt buộc với Mỹ, Canada, Úc' },
      { name: 'Add1', description: 'Địa chỉ dòng 1 — tối đa 30 ký tự', required: true },
      { name: 'Add2', description: 'Địa chỉ dòng 2 — tối đa 30 ký tự', required: true },
      { name: 'Service · HUB', description: 'Dịch vụ và hub của đơn, đúng tên như ô chọn trên trang (vd Chuyên tuyến · USA) — trống thì theo ô chọn trên trang' }
    ],
    note: 'Người gửi lấy theo hồ sơ khách đang đăng nhập. Dịch vụ / hub chọn ở đầu trang áp cho cả file; mỗi đơn phải có dịch vụ / hub.'
  },
  {
    title: '2. Hàng và kiện',
    columns: [
      { name: 'Type', description: 'Loại hàng: P = hàng hoá, D = chứng từ. Chứng từ trên 2 kg tự chuyển thành hàng hoá', required: true },
      { name: 'Description', description: 'Mô tả hàng hoá chính, tối đa 150 ký tự', required: true },
      { name: 'Qty_Pack', description: 'Số kiện cùng kích thước', required: true },
      { name: 'L · W · H', description: 'Dài · rộng · cao của 1 kiện (cm) — bắt buộc với hàng hoá' },
      { name: 'GW', description: 'TỔNG cân (kg) các kiện ở dòng đó — vd 2 thùng mỗi thùng 5 kg thì ghi 10', required: true }
    ],
    note: 'Kiện khác kích thước: thêm dòng cùng STT, chỉ điền Qty_Pack, L, W, H, GW. Loại kiện mặc định CARTON.'
  },
  {
    title: '3. Invoice (hàng hoá cần ít nhất 1 mặt hàng)',
    columns: [
      { name: 'Product_en', description: 'Tên hàng bằng tiếng Anh' },
      { name: 'Qty', description: 'Số lượng (đơn vị mặc định PCS)' },
      { name: 'Unit_Price', description: 'Đơn giá mỗi đơn vị, tối đa 2 số lẻ' },
      { name: 'Product_vn · HS_Code', description: 'Tên tiếng Việt, mã HS 6 / 8 / 10 số — không bắt buộc' },
      { name: 'Cnee_Email · Cnee_TaxID · Cnee_IOSS · Cnee_EORI', description: 'Email, mã số thuế người nhận, IOSS / EORI (nước EU) — không bắt buộc' }
    ],
    note: 'Nhiều mặt hàng: thêm dòng cùng STT. Tiền tệ USD, hình thức xuất khẩu GIFT, xuất xứ VN. Sheet "VÍ DỤ" trong file có 2 đơn mẫu; file mẫu cũ vẫn dùng được.'
  }
];
