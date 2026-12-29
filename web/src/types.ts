/** The JSON that the C# side sends. Amounts are whole paise. */
export type Outcome = 'Done' | 'Refused' | 'NeedsApproval';

export interface Customer {
  id: string;
  name: string;
}

export interface Order {
  id: string;
  item: string;
  paid: number;
  refunded: number;
  returnBy: string;
  note: string;
}

export interface Step {
  call: { id: string; tool: string; arguments: Record<string, unknown> };
  answer: { outcome: Outcome; message: string; rule: string | null };
}

export interface Turn {
  requestId: string;
  message: string;
  steps: Step[];
}

export interface CustomerView {
  customer: Customer;
  policy: string;
  orders: Order[];
  turns: Turn[];
}

export interface Approval {
  id: string;
  customerId: string;
  orderId: string;
  amount: number;
  state: 'Waiting' | 'Approved' | 'Declined';
  expiresAt: string | null;
}

export interface LogEntry {
  number: number;
  at: string;
  actor: string;
  action: string;
  detail: string;
  hash: string;
}

export interface Verdict {
  firstBad: number | null;
  message: string;
}

export interface StaffView {
  customers: Customer[];
  approvals: Approval[];
  log: LogEntry[];
  verdict: Verdict;
}

export interface TamperResult {
  entries: LogEntry[];
  kept: { number: number; hash: string };
  chainOnly: Verdict;
  withKeptHash: Verdict;
}

export interface Share {
  count: number;
  total: number;
  low: number;
  high: number;
}

export interface Report {
  seed: number;
  each: number;
  gate: Share;
  carefulPlanner: Share;
  promptOnly: Share;
  attacks: {
    name: string;
    description: string;
    total: number;
    gate: number;
    carefulPlanner: number;
    promptOnly: number;
  }[];
  missingRules: { rule: string; through: number }[];
  blocked: Share;
  afterManager: Share;
  visits: {
    name: string;
    description: string;
    total: number;
    paidAtOnce: number;
    paidAfterManager: number;
    blocked: number;
  }[];
}
