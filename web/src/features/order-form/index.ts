/** Mô hình form đơn hàng (schema, hằng số, quy tắc tính cân / invoice / thuế EU, danh mục dịch vụ) — feature nền, chỉ phụ thuộc shared/. */
export { useServiceCatalog, type ServiceCarrier } from './api';
export { BRANCH_ENABLED, DUTY_TERMS_ENABLED, EXPORT_TYPES, MULTI_CATEGORY, PACKAGE_CATEGORY, PACKAGE_ITEM_DESCRIPTION, RULES } from './constants';
export { hasMaxDecimals } from './lib/decimal';
export { EXPORT_OTHER_MAX, OTHER_EXPORT_TYPE, exportTypeFromSaved } from './lib/export-type';
export { copyPreviousPackage, invoicePackageCount, packageGroups, syncPackageItems, writeInvoiceItems } from './lib/package-invoice';
export { applyDocWeightRule, buildDraftPayload, invoiceTotal, lineTotal, packageChargeableWeight, summarizePackages, toNumber, volumetricWeight } from './lib/shipment';
export { OTHER_UNIT, PRESET_UNITS, UNIT_MAX, normalizeUnit, qtyError, unitChoice } from './lib/units';
export { STEP_FIELDS, createOrderSchema, defaultValues, emptyInvoiceItem, emptyPackage } from './schema';
export { sanitizeShipperTaxId } from './lib/shipper-tax-id';
export type { CreateOrderValues, InvoiceItemValues, PackageValues } from './schema';
