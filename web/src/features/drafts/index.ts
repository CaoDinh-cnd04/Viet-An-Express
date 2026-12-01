/** API công khai của feature — feature khác chỉ import từ đây. */
export { DraftsTable } from './components/DraftsTable';
export { DraftDetailSheet } from './components/DraftDetailSheet';
export { useIssueAndPrint } from './hooks/useIssueAndPrint';
export { markFreshDrafts } from './lib/fresh-drafts';
export { draftKeys, useDrafts, useSaveDraft, useUpdateDraft, type Draft, type NewDraft } from './api';
