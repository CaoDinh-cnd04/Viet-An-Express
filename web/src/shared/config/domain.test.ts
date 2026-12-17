import { describe, expect, it } from 'vitest';
import { CARRIER_HUBS, CARRIERS, carriersFor, defaultHub, hubCountries, hubCurrency, hubLabel, hubOptions, hubsFor, stateRequired, toServiceCatalog, vaTrackingLink } from './domain';

describe('hãng / hub', () => {
  it('đủ 8 hãng theo hệ thống cũ, giá trị hub dạng "Hãng - Hub"', () => {
    expect(CARRIERS).toEqual(['Aramex', 'DHL', 'Fedex', 'UPS', 'Chuyên tuyến', 'Ủy quyền Việt An', 'Ecommerce', 'SEA']);
    expect(CARRIER_HUBS.Fedex).toContain('Fedex - SIN 3 (FICP)');
    expect(CARRIER_HUBS['Chuyên tuyến']).toContain('Chuyên tuyến - Singapore');
  });

  it('nhãn chỉ hiện tên hub, kể cả hub có dấu gạch', () => {
    expect(hubLabel('Chuyên tuyến - USA - Sea')).toBe('USA - Sea');
    expect(hubLabel('DHL - SIN VIP')).toBe('SIN VIP');
    expect(hubOptions('Ecommerce')).toEqual([
      { value: 'Ecommerce - SING POST', label: 'SING POST' },
      { value: 'Ecommerce - Việt An', label: 'Việt An' }
    ]);
    expect(hubOptions('Không có')).toEqual([]);
  });

  it('đổi hãng: 1 hub thì chọn luôn, nhiều hub thì để khách chọn', () => {
    expect(defaultHub('Aramex')).toBe('Aramex - Dubai');
    expect(defaultHub('Ủy quyền Việt An')).toBe('Ủy quyền Việt An - Tự chọn');
    expect(defaultHub('DHL')).toBe('');
  });
});

describe('hub theo nước đến (bảng CS điền + nước hãng không phục vụ)', () => {
  it('chuyên tuyến chỉ hiện hub đúng nước, hub VA đi mọi nước', () => {
    expect(hubsFor('Chuyên tuyến', 'AU')).toEqual([
      'Chuyên tuyến - AU_AuPost', 'Chuyên tuyến - AU_Toll (T.Phẩm/M.Phẩm)', 'Chuyên tuyến - AU_Toll Vip (Hàng thường)', 'Chuyên tuyến - VA'
    ]);
    expect(hubsFor('Chuyên tuyến', 'de')).toEqual(['Chuyên tuyến - EU', 'Chuyên tuyến - VA']);
    expect(hubsFor('Chuyên tuyến', 'BR')).toEqual(['Chuyên tuyến - VA']);
  });

  it('hub mới chưa khai: lấy nước theo hub cùng tên gốc (bỏ phần trong ngoặc); không khớp thì đi mọi nước', () => {
    expect(hubCountries('Chuyên tuyến', 'UK (Express)')).toEqual(['GB']);
    expect(hubCountries('Chuyên tuyến', 'singapore  (Hàng nhẹ)')).toEqual(['SG']);
    expect(hubCountries('Chuyên tuyến', 'Mexico (Mới)')).toBe('*');
    expect(hubCountries('DHL', 'UK (Express)')).toBe('*'); // không mượn bảng của hãng khác
    const catalog = { 'Chuyên tuyến': ['Chuyên tuyến - UK', 'Chuyên tuyến - UK (Express)', 'Chuyên tuyến - Mexico (Mới)'] };
    expect(hubsFor('Chuyên tuyến', 'GB', catalog)).toEqual(['Chuyên tuyến - UK', 'Chuyên tuyến - UK (Express)', 'Chuyên tuyến - Mexico (Mới)']);
    expect(hubsFor('Chuyên tuyến', 'US', catalog)).toEqual(['Chuyên tuyến - Mexico (Mới)']);
  });

  it('Singapore (Tiết Kiệm) chỉ hiện khi nước đến là Singapore', () => {
    expect(hubsFor('Chuyên tuyến', 'SG')).toContain('Chuyên tuyến - Singapore (Tiết Kiệm)');
    expect(hubsFor('Chuyên tuyến', 'US')).not.toContain('Chuyên tuyến - Singapore (Tiết Kiệm)');
  });

  it('UPS Dubai / Aramex Dubai theo danh sách nước; hãng đi mọi nước vẫn ẩn nước không phục vụ', () => {
    expect(hubsFor('UPS', 'DE')).toContain('UPS - Dubai');
    expect(hubsFor('UPS', 'US')).not.toContain('UPS - Dubai');
    expect(hubsFor('Aramex', 'NG')).toEqual(['Aramex - Dubai']);
    expect(hubsFor('Aramex', 'US')).toEqual([]);
    expect(hubsFor('DHL', 'US')).toEqual(CARRIER_HUBS.DHL);
    expect(hubsFor('DHL', 'TJ')).toEqual([]);   // DHL không phục vụ Tajikistan
    expect(carriersFor('RU')).not.toContain('Fedex'); // Fedex tạm ngưng Nga
    expect(carriersFor('KH')).not.toContain('UPS');   // UPS đình chỉ Campuchia
    expect(carriersFor('KH')).toContain('DHL');
  });

  it('chưa biết mã nước thì không lọc; chỉ còn 1 hub thì chọn sẵn', () => {
    expect(hubsFor('Chuyên tuyến', undefined)).toEqual(CARRIER_HUBS['Chuyên tuyến']);
    expect(defaultHub('SEA', 'AU')).toBe('SEA - Australia');
    expect(hubOptions('Chuyên tuyến', 'JP').map(o => o.label)).toEqual(['Japan', 'VA']);
  });
});

describe('Tỉnh / bang bắt buộc', () => {
  it('Mỹ, Canada, Úc — theo mã nước, thiếu mã thì theo tên', () => {
    expect(stateRequired('United States', 'US')).toBe(true);
    expect(stateRequired('', 'ca')).toBe(true);
    expect(stateRequired('Australia')).toBe(true);
    expect(stateRequired('Singapore', 'SG')).toBe(false);
    expect(stateRequired('Germany')).toBe(false);
  });
});

describe('danh mục dịch vụ từ bảng hệ thống cũ (GET /services/hubs)', () => {
  const catalog = toServiceCatalog([
    { carrier: 'DHL', hubs: [{ name: 'SIN VIP' }, { name: 'Singapore' }] },
    { carrier: 'Chuyên tuyến', hubs: [{ name: 'USA - Sea' }] }
  ]);

  it('đổi sang "Hãng - Hub", giữ thứ tự hãng của danh mục', () => {
    expect(catalog).toEqual({ DHL: ['DHL - SIN VIP', 'DHL - Singapore'], 'Chuyên tuyến': ['Chuyên tuyến - USA - Sea'] });
    expect(carriersFor(undefined, catalog)).toEqual(['DHL', 'Chuyên tuyến']);
    expect(hubOptions('Chuyên tuyến', undefined, catalog)).toEqual([{ value: 'Chuyên tuyến - USA - Sea', label: 'USA - Sea' }]);
    expect(defaultHub('Chuyên tuyến', undefined, catalog)).toBe('Chuyên tuyến - USA - Sea');
  });

  it('chưa đọc được danh mục (rỗng / lỗi) thì dùng danh sách dự phòng', () => {
    expect(toServiceCatalog([])).toBe(CARRIER_HUBS);
    expect(toServiceCatalog(undefined)).toBe(CARRIER_HUBS);
  });
});

describe('link VA Track', () => {
  it('trỏ về trang /tracking của portal, không còn trang cũ TrackingResult.aspx', () => {
    expect(vaTrackingLink('6188712', 'https://beta.vietanexpress.com.vn')).toBe('https://beta.vietanexpress.com.vn/tracking/6188712');
    expect(vaTrackingLink(' 6188712 ', 'https://portal.test')).toBe('https://portal.test/tracking/6188712');
    expect(vaTrackingLink('{MA_BILL}', 'https://portal.test')).toBe('https://portal.test/tracking/%7BMA_BILL%7D');
  });
});

describe('hubCurrency', () => {
  it('Chuyên tuyến Singapore (kể cả biến thể trong ngoặc) khai invoice bằng SGD', () => {
    expect(hubCurrency('Chuyên tuyến - Singapore')).toBe('SGD');
    expect(hubCurrency('Chuyên tuyến - Singapore (Tiết Kiệm)')).toBe('SGD');
    expect(hubCurrency('Chuyên tuyến - Sin (Đông Lạnh)')).toBe('SGD');
  });

  it('Chuyên tuyến Úc khai AUD, EU khai EUR', () => {
    expect(hubCurrency('Chuyên tuyến - AU_AuPost')).toBe('AUD');
    expect(hubCurrency('Chuyên tuyến - AU_Toll (T.Phẩm/M.Phẩm)')).toBe('AUD');
    expect(hubCurrency('Chuyên tuyến - AU_Toll Vip (Hàng thường)')).toBe('AUD');
    expect(hubCurrency('Chuyên tuyến - EU')).toBe('EUR');
    expect(hubCurrency('Chuyên tuyến - UK')).toBe('GBP');
    expect(hubCurrency('Chuyên tuyến - UK (Express)')).toBe('GBP');
  });

  it('hub khác không bắt tiền tệ', () => {
    expect(hubCurrency('DHL - Singapore')).toBeNull();
    expect(hubCurrency(undefined)).toBeNull();
  });
});
