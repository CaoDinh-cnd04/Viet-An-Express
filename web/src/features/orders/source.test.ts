import { describe, expect, it } from 'vitest';
import { orderDetailPath, ordersApiBase, ordersListPath } from './source';

describe('ordersApiBase', () => {
  it('đơn của tôi gọi /orders, Đơn các khách hàng gọi /vietan/orders', () => {
    expect(ordersApiBase('mine')).toBe('/orders');
    expect(ordersApiBase('managed')).toBe('/vietan/orders');
  });

  it('mục Đơn đã xóa gọi {gốc}/deleted', () => {
    expect(ordersListPath('mine', false)).toBe('/orders');
    expect(ordersListPath('mine', true)).toBe('/orders/deleted');
    expect(ordersListPath('managed', true)).toBe('/vietan/orders/deleted');
    expect(orderDetailPath('mine', false, '6900001')).toBe('/orders/6900001');
    expect(orderDetailPath('managed', true, 'A/B')).toBe('/vietan/orders/deleted/A%2FB');
  });
});
