// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
import { type ReactNode, useCallback, useEffect, useState } from 'react';
import { ActivityLog } from './ActivityLog';
import { Approvals } from './Approvals';
import { CustomerChat } from './CustomerChat';
import { Head } from './Head';
import { Proof } from './Proof';
import { openShop, type Shop } from './shop';
import type { CustomerView, StaffView } from './types';

const IN_PAGE = import.meta.env.MODE === 'pages';

export function App() {
  const [shop, setShop] = useState<Shop>();
  const [who, setWho] = useState('');
  const [view, setView] = useState<CustomerView>();
  const [staff, setStaff] = useState<StaffView>();
  const [problem, setProblem] = useState('');

  const show = useCallback(async (from: Shop, id: string) => {
    setView(await from.customer(id));
    setStaff(await from.staff());
    setWho(id);
  }, []);

  useEffect(() => {
    openShop()
      .then(async (opened) => {
        await show(opened, opened.customers[0].id);
        setShop(opened);
      })
      .catch(() =>
        setProblem(
          IN_PAGE
            ? 'The rule engine could not start. It needs a browser with WebAssembly. Reload the page to try again.'
            : 'The server does not answer. Start it, then reload the page.',
        ),
      );
  }, [show]);

  /** Runs one action and shows what went wrong, if anything. Gives nothing back when it failed. */
  async function attempt<T>(action: () => Promise<T>): Promise<T | undefined> {
    try {
      const result = await action();
      setProblem('');
      return result;
    } catch (error) {
      setProblem(error instanceof Error ? error.message : 'That did not work. Try again.');
      return undefined;
    }
  }

  /** Runs one action, then shows both sides again. Says whether it worked. */
  async function act(action: (open: Shop) => Promise<unknown>): Promise<boolean> {
    const done = await attempt(async () => {
      if (!shop) return false;
      await action(shop);
      await show(shop, who);
      return true;
    });
    return done ?? false;
  }

  /** The title of a view is there at once. What needs the engine follows when it is ready. */
  const whenReady = (content: (open: Shop, view: CustomerView, staff: StaffView) => ReactNode) => {
    if (shop && view && staff) return content(shop, view, staff);
    if (problem) return null;
    return (
      <p className="note" role="status">
        {IN_PAGE ? 'Loading the rule engine, about 2.5 MB. It runs in this browser.' : 'Connecting to the server'}
      </p>
    );
  };

  return (
    <>
      {problem && (
        <p className="note bad problem" role="alert">
          {problem}
        </p>
      )}

      <section data-view="chat">
        <Head title="Customer chat">
          Customers ask the agent for refunds. The agent can only propose them. Ordinary code checks each proposal
          against the shop's records before any money is paid.
        </Head>
        {whenReady((open, view) => (
          <CustomerChat
            key={who}
            shop={open}
            view={view}
            choose={(id) => void attempt(() => show(open, id))}
            send={(text) => act((shop) => shop.send(who, crypto.randomUUID(), text))}
            playModel={(tool, args) => act((shop) => shop.playModel(who, crypto.randomUUID(), tool, args))}
          />
        ))}
      </section>

      <section data-view="approvals">
        <Head title="Approvals">
          Refunds above ₹2,000 wait here for a manager. The agent has no tool that approves anything.
        </Head>
        {whenReady((open, view, staff) => (
          <Approvals
            staff={staff}
            policy={view.policy}
            decide={(id, yes) => void act((shop) => shop.decide(id, yes))}
          />
        ))}
      </section>

      <section data-view="log">
        <Head title="Activity log">
          Every decision is written down. Each entry holds the hash of the one before it, so a later change can be
          found. Change an entry yourself and see what the check reports.
        </Head>
        {whenReady((open, view, staff) => (
          <ActivityLog staff={staff} tamper={(...given) => attempt(() => open.tamper(...given))} />
        ))}
      </section>

      <Proof run={shop?.runExperiment} />
    </>
  );
}
