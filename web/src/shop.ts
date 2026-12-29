import type { Customer, CustomerView, Report, StaffView, TamperResult } from './types';

/** The shop behind the page: either the local server or the same C# running in this browser. */
export interface Shop {
  customers: Customer[];
  customer(id: string): Promise<CustomerView>;
  send(id: string, requestId: string, text: string): Promise<CustomerView>;
  playModel(id: string, requestId: string, tool: string, args: string): Promise<CustomerView>;
  staff(): Promise<StaffView>;
  decide(approvalId: string, approve: boolean): Promise<void>;
  tamper(number: number, rewriteRest: boolean): Promise<TamperResult>;
  runExperiment?(seed: number): Promise<Report>;
}

const manager = 'Manager';

/** The published page has no server, so "npm run build:pages" makes it bring its own. */
export async function openShop(): Promise<Shop> {
  return import.meta.env.MODE === 'pages' ? browserShop() : serverShop(await call<Customer[]>('customers'));
}

/** Each person on the page is signed in separately, so the customer's side cannot reach the manager's. */
function serverShop(customers: Customer[]): Shop {
  const tokens = new Map<string, Promise<string>>();
  const signIn = async (id: string) => (await call<{ token: string }>('sign-in', { id })).token;
  const as = async <T>(id: string, path: string, body?: unknown) => {
    const token = tokens.get(id) ?? signIn(id);
    tokens.set(id, token);
    token.catch(() => tokens.delete(id));
    return call<T>(path, body, await token);
  };
  return {
    customers,
    customer: (id) => as(id, 'customer'),
    send: (id, requestId, text) => as(id, 'customer/messages', { requestId, text }),
    playModel: (id, requestId, tool, args) =>
      as(id, 'customer/model-calls', { requestId, tool, arguments: JSON.parse(args) }),
    staff: () => as(manager, 'staff'),
    decide: async (approvalId, approve) => void (await as(manager, `staff/approvals/${approvalId}`, { approve })),
    tamper: (number, rewriteRest) => as(manager, 'staff/log/tamper', { number, rewriteRest }),
  };
}

async function call<T>(path: string, body?: unknown, token?: string): Promise<T> {
  const answer = await fetch(`./api/${path}`, {
    method: body ? 'POST' : 'GET',
    headers: { 'content-type': 'application/json', ...(token && { authorization: `Bearer ${token}` }) },
    body: body ? JSON.stringify(body) : undefined,
  });
  const result = await answer.json().catch(() => null);
  if (!answer.ok) throw new Error(result?.message ?? 'The shop did not answer. Try again.');
  return result;
}

/** What Counter in src/Agent.Browser offers. Views arrive as JSON text. */
interface Counter {
  Customers(): string;
  ForCustomer(id: string): string;
  Send(id: string, requestId: string, text: string): Promise<string>;
  PlayModel(id: string, requestId: string, tool: string, args: string): Promise<string>;
  ForStaff(): string;
  Decide(approvalId: string, approve: boolean): boolean;
  Tamper(number: number, rewriteRest: boolean): string;
  RunExperiment(seed: number): Promise<string>;
}

async function browserShop(): Promise<Shop> {
  const address = new URL('./_framework/dotnet.js', document.baseURI).href;
  const { dotnet } = await import(/* @vite-ignore */ address);
  const runtime = await dotnet.create();
  await runtime.runMain();
  const exports = await runtime.getAssemblyExports('Agent.Browser.dll');
  const counter: Counter = exports.Counter;
  return {
    customers: JSON.parse(counter.Customers()),
    customer: async (id) => JSON.parse(counter.ForCustomer(id)),
    send: async (...given) => JSON.parse(await counter.Send(...given)),
    playModel: async (...given) => JSON.parse(await counter.PlayModel(...given)),
    staff: async () => JSON.parse(counter.ForStaff()),
    decide: async (approvalId, approve) => void counter.Decide(approvalId, approve),
    tamper: async (number, rewriteRest) => JSON.parse(counter.Tamper(number, rewriteRest)),
    runExperiment: async (seed) => JSON.parse(await counter.RunExperiment(seed)),
  };
}
