import { useId, useRef, useState, type KeyboardEvent } from 'react';
import { useI18n } from '@/shared/i18n';
import { cx } from '@/shared/lib/cx';
import { Icon } from '@/shared/ui';
import { filterStaff } from '../lib/staff-search';
import type { SupportStaff } from '../types';
import styles from './StaffCombobox.module.css';

interface Props {
  label: string;
  staff: readonly SupportStaff[];
  /** USERS.ID đang chọn (chuỗi), '' = chưa chọn. */
  value: string;
  onChange: (id: string) => void;
  /** Tên đăng nhập của chính người đang gán — ghi "— tôi". */
  me?: string | null;
  placeholder?: string;
  required?: boolean;
}

/**
 * 1 ô chọn nhân viên kiểu combobox: bấm mũi tên (hoặc vào ô) thì sổ danh sách; gõ vào ô thì vừa lọc vừa sổ
 * (không dấu, theo họ tên / tên đăng nhập — filterStaff). Phím ↑ ↓ chọn dòng, Enter chọn, Esc đóng.
 * Rời ô mà chưa chọn thì ô quay về tên đang chọn.
 */
export function StaffCombobox({ label, staff, value, onChange, me, placeholder, required }: Props) {
  const { t } = useI18n();
  const id = useId();
  const listId = `${id}-list`;
  const input = useRef<HTMLInputElement>(null);
  const [open, setOpen] = useState(false);
  const [query, setQuery] = useState('');
  const [active, setActive] = useState(0);

  const name = (s: SupportStaff) =>
    `${s.fullName === s.userName ? s.fullName : `${s.fullName} (${s.userName})`}${s.userName === me ? ` — ${t('tôi')}` : ''}`;
  const selected = staff.find(s => String(s.id) === value);
  const items = filterStaff(staff, query);

  const show = () => {
    setOpen(true);
    setActive(Math.max(0, items.findIndex(s => String(s.id) === value)));
  };
  const close = () => {
    setOpen(false);
    setQuery('');
  };
  const pick = (s: SupportStaff | undefined) => {
    if (!s) return;
    onChange(String(s.id));
    close();
  };

  const onKeyDown = (e: KeyboardEvent<HTMLInputElement>) => {
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      e.preventDefault();
      if (!open) return show();
      const step = e.key === 'ArrowDown' ? 1 : -1;
      setActive(i => (items.length === 0 ? 0 : (i + step + items.length) % items.length));
    } else if (e.key === 'Enter' && open) {
      e.preventDefault();
      pick(items[active]);
    } else if (e.key === 'Escape' && open) {
      e.preventDefault();
      close();
    }
  };

  return (
    <div className={styles.field}>
      <label htmlFor={id} className={styles.label}>
        {t(label)}
        {required && <span className={styles.required} aria-hidden="true"> *</span>}
      </label>
      {/* Đóng khi focus rời hẳn khung (ô nhập + danh sách): kéo thanh cuộn của danh sách không làm đóng. */}
      <div className={styles.wrap} onBlur={e => !e.currentTarget.contains(e.relatedTarget) && close()}>
        <input
          ref={input}
          id={id}
          className={styles.control}
          role="combobox"
          aria-expanded={open}
          aria-controls={listId}
          aria-autocomplete="list"
          aria-required={required || undefined}
          aria-activedescendant={open && items[active] ? `${listId}-${active}` : undefined}
          autoComplete="off"
          placeholder={placeholder ? t(placeholder) : t('Gõ tên hoặc tên đăng nhập…')}
          value={open ? query : selected ? name(selected) : ''}
          onChange={e => {
            setQuery(e.target.value);
            setActive(0);
            setOpen(true);
          }}
          onFocus={show}
          onClick={() => !open && show()}
          onKeyDown={onKeyDown}
        />
        <button
          type="button"
          className={styles.toggle}
          tabIndex={-1}
          aria-label={open ? t('Đóng danh sách') : t('Mở danh sách')}
          onMouseDown={e => e.preventDefault()}
          onClick={() => {
            if (open) close();
            else {
              input.current?.focus();
              show();
            }
          }}
        >
          <Icon name="chevronDown" size={16} />
        </button>
        {open && (
          <ul id={listId} role="listbox" aria-label={t(label)} className={styles.list} tabIndex={-1}>
            {items.length === 0 ? (
              <li className={styles.empty}>{t('Không có nhân viên khớp')}</li>
            ) : (
              items.map((s, i) => (
                <li
                  key={s.id}
                  id={`${listId}-${i}`}
                  role="option"
                  aria-selected={String(s.id) === value}
                  className={cx(styles.item, i === active && styles.active, String(s.id) === value && styles.current)}
                  onMouseDown={e => e.preventDefault()}
                  onMouseEnter={() => setActive(i)}
                  onClick={() => pick(s)}
                >
                  {name(s)}
                </li>
              ))
            )}
          </ul>
        )}
      </div>
    </div>
  );
}
