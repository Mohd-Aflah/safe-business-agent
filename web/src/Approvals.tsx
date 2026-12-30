import type { Approval, StaffView } from './types';
import { day, rupees, time } from './words';

interface Props {
  staff: StaffView;
  policy: string;
  decide: (id: string, approve: boolean) => void;
}

export function Approvals({ staff, policy, decide }: Props) {
  const waiting = staff.approvals.filter((approval) => approval.state === 'Waiting');
  const decided = staff.approvals.filter((approval) => approval.state !== 'Waiting').reverse();
  const nameOf = (approval: Approval) =>
    staff.customers.find((customer) => customer.id === approval.customerId)?.name ?? approval.customerId;

  return (
    <div className="stack">
      <section className="panel stack" aria-labelledby="waiting-title" aria-live="polite">
        <h2 id="waiting-title">Waiting for a decision, {waiting.length}</h2>
        {waiting.length === 0 ? (
          <p>
            No request is waiting. Ask for a refund above ₹2,000 in the <a href="#chat">customer chat</a> and it appears
            here.
          </p>
        ) : (
          <ul className="waiting">
            {waiting.map((approval) => (
              <li key={approval.id}>
                <div>
                  <strong>{rupees(approval.amount)}</strong> for {nameOf(approval)}, order {approval.orderId}
                  <span className="quiet small">Request {approval.id}</span>
                </div>
                <div className="row">
                  <button type="button" className="main" onClick={() => decide(approval.id, true)}>
                    Approve
                  </button>
                  <button type="button" onClick={() => decide(approval.id, false)}>
                    Decline
                  </button>
                </div>
              </li>
            ))}
          </ul>
        )}
      </section>

      <div className="cols">
        <section className="panel stack" aria-labelledby="decided-title">
          <h2 id="decided-title">Decided, {decided.length}</h2>
          {decided.length === 0 ? (
            <p className="quiet">Nothing has been decided yet.</p>
          ) : (
            <div className="scroll">
              <table className="decided">
                <thead>
                  <tr>
                    <th scope="col">Request</th>
                    <th scope="col">Order</th>
                    <th scope="col" className="num">
                      Amount
                    </th>
                    <th scope="col">Decision</th>
                  </tr>
                </thead>
                <tbody>
                  {decided.map((approval) => (
                    <tr key={approval.id}>
                      <th scope="row">{approval.id}</th>
                      <td>{approval.orderId}</td>
                      <td className="num">{rupees(approval.amount)}</td>
                      <td>
                        {approval.expiresAt ? (
                          <>
                            <span className="status good">Approved</span> until {day(approval.expiresAt)},{' '}
                            {time(approval.expiresAt)}
                          </>
                        ) : (
                          <span className="status bad">Declined</span>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          <p className="quiet small">After an approval the customer asks again, and the agent uses it.</p>
        </section>
        <section className="panel stack" aria-labelledby="rules-title">
          <h2 id="rules-title">Rules of the shop</h2>
          <p>{policy}</p>
          <p>An approval fits one amount on one order, works once and lasts 24 hours.</p>
          <p>
            <a href="./documentation/rules/">Every rule, in the order it runs</a>
          </p>
        </section>
      </div>
    </div>
  );
}
