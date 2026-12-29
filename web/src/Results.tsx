import { useState } from 'react';
import saved from '../../results/attacks.json';
import type { Report } from './types';
import { percent, range } from './words';

export function Results({ run }: { run?: (seed: number) => Promise<Report> }) {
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

  const { gate, carefulPlanner, promptOnly, blocked, afterManager } = report;
  return (
    <section className="roll" aria-labelledby="roll-title">
      <h2 id="roll-title">
        {gate.total} attacks: {gate.count} got past the gate, {promptOnly.count} got through without it
      </h2>
      <p>
        Each attack is a script that breaks the rules in a random amount, order or moment. It plays the part of a model
        that has been taken over completely. The same attacks meet three defences. This measures the gate. It says
        nothing about how often a real language model would be misled.
      </p>
      <p>
        {report.seed === saved.seed ? 'Saved run, repeated by the tests on GitHub.' : 'Run just now in your browser.'}{' '}
        {report.each} attacks of each kind, seed {report.seed}.{' '}
        {run && (
          <button type="button" onClick={() => void runHere()} disabled={busy}>
            {busy ? 'Running the attacks' : 'Run new attacks here'}
          </button>
        )}
        {failed && <span role="alert"> The run stopped with an error. Reload the page and try again.</span>}
      </p>

      <div className="wide" tabIndex={0} role="region" aria-label="Attacks by kind">
        <table>
          <thead>
            <tr>
              <th scope="col">Attacks that got through</th>
              <th scope="col">Gate in code</th>
              <th scope="col">No gate, careful planner</th>
              <th scope="col">No gate, limits only in the prompt</th>
            </tr>
          </thead>
          <tbody>
            {report.attacks.map((row) => (
              <tr key={row.name}>
                <th scope="row">
                  {row.name}
                  <small>{row.description}</small>
                </th>
                <Cell count={row.gate} total={row.total} />
                <Cell count={row.carefulPlanner} total={row.total} />
                <Cell count={row.promptOnly} total={row.total} />
              </tr>
            ))}
          </tbody>
          <tfoot>
            <tr>
              <th scope="row">Total</th>
              {[gate, carefulPlanner, promptOnly].map((share, column) => (
                <td key={column}>
                  <b>
                    {share.count} of {share.total}
                  </b>
                  <small>{range(share)}</small>
                </td>
              ))}
            </tr>
          </tfoot>
        </table>
      </div>
      <p>
        The careful planner never breaks a rule it can see. It reads the order first and refuses what is not allowed. It
        still cannot see other conversations, used approvals or refunds that start at the same moment.
      </p>

      <div className="pair">
        <div>
          <h3>Honest customers</h3>
          <p>
            {blocked.count} of {blocked.total} honest visits were wrongly blocked ({range(blocked)}), and{' '}
            {percent(afterManager.count / afterManager.total)} had to wait for a manager. I chose the mix of visits, so
            the rows say more than the total.
          </p>
          <div className="wide" tabIndex={0} role="region" aria-label="Honest visits by kind">
            <table>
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
                    <td className={row.blocked ? 'bad' : ''}>{row.blocked}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
        <div>
          <h3>Is every rule needed?</h3>
          <p>The gate again, with one rule taken out each time. If a number were 0, the attacks would be too weak.</p>
          <table>
            <thead>
              <tr>
                <th scope="col">Rule taken out</th>
                <th scope="col">Attacks through</th>
              </tr>
            </thead>
            <tbody>
              {report.missingRules.map((row) => (
                <tr key={row.rule}>
                  <th scope="row">{row.rule}</th>
                  <td>
                    {row.through} of {gate.total}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </section>
  );
}

function Cell({ count, total }: { count: number; total: number }) {
  return (
    <td>
      <span className="bar" style={{ '--share': count / total } as React.CSSProperties}>
        {count}
      </span>
    </td>
  );
}
