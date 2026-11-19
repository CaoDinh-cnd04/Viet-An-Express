import { useI18n } from '@/shared/i18n';
import { Button, Icon } from '@/shared/ui';
import { useSectionReset } from '../hooks/useSectionReset';
import type { ResetSection } from '../lib/section-reset';

const LABEL: Record<ResetSection, string> = {
  shipper: 'Làm mới — điền lại người gửi từ hồ sơ',
  service: 'Làm mới — xóa dịch vụ, hub, số tham chiếu, mô tả hàng',
  packages: 'Làm mới — xóa toàn bộ chi tiết kiện hàng',
  invoice: 'Làm mới — xóa toàn bộ invoice'
};

/** Nút "Làm mới" ở góc khung (chỉ icon, như nút làm mới khung người nhận). */
export function ResetButton({ section }: { section: ResetSection }) {
  const { t } = useI18n();
  const { resetSection } = useSectionReset();
  return (
    <Button size="sm" iconOnly onClick={() => resetSection(section)} title={t(LABEL[section])} aria-label={t(LABEL[section])}>
      <Icon name="refresh" size={15} />
    </Button>
  );
}
