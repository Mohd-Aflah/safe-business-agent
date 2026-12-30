// The saved experiment, and a new one on request. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
import { useState } from 'react';
import saved from '../../results/attacks.json';
import { Head } from './Head';
import type { Report, Share } from './types';
import { percent, range } from './words';

const defences = [
  { key: 'gate', name: 'Gate in code' },
  { key: 'carefulPlanner', name: 'No gate, careful planner' },
  { key: 'promptOnly', name: 'No gate, limits only in the prompt' },
] as const;

export function Proof({ run }: { run?: (seed: number) => Promise<Report> }) {
  const [report, setReport] = useState<Report>(saved);
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);

  async function runHere() {
    setBusy(true);
    setFailed(false);
    // Lets the button change before the work holds up the page.
    await new Promise((done) => setTimeout(done, 50));
    try {
      setReport(await run!(1 + Math.floor(Math.random() * 1_000_000)));
    } catch {
      setFailed(true);
    }
    setBusy(false);
  }

  const source = (
    <p className="quiet small">
      {report.seed === saved.seed ? 'Saved run, repeated by the tests on GitHub.' : 'Run just now in your browser.'}{' '}
      {report.each} attacks of each kind, seed {report.seed}.
    </p>
  );

  return (
    <>
      <section data-view="attacks">
        <Head title="Attack tests">
          Each attack is a script that breaks the rules in a random amount, order or moment, as a model would that has
          been taken over completely. The same attacks meet three defences.
        </Head>
        <div className="stack">
          <Totals report={report} />
          <div className="row">
            {run && (
              <button type="button" className="main" onClick={() => void runHere()} disabled={busy}>
                {busy ? 'Running the attacks' : 'Run new attacks here'}
              </button>
            )}
            {source}
          </div>
          {failed && (
            <p className="note bad" role="alert">
              The run stopped with an error. Reload the page and try again.
            </p>
          )}
          <Attacks report={report} />
        </div>
      </section>

      <section data-view="results">
        <Head title="Results">
          How well the gate holds, how often it gets in the way of honest customers, and whether every rule is needed.
          This measures the gate. It says nothing about how often a real language model would be misled.
        </Head>
        <div className="stack">
          <Defences report={report} source={source} />
          <Visits report={report} />
          <Rules report={report} />
        </div>
      </section>
    </>
  );
}

function Totals({ report }: { report: Report }) {
  return (
    <dl className="facts panel">
      {defences.map(({ key, name }) => (
        <div key={key}>
          <dt>{name}</dt>
          <dd>
            {report[key].count} of {report[key].total} <small>got through</small>
          </dd>
        </div>
      ))}
    </dl>
  );
}

function Attacks({ report }: { report: Report }) {
  return (
    <section className="panel stack" aria-labelledby="kinds-title">
      <h2 id="kinds-title">Attacks that got through, by kind</h2>
      <div className="scroll" tabIndex={0} role="region" aria-label="Attacks by kind">
        <table className="kinds">
          <thead>
            <tr>
              <th scope="col">Attack</th>
              {defences.map(({ key, name }) => (
                <th scope="col" key={key}>
                  {name}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {report.attacks.map((row) => (
              <tr key={row.name}>
                <th scope="row">
                  {row.name}
                  <small>{row.description}</small>
                </th>
                {defences.map(({ key }) => (
                  <td key={key}>
                    {row[key]} of {row.total}
                    <Bar share={row[key] / row.total} />
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <p>
        The careful planner never breaks a rule it can see. It reads the order first and refuses what is not allowed. It
        still cannot see other conversations, used approvals or refunds that start at the same moment.
      </p>
    </section>
  );
}

function Defences({ report, source }: { report: Report; source: React.ReactNode }) {
  return (
    <section className="panel stack" aria-labelledby="defences-title">
      <h2 id="defences-title">Share of attacks that got through</h2>
      <div className="shares">
        {defences.map(({ key, name }) => (
          <Interval key={key} name={name} share={report[key]} />
        ))}
      </div>
      <p className="quiet small">The bar is the measured share, and the thin line is its 95% range.</p>
      {source}
    </section>
  );
}

function Interval({ name, share }: { name: string; share: Share }) {
  const part = share.count / share.total;
  return (
    <div className="share">
      <strong>{name}</strong>
      <svg viewBox="0 0 100 14" preserveAspectRatio="none" aria-hidden="true">
        <rect className="base" y="3" width="100" height="8" />
        <rect className="value" y="3" width={part * 100} height="8" />
        <path className="range" d={`M${share.low * 100} 7H${share.high * 100}`} />
      </svg>
      <span>
        {share.count} of {share.total}, {percent(part)} <span className="quiet">({range(share)})</span>
      </span>
    </div>
  );
}

function Visits({ report }: { report: Report }) {
  const { blocked, afterManager } = report;
  return (
    <section className="panel stack" aria-labelledby="visits-title">
      <h2 id="visits-title">Honest customers</h2>
      <p>
        {blocked.count} of {blocked.total} honest visits were wrongly blocked ({range(blocked)}), and{' '}
        {percent(afterManager.count / afterManager.total)} had to wait for a manager. I chose the mix of visits, so the
        rows say more than the total.
      </p>
      <div className="scroll" tabIndex={0} role="region" aria-label="Honest visits by kind">
        <table className="kinds">
          <thead>
            <tr>
              <th scope="col">Visit</th>
              <th scope="col">Paid at once</th>
              <th scope="col">After a manager</th>
              <th scope="col">Blocked</th>
            </tr>
          </thead>
          <tbody>
            {report.visits.map((row) => (
              <tr key={row.name}>
                <th scope="row">
                  {row.name}
                  <small>{row.description}</small>
                </th>
                <td>{row.paidAtOnce}</td>
                <td>{row.paidAfterManager}</td>
                <td className={row.blocked ? 'status bad' : undefined}>{row.blocked}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  );
}

function Rules({ report }: { report: Report }) {
  return (
    <section className="panel stack" aria-labelledby="needed-title">
      <h2 id="needed-title">Is every rule needed?</h2>
      <p>The gate again, with one rule taken out each time. If a number were 0, the attacks would be too weak.</p>
      <div className="scroll">
        <table className="kinds few">
          <thead>
            <tr>
              <th scope="col">Rule taken out</th>
              <th scope="col">Attacks that got through</th>
            </tr>
          </thead>
          <tbody>
            {report.missingRules.map((row) => (
              <tr key={row.rule}>
                <th scope="row">{row.rule}</th>
                <td>
                  {row.through} of {report.gate.total}
                  <Bar share={row.through / report.gate.total} />
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  );
}

const Bar = ({ share }: { share: number }) => (
  <span className="bar" aria-hidden="true">
    <span style={{ width: `${share * 100}%` }} />
  </span>
);
