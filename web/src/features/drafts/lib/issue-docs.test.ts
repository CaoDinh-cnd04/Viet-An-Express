import { describe, expect, it } from 'vitest';
import { issueDocs, issueDocsMany } from './issue-docs';

describe('issueDocs', () => {
  it('nháp đã khai dòng hàng invoice → in bill A4, invoice, nhãn A6', () =>
    expect(issueDocs({ invoice: { items: [{ descEn: 'Clothes', descVi: '' }] } })).toEqual(['bill-a4', 'invoice', 'label-a6']));
  it('nháp chưa khai invoice (dòng trống của form / không có dòng) → bỏ invoice', () => {
    expect(issueDocs({ invoice: { items: [{ descEn: ' ', descVi: '' }] } })).toEqual(['bill-a4', 'label-a6']);
    expect(issueDocs({})).toEqual(['bill-a4', 'label-a6']);
    expect(issueDocs(null)).toEqual(['bill-a4', 'label-a6']);
  });
});

describe('issueDocsMany', () => {
  const declared = { invoice: { items: [{ descEn: 'Clothes', descVi: '' }] } };
  it('có 1 nháp đã khai invoice → in cả invoice', () =>
    expect(issueDocsMany([{}, declared])).toEqual(['bill-a4', 'invoice', 'label-a6']));
  it('không nháp nào khai invoice → bỏ invoice', () =>
    expect(issueDocsMany([{}, null])).toEqual(['bill-a4', 'label-a6']));
});
