import { useState } from 'react';
import { getErrorMessage } from '@/shared/api/http';
import { Button, FileDrop, FormGrid, Notice, TextField, useToast } from '@/shared/ui';
import { openPodFile, useDeletePod, usePod, useReadPod, useSavePod } from '../api';

interface Values {
  bill: string;
  deliveredAt: string;
  receiver: string;
  location: string;
}

const EMPTY: Values = { bill: '', deliveredAt: '', receiver: '', location: '' };

/**
 * Form POD dùng chung: trang "Cập nhật POD" (gõ / đọc số bill từ file) và hộp thoại từ icon trên dòng đơn (`fixedBill` — số bill cố định).
 */
export function PodForm({ fixedBill, onSaved }: { fixedBill?: string; onSaved?: () => void }) {
  const toast = useToast();
  const [file, setFile] = useState<File | null>(null);
  const empty = { ...EMPTY, bill: fixedBill ?? '' };
  const [values, setValues] = useState<Values>(empty);
  const [warning, setWarning] = useState<string | null>(null);
  const bill = values.bill.replace(/\s+/g, '').toUpperCase();
  const pod = usePod(bill, bill.length >= 5);
  const read = useReadPod();
  const save = useSavePod(bill);
  const remove = useDeletePod(bill);
  const saved = pod.data ?? null;
  const set = (key: keyof Values, value: string) => setValues(v => ({ ...v, [key]: value }));

  const reset = () => {
    setFile(null);
    setValues(empty);
    setWarning(null);
  };

  const pick = (f: File) => {
    setFile(f);
    setWarning(null);
    read.mutate(f, {
      onSuccess: r => {
        setValues(v => ({
          bill: fixedBill ?? r.bill ?? v.bill,
          deliveredAt: r.deliveredAt ?? v.deliveredAt,
          receiver: r.receiver ?? v.receiver,
          location: r.location ?? v.location
        }));
        const notes = [
          !r.bill && !fixedBill ? 'Không đọc được số bill — nhập tay' : null,
          fixedBill && r.bill && r.bill.toUpperCase() !== fixedBill.toUpperCase() ? `File ghi bill ${r.bill}, không phải ${fixedBill} — kiểm tra lại file` : null,
          !r.delivered ? 'File không ghi trạng thái đã giao' : null,
          !r.deliveredAt || !r.receiver ? 'Chưa đọc được đủ giờ giao / người nhận — nhập tay các ô còn trống' : null
        ].filter(Boolean);
        setWarning(notes.length ? notes.join('. ') : null);
      },
      onError: e => toast.show(getErrorMessage(e, 'Không đọc được file POD'), 'error')
    });
  };

  const submit = () => save.mutate({ file, deliveredAt: values.deliveredAt, receiver: values.receiver, location: values.location }, {
    onSuccess: r => {
      if (r.cmsUpdated === false) toast.show(`Đã lưu POD bill ${r.bill} trên portal nhưng chưa ghi được vào hành trình CMS — báo IT kiểm tra`, 'error');
      else toast.show(`Đã lưu POD bill ${r.bill} — hành trình portal và CMS đã cập nhật`, 'success');
      reset();
      onSaved?.();
    },
    onError: e => toast.show(getErrorMessage(e, 'Không lưu được POD'), 'error')
  });

  const drop = () => remove.mutate(undefined, {
    onSuccess: () => toast.show(`Đã xóa POD bill ${bill}`, 'success'),
    onError: e => toast.show(getErrorMessage(e, 'Không xóa được POD'), 'error')
  });

  const busy = read.isPending || save.isPending || remove.isPending;
  const canSave = bill.length > 0 && !!values.deliveredAt && !!values.receiver.trim() && (!!file || !!saved);

  return (
    <>
        <FileDrop accept="application/pdf,.pdf" onFile={pick} disabled={busy}
          title={file ? file.name : 'Kéo & thả file POD (PDF) vào đây hoặc bấm để chọn'}
          hint={read.isPending ? 'Đang đọc file…' : 'Tối đa 10 MB'} />
        {warning && <Notice tone="warning">{warning}</Notice>}
        {saved && (
          <Notice tone="info">
            Bill {saved.bill} đã có POD: giao {saved.deliveredAt.replace('T', ' ')}, người nhận {saved.receiver}
            {saved.uploadedBy ? ` (${saved.uploadedBy} tải lên)` : ''}. Lưu lần nữa sẽ thay POD cũ.{' '}
            <Button size="sm" variant="ghost" onClick={() => void openPodFile(saved.bill).catch(e => toast.show(getErrorMessage(e), 'error'))}>Xem file</Button>
            <Button size="sm" variant="danger" disabled={busy} onClick={drop}>Xóa POD</Button>
          </Notice>
        )}
        <FormGrid>
          <TextField label="Số bill" required value={values.bill} maxLength={50} readOnly={!!fixedBill} onChange={e => set('bill', e.target.value)} />
          <TextField label="Giờ giao (giờ nơi nhận)" required type="datetime-local" value={values.deliveredAt}
            onChange={e => set('deliveredAt', e.target.value)} />
          <TextField label="Người ký nhận" required value={values.receiver} maxLength={150} onChange={e => set('receiver', e.target.value)} />
          <TextField label="Nơi giao" value={values.location} maxLength={150} onChange={e => set('location', e.target.value)} />
        </FormGrid>
        <div>
          <Button variant="primary" disabled={busy || !canSave} onClick={submit}>{save.isPending ? 'Đang lưu…' : 'Lưu'}</Button>{' '}
          <Button disabled={busy} onClick={reset}>Làm mới</Button>
        </div>
    </>
  );
}
