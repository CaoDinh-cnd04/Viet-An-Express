import { afterEach, describe, expect, it } from 'vitest';
import { clearFreshDrafts, FRESH_MS, isFreshDraft, markFreshDrafts } from './fresh-drafts';

describe('fresh drafts', () => {
  afterEach(clearFreshDrafts);

  it('đơn vừa lưu là mới tới hết thời gian', () => {
    markFreshDrafts(['12', '13'], 1000);
    expect(isFreshDraft('12', 1000 + FRESH_MS - 1)).toBe(true);
    expect(isFreshDraft('13', 1000 + FRESH_MS)).toBe(false);
  });

  it('đơn không đánh dấu thì không mới', () => {
    expect(isFreshDraft('99')).toBe(false);
  });
});
