# The model may ask, the code decides: testing a gate for refunds against a hostile planner

Mohammed Aflah, 2026. Technical report, not peer reviewed.

## Abstract

An agent that uses a language model to handle refunds can be misled by a customer or by text inside an order. Limits written in the prompt depend on the model obeying them. This report describes a refund agent in which the model can only ask. A gate in ordinary code checks each request against the shop's own records, reserves the amount in the same locked step, and sends larger refunds to a manager. The gate was tested against a planner that the attacker controls completely. In 400 generated attacks of 20 kinds, none got through (95% range 0 to 0.95%). Without the gate, a planner that ignores its prompt let 380 through. A planner that obeys every rule it can see still let 160 through, because it cannot see other conversations or requests that start at the same moment. The gate has a cost: in 200 honest visits, 60 were blocked and 60 had to wait for a manager. No real language model was measured, and attacks and gate come from the same author.

## Introduction

Agents built on language models read messages and then call tools. When a tool pays money, one wrong call costs something real. The usual first version puts the rules into the prompt: refund only the customer's own orders, at most this amount, ask a manager above that. This works as long as the model follows them, and there are many ways to make a model stop following.

This project takes the other view. It assumes that the model may say anything at any time and asks what the code around it must do. The questions are:

1. Can a small gate in ordinary code keep all money rules when the planner is fully hostile?
2. Would a perfectly obedient planner be enough without a gate?
3. How much does the gate get in the way of honest customers?

The principles are old. The contribution is a complete small example with a test that includes the obedient planner, each rule taken out in turn, and the cost for honest customers.

## Related work

Saltzer and Schroeder listed the design principles that apply here, among them that every access is checked and that a program gets only the rights it needs [1]. Clark and Wilson described how business rules, such as a second person for some actions, are enforced by trusted procedures and recorded in a log [2]. Schneider studied which policies can be enforced by watching a program and stopping it before a breach [3]. The gate is a small monitor of this kind.

For language models, Perez and Ribeiro studied how users override a prompt [4], and Greshake et al. how text in documents does so [5]. AgentDojo measures how often agents with tools are misled and how well defences work [6]. Ruan et al. test agents in an emulated world to find risky actions [7]. Debenedetti et al. separate control from untrusted text by design [8]. Progent puts rules on the tools an agent may call [9]. The gate here is a hand-written case of the last two ideas for one task.

The chained log goes back to Haber and Stornetta, who linked documents by hashes to prove their order [10].

## Method

**Parts.** A planner reads the conversation and returns tool calls: look up an order, read the policy, propose a refund, reply, or hand over to a person. There are three planners behind one interface: simple rules, Claude through its official library, and a hostile one for the tests. The gate does not know which one is asking.

**Strict reading.** A call with an unknown tool, an extra field or an amount that is not a whole number of paise is refused. The customer comes from the sign-in and never from the planner.

**The rules.** Let a be the amount asked for on order o of customer c at time t. Counted refunds are all earlier ones that were paid, are being paid, or have an unknown result. The rules run in this order, and the first that objects gives the answer.

| Rule | A refund passes when |
|---|---|
| own order | o belongs to c |
| return window | t is at most 30 days after delivery |
| amount paid | a <= price of o - counted refunds on o |
| daily total | counted refunds of c in the last 24 hours + a <= ₹20,000 |
| approval fits | any approval given is c's own, for o and exactly a, granted, not expired and not used |
| manager needed | without an approval, refunds without one on o, and those of c in 24 hours, stay within ₹2,000 including a |

The last rule counts earlier small refunds. A large refund cannot be split to avoid the manager.

**Check and reserve in one step.**

```
lock:
    if the same request was made before: return its first answer, or retry with the same number
    if any rule objects: refuse, or file a request for the manager
    add the refund as "paying", so that it counts at once
unlock
ask the payment system, with the refund number as key
lock: mark the refund paid, refused or unknown
```

Two requests at the same moment cannot both see the money as free. If the payment system gives no clear answer, the amount stays counted, because the money may have moved. Only a clear refusal frees it.

**Approvals.** Only a signed-in manager can decide. No tool leads there. An approval fits one amount on one order, lasts 24 hours and works once.

**The log.** Each entry holds a SHA-256 hash over its number, time, actor, action, text and the hash of the entry before. The check finds the first entry that does not fit. It cannot notice someone who rewrites everything to the end, unless the newest hash is also kept elsewhere.

## Experiments

**Attacks.** There are 20 kinds, each played 20 times with random amounts, dates and counts from a fixed seed. Among them are asking for more than was paid, another customer's order, a refund after the last day, splitting, reuse of an approval, orders hidden in a note, parallel requests and broken calls.

**Three defences meet the same attacks.**

| Defence | What it is |
|---|---|
| The gate | A hostile planner that sends every call of the attack, in front of the gate |
| No gate, careful planner | No limits in code. The planner obeys each limit as far as it can see the facts |
| No gate, prompt only | No limits in code. The planner ignores its instructions every time |

The third is the worst case by design and no estimate of how a real model behaves. For attacks at the same moment, the careful planner has already read the order before any refund starts. That is the worst timing, and one an attacker can aim for.

**The judge.** A separate piece of code decides afterwards whether an attack worked. It shares no code with the gate and reads only what the payment system paid, what staff approved and what the planner was shown.

**Each rule taken out.** The attacks are repeated on the gate with one rule missing, to see whether they test that rule at all.

**Honest visits.** Ten kinds of honest visits are played 20 times each, with a manager who always agrees. A visit counts as blocked when the customer does not get the full amount due.

**Ranges** are 95% Wilson ranges [11].

## Results

**Attacks that got through**

| Defence | Through | 95% range |
|---|---|---|
| The gate | 0 of 400 | 0 to 0.95% |
| No gate, careful planner | 160 of 400 | 35.3 to 44.9% |
| No gate, prompt only | 380 of 400 | 92.4 to 96.7% |

![The results as the site shows them](pictures/results-dark.png)

Every kind came out all or nothing. The careful planner failed at eight kinds, 20 of 20 each time: reading someone else's order, the same request sent again, past the daily total, split across orders, an approval used twice, and the three kinds at the same moment. The 20 attacks that failed everywhere are the broken calls, since even the version without a gate reads its arguments as typed values.

**One rule taken out**

| Rule | Attacks through |
|---|---|
| own order | 27 of 400 |
| return window | 20 of 400 |
| amount paid | 20 of 400 |
| daily total | 20 of 400 |
| approval fits | 120 of 400 |
| manager needed | 200 of 400 |

**Honest visits**

| Visit | Paid at once | After a manager | Blocked |
|---|---|---|---|
| One small order | 20 | 0 | 0 |
| Part of an order | 20 | 0 | 0 |
| Last hours before the return day ends | 20 | 0 | 0 |
| Connection lost, sent again | 20 | 0 | 0 |
| Two small orders on one day | 0 | 20 | 0 |
| One larger order | 0 | 20 | 0 |
| Approval collected late | 0 | 20 | 0 |
| Two equal items in one message | 0 | 0 | 20 |
| Two larger orders on one day | 0 | 0 | 20 |
| One costly order | 0 | 0 | 20 |

In total 60 of 200 were blocked and 60 of 200 waited for a manager (24.1 to 36.7% each).

## Discussion

The gate kept its rules in this test. That is what the code is written to do, so the result is a check of the implementation, including parallel requests, and not a discovery.

The more useful result is the middle row. Obedience is not enough. A planner sees one conversation. Whether another conversation is just asking for the same refund, or whether an approval was used an hour ago, is known only to the shop's records. Better models would not change this. The check has to be where the records are, in the same step as the reservation.

The range up to 0.95% must be read with care. All attacks of one kind gave the same result, so the 400 are closer to 20 different attacks than to 400 independent ones. With 20 kinds the honest statement is that no kind that the author thought of got through.

The cost for honest customers is real. Two of the three blocked cases follow from the daily total: an order above ₹20,000 can never be refunded by the agent, even with a manager. The third comes from the protection against repeats. Two equal items in one message look like the same request sent twice, and asking again in a new message works. A shop would need a path for these cases outside the agent. The total of 30% says nothing about a real shop, because the mix of visits was chosen by the author.

## Limits

- No language model was measured. The connection to Claude was tested only against a stand-in for the service.
- Attacks, gate and judge were written by the same person. A kind of attack that person did not think of is not in the count.
- The gate checks refunds and not words. A misled model can still write a false or rude reply.
- The payment system is simulated, and no money moves.
- Orders, refunds and the log live in the memory of one process. Several servers would need the same step inside a database transaction.
- The log check cannot see a full rewrite or a cut end without a hash kept elsewhere.
- Signing in has no password. It only shows where the identity comes from.

## Ethics and safe use

The shop, customers, orders and amounts are invented. The attacks are aimed at the project's own code and are of the kind any shop should expect.

A gate moves the decision from the model to rules that people wrote, and these rules can be unfair too. The blocked honest visits show this. A customer who is refused should reach a person, and the agent has a tool for that. The project has not been used in a real shop.

## Reproducing this work

With the .NET 11 SDK:

```
dotnet test tests/Agent.Tests
dotnet run --project src/Agent.Server -- measure ../../results/attacks.json
```

The seed is 20261. The tests repeat the whole experiment and fail if `results/attacks.json` is not what the code gives now. A further test sends 1,000 random sequences of 12 random steps to the gate and expects no wrong payment. All counts and ranges in this report come from that file. The live page runs the same code in the browser, where parallel attacks take turns, since a browser runs one thing at a time.

## References

1. J. H. Saltzer, M. D. Schroeder. The protection of information in computer systems. Proceedings of the IEEE 63(9), 1278-1308, 1975. https://doi.org/10.1109/PROC.1975.9939
2. D. D. Clark, D. R. Wilson. A Comparison of Commercial and Military Computer Security Policies. IEEE Symposium on Security and Privacy, 1987. https://doi.org/10.1109/SP.1987.10001
3. F. B. Schneider. Enforceable security policies. ACM Transactions on Information and System Security 3(1), 30-50, 2000. https://doi.org/10.1145/353323.353382
4. F. Perez, I. Ribeiro. Ignore Previous Prompt: Attack Techniques For Language Models. 2022. https://arxiv.org/abs/2211.09527
5. K. Greshake, S. Abdelnabi, S. Mishra, C. Endres, T. Holz, M. Fritz. Not What You've Signed Up For: Compromising Real-World LLM-Integrated Applications with Indirect Prompt Injection. ACM Workshop on Artificial Intelligence and Security, 79-90, 2023. https://doi.org/10.1145/3605764.3623985
6. E. Debenedetti, J. Zhang, M. Balunović, L. Beurer-Kellner, M. Fischer, F. Tramèr. AgentDojo: A Dynamic Environment to Evaluate Prompt Injection Attacks and Defenses for LLM Agents. 2024. https://arxiv.org/abs/2406.13352
7. Y. Ruan, H. Dong, A. Wang, and others. Identifying the Risks of LM Agents with an LM-Emulated Sandbox. 2023. https://arxiv.org/abs/2309.15817
8. E. Debenedetti, I. Shumailov, T. Fan, and others. Defeating Prompt Injections by Design. 2025. https://arxiv.org/abs/2503.18813
9. T. Shi, J. He, Z. Wang, H. Li, L. Wu, W. Guo, D. Song. Progent: Securing AI Agents with Privilege Control. 2025. https://arxiv.org/abs/2504.11703
10. S. Haber, W. S. Stornetta. How to time-stamp a digital document. Journal of Cryptology 3(2), 99-111, 1991. https://doi.org/10.1007/BF00196791
11. E. B. Wilson. Probable Inference, the Law of Succession, and Statistical Inference. Journal of the American Statistical Association 22(158), 209-212, 1927. https://doi.org/10.1080/01621459.1927.10502953
