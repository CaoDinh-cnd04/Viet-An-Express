import { useRef, useState, type ClipboardEvent, type KeyboardEvent } from 'react';
import { useCopyToClipboard } from '@/shared/lib/useCopyToClipboard';
import { Icon } from '@/shared/ui';
import { useI18n } from '@/shared/i18n';
import { cx } from '@/shared/lib/cx';
import { SEARCH_FIELDS } from '../constants';
import { addTags, billsBySpace, MAX_TERMS, pastedValues, TAG_SEPARATOR, tagsText, tokenize, type SearchTag } from '../lib/multi-filter';
import { useOrdersSource } from '../source';
import type { OrderSearchField } from '../types';
import styles from './TagSearch.module.css';

interface TagSearchProps {
  tags: readonly SearchTag[];
  onTagsChange: (tags: SearchTag[]) => void;
  /** Trường áp dụng cho thẻ sắp tạo. */
  field: OrderSearchField;
  onFieldChange: (field: OrderSearchField) => void;
}

/** Nhãn ngắn trên thẻ (trường "Tất cả" không ghi nhãn). */
const TAG_LABEL: Record<OrderSearchField, string> = {
  all: '',
  cnee: 'Người nhận',
  bill: 'Bill',
  ref: 'Ref',
  ct: 'Nước đến',
  svc: 'Dịch vụ',
  kh: 'Khách'
};

/**
 * Ô tìm dạng thẻ: gõ từ khóa rồi bấm dấu phẩy hoặc Enter → thành thẻ có nút ×. Không phân biệt hoa / thường.
 * - Mỗi thẻ nhớ trường đang chọn lúc tạo (Người nhận, Nước đến…).
 * - Từ khóa được có dấu cách (vd tên người nhận "HONG AN DUONG"); riêng mã bill (trường Bill, hoặc "Tất cả" khi gõ mã có số) thì dấu cách chốt thẻ như dấu phẩy.
 * - Dán cả cột từ Excel: mỗi dòng 1 thẻ. Backspace ở ô trống xóa thẻ cuối.
 * - Chép lại (11/11/2026): bôi đen các thẻ rồi Ctrl+C, hoặc ô trống bấm Ctrl+A (chọn hết thẻ) rồi Ctrl+C, hoặc nút chép —
 *   mỗi từ khóa 1 dòng. Đang chọn hết mà bấm Delete / Backspace thì xóa hết.
 */
export function TagSearch({ tags, onTagsChange, field, onFieldChange }: TagSearchProps) {
  const { t } = useI18n();
  const [text, setText] = useState('');
  const input = useRef<HTMLInputElement>(null);
  const managed = useOrdersSource() === 'managed';
  const fields = SEARCH_FIELDS.filter(f => managed || !f.managedOnly);
  const copy = useCopyToClipboard();
  // Ctrl+A ở ô trống: chọn hết thẻ (tô đậm) — Ctrl+C chép, Delete / Backspace xóa hết, phím khác bỏ chọn.
  const [allSelected, setAllSelected] = useState(false);

  const commit = (raw: string) => {
    // "6900021 6900020" (Enter / rời ô) → 2 thẻ, không phải 1 thẻ dài.
    const values = billsBySpace(field, raw) ?? tokenize(raw);
    setText('');
    if (values.length) onTagsChange(addTags(tags, field, values));
  };

  const remove = (i: number) => {
    onTagsChange(tags.filter((_, j) => j !== i));
    input.current?.focus();
  };

  const onInput = (value: string) => {
    // Gõ dấu phẩy (kể cả bàn phím điện thoại) → chốt thẻ. Dấu cách sau mã bill cũng chốt (trường Bill / "Tất cả", 17/11/2026).
    const last = value.slice(-1);
    const bills = last === ' ' ? billsBySpace(field, value) : null;
    if (bills) {
      setText('');
      onTagsChange(addTags(tags, field, bills));
    } else if (TAG_SEPARATOR.test(last)) commit(value);
    else setText(value);
  };

  const onKeyDown = (e: KeyboardEvent<HTMLInputElement>) => {
    const mod = e.ctrlKey || e.metaKey;
    if (!text && tags.length && mod && e.key.toLowerCase() === 'a') {
      e.preventDefault();
      setAllSelected(true);
      return;
    }
    if (allSelected && mod && e.key.toLowerCase() === 'c') {
      e.preventDefault();
      void copy(tagsText(tags), t('Đã chép {n} từ khóa', { n: tags.length }));
      return;
    }
    if (allSelected && (e.key === 'Delete' || e.key === 'Backspace')) {
      e.preventDefault();
      setAllSelected(false);
      onTagsChange([]);
      return;
    }
    if (allSelected && !mod) setAllSelected(false);
    if (e.key === 'Enter') {
      e.preventDefault();
      commit(text);
    } else if (e.key === 'Backspace' && !text && tags.length) {
      remove(tags.length - 1);
    } else if (e.key === 'Escape') {
      setText('');
    }
  };

  // Bôi đen bằng chuột các thẻ rồi Ctrl+C: chép đúng các từ khóa nằm trong vùng bôi đen, mỗi từ 1 dòng (không kèm nhãn / dấu ×).
  const onCopy = (e: ClipboardEvent<HTMLDivElement>) => {
    const sel = window.getSelection();
    if (!sel || sel.isCollapsed || document.activeElement === input.current && !allSelected) return;
    const picked = [...e.currentTarget.querySelectorAll<HTMLElement>('[data-tag-index]')]
      .filter(el => sel.containsNode(el, true))
      .map(el => tags[Number(el.dataset.tagIndex)]!)
      .filter(Boolean);
    if (!picked.length) return;
    e.preventDefault();
    e.clipboardData.setData('text/plain', tagsText(picked));
  };

  const onPaste = (e: ClipboardEvent<HTMLInputElement>) => {
    const pasted = e.clipboardData.getData('text');
    // Dán 1 dòng nhiều mã bill cách nhau dấu cách ("6900021 6900020") → mỗi mã 1 thẻ.
    const lines = pastedValues(pasted);
    const bills = lines ? null : /\s/.test(pasted.trim()) ? billsBySpace(field, `${text} ${pasted}`) : null;
    const values = lines ?? bills;
    if (!values) return;
    e.preventDefault();
    if (bills) setText(''); // chữ đang gõ đã gộp vào các mã
    onTagsChange(addTags(tags, field, values));
  };

  return (
    <div className={styles.wrap}>
      <div className={styles.group}>
        <select aria-label={t('Trường tìm kiếm')} className={styles.field} value={field} onChange={e => onFieldChange(e.target.value as OrderSearchField)}>
          {fields.map(f => (
            <option key={f.value} value={f.value}>
              {t(f.label)}
            </option>
          ))}
        </select>
        {/* Bấm vào khung → vào ô gõ; vừa kéo chuột bôi đen thẻ thì không, để giữ vùng chọn cho Ctrl+C. */}
        <div className={styles.box} onCopy={onCopy}
          onClick={() => { if (window.getSelection()?.isCollapsed !== false) input.current?.focus(); }}>
          {tags.map((tag, i) => (
            <span key={`${tag.field}:${tag.value}`} className={cx(styles.tag, allSelected && styles.tagSelected)} data-field={tag.field} data-tag-index={i}>
              {TAG_LABEL[tag.field] && <span className={styles.tagField}>{t(TAG_LABEL[tag.field])}:</span>}
              <span className={styles.tagValue}>{tag.value}</span>
              <button type="button" className={styles.tagRemove} aria-label={t('Bỏ từ khóa {value}', { value: tag.value })} onClick={() => remove(i)}>
                ×
              </button>
            </span>
          ))}
          <input
            ref={input}
            id="order-search"
            className={styles.input}
            placeholder={tags.length ? t('Thêm từ khóa…') : field === 'bill' || field === 'all' ? t('Gõ số bill rồi bấm dấu cách, dấu phẩy (,) hoặc Enter') : t('Gõ từ khóa rồi bấm dấu phẩy (,) hoặc Enter')}
            value={text}
            onChange={e => onInput(e.target.value)}
            onKeyDown={onKeyDown}
            onPaste={onPaste}
            onBlur={() => { commit(text); setAllSelected(false); }}
            disabled={tags.length >= MAX_TERMS}
          />
        </div>
        {tags.length > 0 && (
          <button type="button" className={styles.copyAll} onClick={() => void copy(tagsText(tags), t('Đã chép {n} từ khóa', { n: tags.length }))}
            title={t('Chép tất cả từ khóa (mỗi từ 1 dòng)')} aria-label={t('Chép tất cả từ khóa (mỗi từ 1 dòng)')}>
            <Icon name="copy" size={14} />
          </button>
        )}
        {tags.length > 0 && (
          <button type="button" className={styles.clearAll} onClick={() => onTagsChange([])}>
            {t('Xóa hết')}
          </button>
        )}
      </div>
    </div>
  );
}
