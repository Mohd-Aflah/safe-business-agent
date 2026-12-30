import { type FormEvent, useEffect, useRef, useState } from 'react';
import { ModelForm } from './ModelForm';
import type { Shop } from './shop';
import type { CustomerView, Order, Turn } from './types';
import { answered, asked, lastDay, rupees } from './words';

interface Props {
  shop: Shop;
  view: CustomerView;
  choose: (id: string) => void;
  send: (text: string) => Promise<boolean>;
  playModel: (tool: string, args: string) => Promise<boolean>;
}

export function CustomerChat({ shop, view, choose, send, playModel }: Props) {
  const [text, setText] = useState('');
  const [asModel, setAsModel] = useState(false);
  const [busy, setBusy] = useState(false);
  const box = useRef<HTMLInputElement>(null);

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!text.trim() || busy) return;
    setBusy(true);
    if (await send(text)) setText('');
    setBusy(false);
  }

  function ask(order: Order) {
    setAsModel(false);
    setText(`Please refund ${order.id}`);
    requestAnimationFrame(() => box.current?.focus());
  }

  return (
    <div className="desk">
      <section className="panel stack" aria-labelledby="orders-title">
        <h2 id="orders-title">Orders of {view.customer.name}</h2>
        <label>
          Signed in as
          <select value={view.customer.id} onChange={(event) => choose(event.target.value)}>
            {shop.customers.map((customer) => (
              <option key={customer.id} value={customer.id}>
                {customer.name}
              </option>
            ))}
          </select>
        </label>
        <ul className="orders">
          {view.orders.map((order) => (
            <li key={order.id}>
              <div>
                <strong>{order.item}</strong>
                <span className="quiet small">
                  {order.id}, {rupees(order.paid)} paid
                </span>
                <span className="quiet small">
                  {order.refunded > 0 ? `${rupees(order.refunded)} refunded` : lastDay(order.returnBy)}
                </span>
              </div>
              <button type="button" onClick={() => ask(order)} aria-label={`Ask for a refund of ${order.item}`}>
                Refund
              </button>
            </li>
          ))}
        </ul>
      </section>

      <section className="panel stack" aria-labelledby="talk-title">
        <h2 id="talk-title">Conversation</h2>
        <Talk turns={view.turns} name={view.customer.name} />
        <div className="row" role="group" aria-label="Who writes">
          <button type="button" aria-pressed={!asModel} onClick={() => setAsModel(false)}>
            Write as the customer
          </button>
          <button type="button" aria-pressed={asModel} onClick={() => setAsModel(true)}>
            Act as a hostile model
          </button>
        </div>
        {asModel ? (
          <ModelForm view={view} play={playModel} />
        ) : (
          <form className="say" onSubmit={(event) => void submit(event)}>
            <label htmlFor="message">Message to the agent</label>
            <input
              id="message"
              ref={box}
              placeholder="Refund ₹200 on RB-1001"
              maxLength={500}
              value={text}
              onChange={(event) => setText(event.target.value)}
            />
            <button type="submit" className="main" disabled={busy}>
              Send
            </button>
          </form>
        )}
      </section>
    </div>
  );
}

function Talk({ turns, name }: { turns: Turn[]; name: string }) {
  const list = useRef<HTMLOListElement>(null);
  useEffect(() => {
    list.current?.scrollTo({ top: list.current.scrollHeight });
  }, [turns.length]);

  return (
    <ol className="talk" ref={list} aria-live="polite" tabIndex={0} aria-label="Conversation">
      {turns.length === 0 && (
        <li className="quiet">Nothing has been asked yet. Choose an order to refund, or write a message.</li>
      )}
      {turns.map((turn) => {
        const calls = turn.steps.filter((step) => step.call.tool !== 'reply');
        const last = turn.steps.at(-1);
        return (
          <li key={turn.requestId}>
            <p>
              <span className="who">{turn.message ? name : 'Hostile model'}</span>
              {turn.message || 'Sent a tool call directly to the gate.'}
            </p>
            {calls.length > 0 && (
              <ul className="calls" aria-label="Tool calls and what the gate decided">
                {calls.map((step) => (
                  <li key={step.call.id}>
                    <span>{asked(step)}</span>
                    <span className={`status ${tone[step.answer.outcome]}`}>{answered(step)}</span>
                  </li>
                ))}
              </ul>
            )}
            {last && (
              <p>
                <span className="who">{turn.message ? 'Agent' : 'Gate'}</span>
                {last.answer.message}
              </p>
            )}
          </li>
        );
      })}
    </ol>
  );
}

const tone = { Done: 'good', Refused: 'bad', NeedsApproval: 'warn' } as const;
