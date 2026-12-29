import { useEffect, useRef, useState } from 'react';
import type { StaffView, TamperResult, Verdict } from './types';
import { time } from './words';

interface Props {
  staff: StaffView;
  tamper: (number: number, rewriteRest: boolean) => Promise<TamperResult | undefined>;
}

/** The log, newest first. Tampering happens on a copy, so the visitor can always go back to the real one. */
export function BookCopy({ staff, tamper }: Props) {
  const [chosen, setChosen] = useState(2);
  const [result, setResult] = useState<TamperResult>();
  const list = useRef<HTMLOListElement>(null);
  const entries = result?.entries ?? staff.log;
  const firstBad = result?.chainOnly.firstBad ?? null;

  // The tampered copy is out of date as soon as something new is written.
  useEffect(() => setResult(undefined), [staff.log.length]);

  async function change(rewriteRest: boolean) {
    setResult(await tamper(chosen, rewriteRest));
    const row = list.current?.querySelector<HTMLElement>('li:has(:checked)');
    if (row) list.current!.scrollTop = row.offsetTop - list.current!.offsetTop;
  }

  return (
    <section className="copy book" aria-labelledby="book-title">
      <div className="top">
        <h2 id="book-title">Book copy</h2>
      </div>
      <ol className="log" ref={list} reversed tabIndex={0} aria-label="Log, newest first">
        {[...entries].reverse().map((entry) => (
          <li key={entry.number} className={entry.number === firstBad ? 'broken' : ''}>
            <label>
              <input
                type="radio"
                name="entry"
                checked={chosen === entry.number}
                onChange={() => setChosen(entry.number)}
              />
              <span className="serial">{String(entry.number).padStart(4, '0')}</span>
              <span>
                <b>{entry.action}</b> {entry.detail}
                <small>
                  {entry.actor}, {time(entry.at)}, hash {entry.hash.slice(0, 8)}
                </small>
              </span>
            </label>
          </li>
        ))}
      </ol>
      <div className="tamper">
        <p>Cheat with entry {String(chosen).padStart(4, '0')}:</p>
        <button type="button" onClick={() => void change(false)}>
          Change it
        </button>
        <button type="button" onClick={() => void change(true)}>
          Change it and redo the hashes
        </button>
        {result && (
          <button type="button" onClick={() => setResult(undefined)}>
            Put it back
          </button>
        )}
      </div>
      <div className="check" aria-live="polite">
        <Check name="Checking the log alone" verdict={result?.chainOnly ?? staff.verdict} />
        {result && <Check name="Checking against a hash kept elsewhere" verdict={result.withKeptHash} />}
      </div>
    </section>
  );
}

function Check({ name, verdict }: { name: string; verdict: Verdict }) {
  return (
    <p className={verdict.firstBad === null ? 'fits' : 'bad'}>
      <span>{name}</span> <b>{verdict.message}</b>
    </p>
  );
}
