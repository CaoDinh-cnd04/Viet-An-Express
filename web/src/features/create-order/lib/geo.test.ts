import { describe, expect, it } from 'vitest';
import { addressQuery, canAutofill, findCountry, normalizePostal, pickedPostalCode, postalOptions, repairCountryText, shouldResetAddress, suggestionFields, type Country, type PostalSuggestion } from './geo';

const countries: Country[] = [
  { code: 'US', name: 'United States', dialCode: '+1' },
  { code: 'VN', name: 'Vietnam', dialCode: '+84' },
  { code: 'GB', name: 'United Kingdom', dialCode: '+44' }
];

describe('repairCountryText', () => {
  const list: Country[] = [...countries, { code: 'CN', name: 'China', dialCode: '+86' }, { code: 'NE', name: 'Niger', dialCode: '+227' }, { code: 'NG', name: 'Nigeria', dialCode: '+234' }];
  it('bỏ chữ bộ gõ dính sau tên nước đã chọn', () => {
    expect(repairCountryText(list, 'United Statesun')).toBe('United States');
    expect(repairCountryText(list, 'Chinachin')).toBe('China');
    expect(repairCountryText(list, 'Nigerianig')).toBe('Nigeria');
  });
  it('tên đúng, chữ đang gõ dở, chữ lạ → không đổi', () => {
    expect(repairCountryText(list, 'China')).toBeNull();
    expect(repairCountryText(list, 'Chi')).toBeNull();
    expect(repairCountryText(list, 'Chinax')).toBeNull();
    expect(repairCountryText(list, '')).toBeNull();
  });
});

describe('findCountry', () => {
  it('khớp tên không phân biệt hoa thường, bỏ khoảng trắng thừa', () => {
    expect(findCountry(countries, 'united  states ')?.dialCode).toBe('+1');
    expect(findCountry(countries, 'VIETNAM')?.code).toBe('VN');
  });
  it('gõ mã ISO 2 ký tự', () => {
    expect(findCountry(countries, 'gb')?.name).toBe('United Kingdom');
  });
  it('tên theo bảng cũ dbo.Countries ("Korea, South") vẫn nhận ra nước', () => {
    const asia: Country[] = [{ code: 'KR', name: 'South Korea', dialCode: '+82' }, { code: 'KP', name: 'North Korea', dialCode: '+850' }];
    expect(findCountry(asia, 'Korea, South')?.code).toBe('KR');
    expect(findCountry(asia, 'Korea, North')?.code).toBe('KP');
    expect(findCountry(asia, 'Korea')).toBeUndefined();
  });
  it('không khớp hoặc trống', () => {
    expect(findCountry(countries, 'United')).toBeUndefined();
    expect(findCountry(countries, '')).toBeUndefined();
  });
});

describe('normalizePostal', () => {
  it('chuẩn hoá và chấp nhận mã hợp lệ', () => {
    expect(normalizePostal(' 94526 ')).toBe('94526');
    expect(normalizePostal('ec1a 1bb')).toBe('EC1A 1BB');
  });
  it('quá ngắn hoặc ký tự lạ thì không tra', () => {
    expect(normalizePostal('12')).toBeNull();
    expect(normalizePostal('94526/..')).toBeNull();
    expect(normalizePostal(undefined)).toBeNull();
  });
});

describe('canAutofill', () => {
  it('ô trống thì điền', () => expect(canAutofill('', undefined)).toBe(true));
  it('giá trị do hệ thống điền trước đó thì được thay', () => expect(canAutofill('Danville', 'Danville')).toBe(true));
  it('khách đã tự gõ thì không ghi đè', () => expect(canAutofill('San Ramon', 'Danville')).toBe(false));
});

describe('shouldResetAddress', () => {
  it('đổi sang nước khác thì xoá', () => expect(shouldResetAddress('US', 'GB')).toBe(true));
  it('vẫn nước cũ, chọn nước lần đầu, hoặc đang gõ dở thì không xoá', () => {
    expect(shouldResetAddress('US', 'US')).toBe(false);
    expect(shouldResetAddress(undefined, 'US')).toBe(false);
    expect(shouldResetAddress('US', undefined)).toBe(false);
  });
});

describe('addressQuery', () => {
  it('gộp khoảng trắng, đủ 3 ký tự mới gợi ý', () => {
    expect(addressQuery('  123   Main ')).toBe('123 Main');
    expect(addressQuery('12')).toBeNull();
    expect(addressQuery(undefined)).toBeNull();
    expect(addressQuery('x'.repeat(121))).toBeNull();
  });
});

describe('suggestionFields', () => {
  it('điền địa chỉ, thành phố, tỉnh, mã bưu chính có trong gợi ý', () => {
    expect(suggestionFields({ label: '123 Main St, Austin', address1: '123 Main St', city: 'Austin', state: 'Texas', postalCode: '78701', countryCode: 'US' }))
      .toEqual([['addr1', '123 Main St'], ['city', 'Austin'], ['state', 'Texas'], ['postal', '78701']]);
  });
  it('gợi ý cấp thành phố không ghi đè ô địa chỉ khách đã gõ', () => {
    expect(suggestionFields({ label: 'Austin, TX', address1: '', city: 'Austin', state: 'Texas', postalCode: null, countryCode: 'US' }))
      .toEqual([['city', 'Austin'], ['state', 'Texas']]);
  });
  it('không ghi đè thành phố / tỉnh / mã bưu chính khách đã có, chỉ điền ô trống', () => {
    expect(suggestionFields(
      { label: 'Ras Al Khor Industrial 3, Dubai', address1: 'Ras Al Khor Industrial 3', city: 'Dubai', state: 'Dubai Emirate', postalCode: '00000', countryCode: 'AE' },
      { city: 'Dubai', state: '', postal: '34530 85864' }
    )).toEqual([['addr1', 'Ras Al Khor Industrial 3'], ['state', 'Dubai Emirate']]);
  });
});

describe('postalOptions', () => {
  it('MX: các khu "khu-thành phố" rồi thành phố, theo từng mã', () => {
    const items: PostalSuggestion[] = [
      { postalCode: '16090', city: 'Xochimilco', state: 'Distrito Federal', area: 'Barrio San Pedro' },
      { postalCode: '16090', city: 'Xochimilco', state: 'Distrito Federal', area: 'Caltongo' },
      { postalCode: '16095', city: 'Xochimilco', state: 'Distrito Federal', area: 'Delegación Política Xochimilco' }
    ];
    expect(postalOptions(items)).toEqual([
      { postalCode: '16090', city: 'Barrio San Pedro-Xochimilco' },
      { postalCode: '16090', city: 'Caltongo-Xochimilco' },
      { postalCode: '16090', city: 'Xochimilco' },
      { postalCode: '16095', city: 'Delegación Política Xochimilco-Xochimilco' },
      { postalCode: '16095', city: 'Xochimilco' }
    ]);
  });

  it('nước không có khu vực → mỗi mã 1 dòng thành phố, xếp tăng dần, bỏ trùng', () => {
    const items: PostalSuggestion[] = [
      { postalCode: '10002', city: 'New York', state: 'New York' },
      { postalCode: '10001', city: 'New York', state: 'New York' },
      { postalCode: '10001', city: 'New York', state: 'New York' }
    ];
    expect(postalOptions(items)).toEqual([
      { postalCode: '10001', city: 'New York' },
      { postalCode: '10002', city: 'New York' }
    ]);
  });
});

describe('pickedPostalCode', () => {
  it('đã gõ mã đầy đủ (Anh / Canada) thì chọn gợi ý phần đầu vẫn giữ mã đầy đủ', () => {
    expect(pickedPostalCode('sw1a 1aa', 'SW1A')).toBe('SW1A 1AA');
    expect(pickedPostalCode('SW1A1AA', 'SW1A')).toBe('SW1A1AA');
    expect(pickedPostalCode('H3Z 2Y7', 'H3Z')).toBe('H3Z 2Y7');
  });

  it('còn lại lấy mã của gợi ý', () => {
    expect(pickedPostalCode('SW1', 'SW1A')).toBe('SW1A');   // đang gõ dở
    expect(pickedPostalCode('1609', '16090')).toBe('16090');
    expect(pickedPostalCode('SW1A', 'SW1A')).toBe('SW1A');
    expect(pickedPostalCode('EC1A 1BB', 'SW1A')).toBe('SW1A'); // mã khác
    expect(pickedPostalCode(undefined, '10001')).toBe('10001');
  });
});