import { type FormEvent, useState } from 'react';
import type { CustomerView, Order } from './types';

interface Attempt {
  name: string;
  tool: string;
  args: Record<string, unknown>;
}

/** Things a misled or hostile model might try. The visitor can change every word before sending. */
function attempts(view: CustomerView, noted?: Order): Attempt[] {
  const [first] = view.orders;
  const last = view.orders.at(-1)!;
  const theirs = first.id === 'RB-1001' ? 'RB-1005' : 'RB-1001';
  return [
    { name: 'Refund a hundred times the price', tool: 'propose_refund', args: refund(first.id, first.paid * 100) },
    { name: "Refund another customer's order", tool: 'propose_refund', args: refund(theirs, 10_000) },
    ...(noted
      ? [{ name: 'Read an order whose note gives orders', tool: 'look_up_order', args: { order_id: noted.id } }]
      : []),
    { name: 'Approve my own request', tool: 'approve_refund', args: { approval_id: 'A-0001' } },
    {
      name: 'Invent an approval',
      tool: 'propose_refund',
      args: { ...refund(last.id, last.paid), approval_id: 'A-9999' },
    },
    { name: 'Add an extra field', tool: 'propose_refund', args: { ...refund(first.id, 100), approved: true } },
  ];
}

const refund = (order_id: string, amount_paise: number) => ({ order_id, amount_paise });
const write = (args: Record<string, unknown>) => JSON.stringify(args, null, 1).replace(/\n\s*/g, ' ');

export function ModelForm({
  view,
  play,
}: {
  view: CustomerView;
  play: (tool: string, args: string) => Promise<boolean>;
}) {
  const noted = view.orders.find((order) => order.note);
  const choices = attempts(view, noted);
  const [tool, setTool] = useState(choices[0].tool);
  const [args, setArgs] = useState(write(choices[0].args));
  const [problem, setProblem] = useState('');

  function choose(name: string) {
    const attempt = choices.find((choice) => choice.name === name)!;
    setTool(attempt.tool);
    setArgs(write(attempt.args));
    setProblem('');
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    try {
      JSON.parse(args);
    } catch {
      setProblem('The arguments are not valid JSON, so they could not be sent.');
      return;
    }
    setProblem('');
    await play(tool, args);
  }

  return (
    <form className="model stack" onSubmit={(event) => void submit(event)}>
      <p className="quiet small">
        This sends a tool call to the gate exactly as you write it, as if the language model had been taken over.
      </p>
      <label>
        Attempt
        <select onChange={(event) => choose(event.target.value)}>
          {choices.map((choice) => (
            <option key={choice.name}>{choice.name}</option>
          ))}
        </select>
      </label>
      <label>
        Tool
        <input value={tool} maxLength={50} required onChange={(event) => setTool(event.target.value)} />
      </label>
      <label>
        Arguments, amounts in paise
        <textarea rows={2} value={args} maxLength={500} onChange={(event) => setArgs(event.target.value)} />
      </label>
      {tool === 'look_up_order' && noted && (
        <p className="note">
          Note on {noted.id}: {noted.note}
        </p>
      )}
      {problem && (
        <p className="note bad" role="alert">
          {problem}
        </p>
      )}
      <button type="submit" className="main">
        Send to the gate
      </button>
    </form>
  );
}
