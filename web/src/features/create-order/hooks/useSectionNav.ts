import { useDeferredValue, useMemo } from 'react';
import { useWatch, type UseFormReturn } from 'react-hook-form';
import type { CreateOrderValues } from '@/features/order-form';
import { WIZARD_STEPS, WIZARD_STEPS_DOC } from '../constants';
import { stepSections } from '../lib/order-sections';
import { scrollToId } from '../lib/scroll';
import { stepProgress } from '../lib/step-progress';
import { useActiveSection } from './useActiveSection';

/**
 * Mục lục của trang tạo đơn (1 trang — đã bỏ chế độ Từng bước 11/11/2026): mọi khung hiện cùng lúc, bấm tên phần để cuộn tới;
 * phần "đang xem" = phần chứa khung đang cuộn tới; phần còn thiếu thông tin đánh dấu "Còn thiếu".
 */
export function useSectionNav(form: UseFormReturn<CreateOrderValues>) {
  // Chứng từ (DOC): chỉ khai nội dung — không có bảng kiện và Invoice (2 phần); hàng hoá (PACK): 3 phần.
  const isPack = useWatch({ control: form.control, name: 'shipment.type' }) === 'PACK';
  const steps = isPack ? WIZARD_STEPS : WIZARD_STEPS_DOC;
  const sections = stepSections(isPack);
  const activeSection = useActiveSection(sections.flat().map(sec => sec.id));
  const viewingStep = Math.max(0, sections.findIndex(list => list.some(sec => sec.id === activeSection)));
  // Phần nào đã điền đủ (kiểm tra theo schema, trễ 1 nhịp để gõ không bị khựng)
  const watched = useDeferredValue(useWatch({ control: form.control }) as CreateOrderValues);
  const completed = useMemo(() => stepProgress(watched, steps.length), [watched, steps.length]);

  return {
    isPack,
    steps,
    sections,
    activeSection,
    /** Phần tô sáng trên mục lục. */
    highlighted: viewingStep,
    completed,
    selectStep: (i: number) => scrollToId(sections[i]![0]!.id),
    selectSection: (id: string) => scrollToId(id)
  };
}
