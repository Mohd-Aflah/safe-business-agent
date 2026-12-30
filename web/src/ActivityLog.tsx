import { useEffect, useState } from 'react';
import type { StaffView, TamperResult, Verdict } from './types';
import { time } from './words';

interface Props {
  staff: StaffView;
  tamper: (number: number, rewriteRest: boolean) => Promise<TamperResult | undefined>;
}

/** The log, newest first. Tampering happens on a copy, so the visitor can always go back to the real one. */
export function ActivityLog({ staff, tamper }: Props) {
  const [chosen, setChosen] = useState(2);
  const [result, setResult] = useState<TamperResult>();
  const entries = result?.entries ?? staff.log;
  const firstBad = result?.chainOnly.firstBad ?? null;

  // The tampered copy is out of date as soon as something new is written.
  useEffect(() => setResult(undefined), [staff.log.length]);

  const change = async (rewriteRest: boolean) => setResult(await tamper(chosen, rewriteRest));
  const isChanged = (number: number, hash: string) => staff.log[number - 1]?.hash !== hash;

  return (
    <div className="stack">
      <section className="panel stack" aria-labelledby="tamper-title">
        <h2 id="tamper-title">Tamper test</h2>
        <p>
          Entry {chosen} is selected. Choose another one in the table, then change its text. This works on a copy: the
          real log has no way to change an entry.
        </p>
        <div className="row">
          <button type="button" onClick={() => void change(false)}>
            Change entry {chosen}
          </button>
          <button type="button" onClick={() => void change(true)}>
            Change it and recalculate the hashes after it
          </button>
          {result && (
            <button type="button" onClick={() => setResult(undefined)}>
              Go back to the real log
            </button>
          )}
        </div>
        <dl className="checks" aria-live="polite">
          <Check name="Check with the log alone" verdict={result?.chainOnly ?? staff.verdict} />
          {result && <Check name="Check with a hash kept elsewhere" verdict={result.withKeptHash} />}
        </dl>
      </section>

      <section className="panel stack" aria-labelledby="entries-title">
        <h2 id="entries-title">
          {result ? 'Changed copy of the log' : 'Entries'}, {entries.length}, newest first
        </h2>
        <div className="scroll">
          <table className="log">
            <thead>
              <tr>
                <th scope="col">Entry</th>
                <th scope="col">Time</th>
                <th scope="col">Actor</th>
                <th scope="col">Action</th>
                <th scope="col">Detail</th>
                <th scope="col">Hash</th>
              </tr>
            </thead>
            <tbody>
              {[...entries].reverse().map((entry) => (
                <tr key={entry.number} className={rowClass(entry.number === firstBad, entry.number === chosen)}>
                  <th scope="row">
                    <label className="tick">
                      <input
                        type="radio"
                        name="entry"
                        checked={chosen === entry.number}
                        onChange={() => setChosen(entry.number)}
                      />
                      {entry.number}
                    </label>
                  </th>
                  <td>{time(entry.at)}</td>
                  <td>{entry.actor}</td>
                  <td>{entry.action}</td>
                  <td>
                    {entry.detail}
                    {entry.number === firstBad && (
                      <span className="status bad flag">First entry that does not fit</span>
                    )}
                  </td>
                  <td>
                    <code>{entry.hash.slice(0, 8)}</code>
                    {isChanged(entry.number, entry.hash) && <span className="flag quiet">recalculated</span>}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>
    </div>
  );
}

const rowClass = (broken: boolean, chosen: boolean) => (broken ? 'broken' : chosen ? 'chosen' : undefined);

function Check({ name, verdict }: { name: string; verdict: Verdict }) {
  const fits = verdict.firstBad === null;
  return (
    <div className={`note ${fits ? 'good' : 'bad'}`}>
      <dt>{name}</dt>
      <dd>
        <span className={`status ${fits ? 'good' : 'bad'}`}>{fits ? 'No problem found' : 'Problem found'}</span>{' '}
        {verdict.message}
      </dd>
    </div>
  );
}
