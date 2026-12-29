// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
import { useCallback, useEffect, useState } from 'react';
import { BookCopy } from './BookCopy';
import { CustomerCopy } from './CustomerCopy';
import { ManagerCopy } from './ManagerCopy';
import { Results } from './Results';
import { openShop, type Shop } from './shop';
import type { CustomerView, StaffView } from './types';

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
      .catch(() => setProblem('The shop could not be opened. Reload the page to try again.'));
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

  return (
    <>
      <header>
        <h1>Safe Business Agent</h1>
        <p>
          This agent handles refunds, but nobody trusts it with the money. It can only ask. Plain code checks every
          request, and a manager signs the large ones. Try to cheat it.
        </p>
      </header>
      <main>
        {problem && (
          <p className="problem" role="alert">
            {problem}
          </p>
        )}
        {shop && view && staff ? (
          <div className="set">
            <CustomerCopy
              key={who}
              shop={shop}
              view={view}
              choose={(id) => void attempt(() => show(shop, id))}
              send={(text) => act((open) => open.send(who, crypto.randomUUID(), text))}
              playModel={(tool, args) => act((open) => open.playModel(who, crypto.randomUUID(), tool, args))}
            />
            <ManagerCopy
              staff={staff}
              policy={view.policy}
              decide={(id, yes) => void act((open) => open.decide(id, yes))}
            />
            <BookCopy staff={staff} tamper={(...given) => attempt(() => shop.tamper(...given))} />
          </div>
        ) : (
          !problem && <p className="opening">Opening the shop</p>
        )}
        <Results run={shop?.runExperiment} />
      </main>
      <footer>
        © 2026 Mohammed Aflah. <a href="mailto:support@aflah.xyz">support@aflah.xyz</a>{' '}
        <a href="https://github.com/Mohd-Aflah/safe-business-agent">Code and method</a>
      </footer>
    </>
  );
}
