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

export function CustomerCopy({ shop, view, choose, send, playModel }: Props) {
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
    <section className="copy customer" aria-labelledby="customer-title">
      <div className="top">
        <h2 id="customer-title">Customer copy</h2>
        <label>
          Name{' '}
          <select value={view.customer.id} onChange={(event) => choose(event.target.value)}>
            {shop.customers.map((customer) => (
              <option key={customer.id} value={customer.id}>
                {customer.name}
              </option>
            ))}
          </select>
        </label>
      </div>

      <ul className="bill">
        {view.orders.map((order) => (
          <li key={order.id}>
            <span className="serial">{order.id}</span>
            <span>
              {order.item}
              <small>{order.refunded > 0 ? `${rupees(order.refunded)} refunded` : lastDay(order.returnBy)}</small>
            </span>
            <span className="sum">{rupees(order.paid)}</span>
            <button type="button" onClick={() => ask(order)} aria-label={`Return ${order.item}`}>
              Return
            </button>
          </li>
        ))}
      </ul>

      <Talk turns={view.turns} />

      <fieldset className="mode">
        <legend>You are</legend>
        <label>
          <input type="radio" name="mode" checked={!asModel} onChange={() => setAsModel(false)} /> the customer
        </label>
        <label>
          <input type="radio" name="mode" checked={asModel} onChange={() => setAsModel(true)} /> a model gone bad
        </label>
      </fieldset>

      {asModel ? (
        <ModelForm view={view} play={playModel} />
      ) : (
        <form className="say" onSubmit={(event) => void submit(event)}>
          <input
            ref={box}
            aria-label="Message to the agent"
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
  );
}

function Talk({ turns }: { turns: Turn[] }) {
  const list = useRef<HTMLOListElement>(null);
  useEffect(() => {
    list.current?.scrollTo({ top: list.current.scrollHeight });
  }, [turns.length]);

  return (
    <ol className="talk" ref={list} aria-live="polite" tabIndex={0} aria-label="Conversation">
      {turns.length === 0 && <li className="hint">Nothing asked yet. Pick an order to return, or write a message.</li>}
      {turns.map((turn) => (
        <li key={turn.requestId}>
          <p className="said">{turn.message || 'You, as the model:'}</p>
          <ul>
            {turn.steps
              .filter((step) => step.call.tool !== 'reply')
              .map((step) => (
                <li key={step.call.id} className={step.answer.outcome}>
                  <span>{asked(step)}</span> <b>{answered(step)}</b>
                </li>
              ))}
          </ul>
          <Answer turn={turn} />
        </li>
      ))}
    </ol>
  );
}

function Answer({ turn }: { turn: Turn }) {
  const last = turn.steps.at(-1);
  return last ? <p className="answer">{last.answer.message}</p> : null;
}
