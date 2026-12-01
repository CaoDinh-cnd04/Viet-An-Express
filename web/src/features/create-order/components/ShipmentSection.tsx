import { useEffect, useRef } from 'react';
import { Controller, useFormContext, useWatch } from 'react-hook-form';
import { useI18n } from '@/shared/i18n';
import { FormGrid, SegmentedControl, TextField } from '@/shared/ui';
import { RULES } from '@/features/order-form';
import { useFieldBinder } from '../hooks/useFieldBinder';
import { autoGoodsDescription } from '../lib/goods-description';
import type { CreateOrderValues } from '@/features/order-form';
import styles from './form.module.css';

interface ShipmentSectionProps {
  onShipmentInput: () => void;
  /** Khách tự bấm chọn loại hàng. */
  onTypeChange: () => void;
  /** PACK hiện tại do hệ thống tự chuyển từ chứng từ quá cân. */
  docConverted: boolean;
}

const TYPE_OPTIONS = [
  { value: 'DOC', label: 'Chứng từ (DOC)' },
  { value: 'PACK', label: 'Hàng hóa (PACK)' }
] as const;

export function ShipmentSection({ onShipmentInput, onTypeChange, docConverted }: ShipmentSectionProps) {
  const bind = useFieldBinder();
  const { t } = useI18n();
  const { control, getValues, setValue } = useFormContext<CreateOrderValues>();
  const type = useWatch({ control, name: 'shipment.type' });

  // Mô tả hàng hóa chưa nhập → lấy tên tiếng Anh mặt hàng đầu tiên của invoice (23/11/2026); không khai invoice thì để như cũ.
  const [firstItemEn = '', byVietAn] = useWatch({ control, name: ['invoice.items.0.descEn', 'invoice.byVietAn'] });
  const lastAuto = useRef('');
  useEffect(() => {
    if (type !== 'PACK' || byVietAn) return;
    const next = autoGoodsDescription(getValues('goods.description') ?? '', lastAuto.current, firstItemEn);
    if (next === null) return;
    lastAuto.current = next;
    setValue('goods.description', next, { shouldDirty: true, shouldValidate: !!next });
  }, [type, byVietAn, firstItemEn, getValues, setValue]);

  return (
    // Loại hàng + mô tả (PACK) / số kiện, cân (DOC) — nằm trong khung "Hàng & dịch vụ" (dưới ServiceSection).
    <div className={styles.spaced}>
      <div className={styles.typeRow}>
        <span className={styles.typeLabel}>{t('Loại hàng')} <span className={styles.required}>*</span></span>
        <Controller
          control={control}
          name="shipment.type"
          render={({ field }) => (
            <SegmentedControl ariaLabel="Loại hàng" options={TYPE_OPTIONS} value={field.value} onChange={v => { field.onChange(v); onTypeChange(); }} />
          )}
        />
      </div>
      {type === 'DOC' ? (
        <>
          {/* Chứng từ: chỉ khai số kiện + cân nặng, nội dung mặc định Document như hệ thống cũ. Không ghi chú sẵn (26/11/2026) — quá cân thì
              tự chuyển PACK và hiện thông báo docConverted bên dưới */}
          <FormGrid>
            <TextField label="Số kiện" required type="number" min={1} step={1} suffix={t('kiện')} {...bind('shipment.pieces', { onChange: onShipmentInput })} />
            <TextField label="Cân nặng" required type="number" min={0} step={0.1} suffix="kg" {...bind('shipment.grossWeight', { onChange: onShipmentInput })} />
          </FormGrid>
        </>
      ) : (
        <>
          {/* Hàng hóa: mô tả chi tiết từng loại hàng; số kiện và cân nặng khai theo từng dòng ở "Chi tiết kiện hàng" */}
          <FormGrid>
            <TextField
              label="Mô tả chi tiết hàng hóa"
              required
              wide
              maxLength={RULES.contentMax}
              placeholder="Tiếng Anh, ghi rõ từng loại hàng (vd: Soft dried mango, Cotton T-shirt, Dress)"
              {...bind('goods.description')}
            />
          </FormGrid>
        </>
      )}
      {docConverted && type === 'PACK' && (
        <p className={styles.notice} role="status">
          {t('Tài liệu trên {kg}kg được xem là hàng hóa. Hệ thống đã chuyển sang PACK — vui lòng khai Invoice đầy đủ.', { kg: RULES.docMaxWeightKg })}
        </p>
      )}
    </div>
  );
}
