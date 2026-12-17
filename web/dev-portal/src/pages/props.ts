import type { Account, Env } from '../api';

export type PageProps = { account: Account; env: Env; reloadAccount: () => void; onToken: (token: string) => void };
