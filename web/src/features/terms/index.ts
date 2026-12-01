/** API công khai của feature — feature khác chỉ import từ đây. */
export { PRIVACY, TermsDialog, TermsDocumentView, TERMS } from './components/TermsDialog';
export { PRIVACY_PATH } from './constants';
export { TermsFullView } from './components/TermsFullView';
export { termsEffectiveDate, termsVersion, type TermsDocument } from './lib/parse-terms';
