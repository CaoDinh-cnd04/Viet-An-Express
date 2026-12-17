/** Hằng số của mô hình form đơn hàng (dùng chung cho tạo đơn, đơn nháp, kiểm tra form). */

/** Giá trị "nhóm hàng" đặc biệt: kiện gồm nhiều nhóm → khai bảng phân loại. */
export const MULTI_CATEGORY = 'Nhiều loại hàng';

/**
 * Cột "Mô tả mặt hàng" của bảng kiện (nhập khi chọn "Nhiều loại hàng") — tạm ẩn (02/11/2026, người dùng yêu cầu):
 * ẩn cột và không bắt buộc nhập. Bật lại: đổi thành true.
 */
export const PACKAGE_ITEM_DESCRIPTION = false;

/**
 * Cột "Nhóm hàng hóa" của bảng kiện (dbo.NhomHangHoa) — tạm ẩn (16/11/2026, người dùng: hiện chưa cần):
 * ẩn cột và không bắt buộc chọn; dòng kiện gửi nhóm trống (nháp / đơn cũ có nhóm vẫn giữ). Bật lại: đổi thành true.
 */
export const PACKAGE_CATEGORY = false;

/**
 * Hình thức chịu thuế DDU / DDP (ô ở Invoice + dịch vụ thêm "Đóng thuế hộ (DDP)") — MaVanDon không có cột lưu,
 * chỉ gửi kèm lệnh in lúc tạo đơn để in lên invoice. 17/11/2026 tạm ẩn, 18/11/2026 người dùng cho hiện lại.
 * Ẩn: đổi thành false (ẩn ô, ẩn dịch vụ, không bắt chọn, không in lên invoice).
 */
export const DUTY_TERMS_ENABLED = true;

/**
 * Bắt buộc ô MST / CCCD người gửi với hàng hóa (PACK) — Thông tư 142/2026/TT-BTC; chứng từ (DOC) không cần.
 * 16/12/2026 chờ quản lý / CS chốt: tạm false (không bắt nhập, chỉ kiểm tra định dạng khi có nhập).
 */
export const SHIPPER_TAX_ID_REQUIRED = false;

/** Ô Chi nhánh gửi ở form tạo đơn (23/11/2026 ẩn tạm). Tắt thì không hiện, không bắt chọn — chi nhánh không có cột lưu ở MaVanDon. */
export const BRANCH_ENABLED = false;

/** Hình thức xuất khẩu — lưu mã vào MaVanDon.Ly_Do_Xuat_Hang (dữ liệu cũ: GIFT, SAMPLE). */
export const EXPORT_TYPES = [
  { value: 'GIFT', label: 'gift (no commercial value)' },
  { value: 'SAMPLE', label: 'sample' },
  { value: 'OTHER', label: 'khác' }
] as const;

/** Quy tắc nghiệp vụ (xem CLAUDE.md §4). */
export const RULES = {
  /** Chứng từ nặng hơn mức này tự chuyển sang hàng hóa (DocToPackRule). */
  docMaxWeightKg: 2,
  /** Hệ số quy đổi thể tích: D×R×C / divisor. */
  volumetricDivisor: 5000,
  /** Đơn giá invoice: tối đa 2 chữ số sau dấu chấm (chuẩn khai báo quốc tế). */
  priceDecimals: 2,
  /** Địa chỉ lấy hàng — độ dài cột dbo.MaVanDon (SenderAddress, nvarchar 500); 09/12/2026 bỏ mức 60. */
  shipperAddressMax: 500,
  /** Mô tả tổng quan hàng hóa (content) — độ dài cột dbo.MaVanDon.Ten_hang. */
  contentMax: 150,
  /** Tên shipper gốc (FWD) — độ dài cột dbo.MaVanDon.Ten_Khach_Cua_FWD. */
  originalShipperMax: 150,
  /** Người liên hệ (gửi / nhận) — độ dài cột dbo.MaVanDon.SenderContactName / ConsigneeContactName (nvarchar 100). */
  contactMax: 100,
  /** Tên nhóm hàng — độ dài cột dbo.NhomHangHoa.Ten_Nhom. */
  categoryNameMax: 150,
  receiverAddressMax: 30,
  /** Địa chỉ 3: không giới hạn 30 như địa chỉ 1 / 2, chỉ chặn ở độ dài cột ConsigneeAddress3 (nvarchar 250) trong dbo.MaVanDon. */
  receiverAddress3Max: 250
} as const;
