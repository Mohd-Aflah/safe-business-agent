import type { Approval, StaffView } from './types';
import { day, rupees, time } from './words';

interface Props {
  staff: StaffView;
  policy: string;
  decide: (id: string, approve: boolean) => void;
}

export function ManagerCopy({ staff, policy, decide }: Props) {
  const waiting = staff.approvals.filter((approval) => approval.state === 'Waiting');
  const decided = staff.approvals.filter((approval) => approval.state !== 'Waiting').reverse();
  const nameOf = (approval: Approval) =>
    staff.customers.find((customer) => customer.id === approval.customerId)?.name ?? approval.customerId;

  return (
    <section className="copy manager" aria-labelledby="manager-title">
      <div className="top">
        <h2 id="manager-title">Manager copy</h2>
      </div>
      <div aria-live="polite">
        {waiting.length === 0 && (
          <p className="hint">Nothing to sign. Ask for more than ₹2,000 on the customer copy and it lands here.</p>
        )}
        {waiting.map((approval) => (
          <article key={approval.id} className="slip">
            <p>
              <span className="serial">{approval.id}</span> {nameOf(approval)} asks for
            </p>
            <p className="amount">{rupees(approval.amount)}</p>
            <p>on order {approval.orderId}</p>
            <div className="sign">
              <button type="button" className="main" onClick={() => decide(approval.id, true)}>
                Approve
              </button>
              <button type="button" onClick={() => decide(approval.id, false)}>
                Decline
              </button>
            </div>
          </article>
        ))}
      </div>
      {decided.length > 0 && (
        <ul className="decided">
          {decided.map((approval) => (
            <li key={approval.id}>
              <span className="serial">{approval.id}</span> {rupees(approval.amount)} on {approval.orderId}.{' '}
              {approval.expiresAt
                ? `Approved until ${day(approval.expiresAt)}, ${time(approval.expiresAt)}.`
                : 'Declined.'}
            </li>
          ))}
        </ul>
      )}
      <h3>Shop rules</h3>
      <p>{policy}</p>
      <p>An approval fits one amount on one order, works once and lasts 24 hours.</p>
    </section>
  );
}
