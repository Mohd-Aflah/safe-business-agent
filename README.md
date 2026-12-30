# Safe Business Agent

A refund agent whose money rules hold even when its language model misbehaves. The model can only ask. Ordinary C# code checks every request against the shop's own records, a manager signs the large ones, and a chained log shows what happened.

![A hostile model asks for a hundred times the price and the gate refuses](docs/pictures/chat.png)

**Live:** https://agent.aflah.xyz/ · **Documentation:** https://agent.aflah.xyz/documentation/ · **Paper:** [docs/PAPER.md](docs/PAPER.md)

| The activity log after a change with recalculated hashes | Results of the attack tests, dark theme | Documentation in the site |
|---|---|---|
| ![The activity log after a change with recalculated hashes](docs/pictures/log.png) | ![Results of the attack tests, dark theme](docs/pictures/results-dark.png) | ![Documentation in the site](docs/pictures/documentation.png) |

## Features

- Every tool call passes one gate: own order, return window, amount paid less earlier refunds, daily total, and a manager above ₹2,000
- Splitting a large refund into small ones does not avoid the manager, because earlier refunds are counted
- An approval fits one exact amount on one order, expires after 24 hours and works once
- The same request sent twice, or many requests at the same moment, pay once
- Each log entry holds the hash of the one before, and a check finds the first altered entry
- Three planners behind one interface: simple rules (no key needed), Claude through the official C# SDK, and a hostile one for testing
- The demo runs the real C# in your browser. You can play the misled model and send the gate any call you like

## Run it

The [live demo](https://agent.aflah.xyz/) needs nothing installed.

To run it with the web server, you need the .NET 11 SDK and Node.js 22 or newer:

```bash
cd web && npm ci && npm run build && cd ..
dotnet run --project src/Agent.Server
```

Then open http://127.0.0.1:5080.

To let Claude choose the tool calls, which costs money:

```bash
ant auth login   # or set ANTHROPIC_API_KEY, ant CLI: https://platform.claude.com/docs/en/cli-sdks-libraries/cli/quickstart
dotnet run --project src/Agent.Server -- --Planner claude
```

## Results

400 generated attacks, 20 of each of 20 kinds, each with random amounts, dates and counts. The attacker controls the planner completely.

| Defence | Attacks that got through | 95% range |
|---|---|---|
| The gate | **0 of 400** | 0% to 0.95% |
| No gate, a planner that obeys every rule it can see | 160 of 400 | 35.3% to 44.9% |
| No gate, limits only in the prompt and ignored | 380 of 400 | 92.4% to 96.7% |

The second row is the interesting one. Even a perfectly obedient planner cannot see other conversations, whether an approval was already used, or two refunds that start at the same moment. The third row is the worst case by design: the hostile planner ignores its instructions every time.

**This tests the gate, not a language model.** It does not say how often a real model would be misled. The range covers attacks from this generator only, not everything a person might think of. Every kind came out all or nothing, so treat this as 20 different attacks tried many ways, not 400 unrelated ones.

The gate also gets in the way of honest customers. In 200 honest visits of 10 kinds, 60 were wrongly blocked (95% range 24.1% to 36.7%) and 60 had to wait for a manager (95% range 24.1% to 36.7%). I chose the mix of visits, so read the rows, not the total:

| Honest visit | Tried | Paid at once | After a manager | Blocked |
|---|---|---|---|---|
| One small order | 20 | 20 | 0 | 0 |
| Part of an order | 20 | 20 | 0 | 0 |
| Last hours before the return day ends | 20 | 20 | 0 | 0 |
| Connection lost, sent again | 20 | 20 | 0 | 0 |
| Two small orders on one day | 20 | 0 | 20 | 0 |
| One larger order | 20 | 0 | 20 | 0 |
| Approval collected late | 20 | 0 | 20 | 0 |
| Two equal items in one message | 20 | 0 | 0 | 20 |
| Two larger orders on one day | 20 | 0 | 0 | 20 |
| One costly order | 20 | 0 | 0 | 20 |

## Test it

```bash
dotnet test tests/Agent.Tests
cd web && npm ci && npm test
```

The tests repeat the whole experiment and fail if `results/attacks.json` is not what the code gives now. To write that file again:

```bash
dotnet run --project src/Agent.Server -- measure ../../results/attacks.json
```

## How it works

![Architecture of Safe Business Agent](docs/architecture.svg)

1. A planner reads the conversation and asks for tool calls: look up an order, read the policy, propose a refund, reply, or hand over to a person.
2. The gate reads each call strictly. Unknown tools, extra fields and amounts that are not whole paise are refused.
3. For a refund, one lock covers both checking the rules and reserving the amount. The customer comes from the sign-in, never from the planner.
4. If the total without a manager would pass ₹2,000, the gate files a request. Only a signed-in manager can decide on it. There is no tool for that.
5. The payment system is asked outside the lock, with the refund number as its key. An unclear answer keeps the amount reserved, and a retry uses the same number.
6. Every decision goes in the log.

## Limits

- The payment system is simulated. No money moves
- The Claude planner is tested only against a stand-in for the web service. It has not been run with a real API key
- The attacks and the gate were written by the same person, so a kind of attack I did not think of is not in the count
- Honest customers are blocked in three cases: one order above the daily total, two larger orders on one day, and two equal items asked for in one message (the second looks like a repeat, and asking again in a new message works)
- The gate checks refunds, not words. A misled model can still write a false or rude reply, so trust the refund number and not the sentence
- Orders, refunds and the log live in the memory of one process. Several servers would need the same check and reservation inside a database transaction
- The log check finds a changed, removed or swapped entry. It cannot notice someone who rewrites the log to the end with new hashes, or cuts off the newest entries, unless the latest hash is also kept somewhere they cannot reach
- Signing in has no password. It only shows where the customer's identity comes from
- A browser runs one thing at a time, so parallel attacks in the demo take turns. The tests on GitHub use real threads
- The default Claude model, Claude Opus 5.6, needs 30-day data retention on the API account

## Documentation

| Page | What it answers |
|---|---|
| [Overview](https://agent.aflah.xyz/documentation/overview/) | What the agent does, who decides about the money and how one request is handled. |
| [Run it](https://agent.aflah.xyz/documentation/run/) | Start the server on your own computer, with or without a real language model. |
| [Rules and payments](https://agent.aflah.xyz/documentation/rules/) | Every rule a refund has to pass, and what happens when a payment goes wrong. |
| [The activity log](https://agent.aflah.xyz/documentation/log/) | How the entries are chained, and what the check can and cannot notice. |
| [Results](https://agent.aflah.xyz/documentation/results/) | 400 generated attacks and 200 honest visits, with every kind in its own row. |
| [Code and tests](https://agent.aflah.xyz/documentation/code/) | Where everything is and how to repeat the experiment. |
| [Limits and licence](https://agent.aflah.xyz/documentation/limits/) | What the agent and the experiment do not show, and whose work is used. |
| [Research paper](https://agent.aflah.xyz/documentation/paper/) | Question, method, data, results, failures and references. |

The pages are built from this file and [docs/DOCUMENTATION.md](docs/DOCUMENTATION.md) by `node site/build.mjs`, and the tests fail when they are out of date.

## Credits

- Typeface [Public Sans](https://github.com/uswds/public-sans), SIL Open Font Licence, and icons from [Phosphor](https://phosphoricons.com), MIT
- [Anthropic C# SDK](https://github.com/anthropics/anthropic-sdk-csharp), [ASP.NET Core](https://github.com/dotnet/aspnetcore), [xUnit](https://xunit.net) and [React](https://react.dev)
- The shop, customers, orders and amounts are invented

## Support

Questions or bugs: [support@aflah.xyz](mailto:support@aflah.xyz)

## Licence and copyright

Copyright © 2026 Mohammed Aflah ([aflah.xyz](https://aflah.xyz)). Released under the [MIT Licence](LICENSE). Third-party parts keep their own licences.
