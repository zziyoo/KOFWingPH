# Q216-T — shared authored exchange host

This bounded candidate connects the reviewed Q192/Q194 normal selection and positive attack clocks,
Q196 first-contact geometry, Q198 ledger/payment, and Q214 continuous receiver custody.
The authored positive actors share a single chronological host tick rather than running the receiver
ahead to its future handoff. The receipt from the calculated first contact sets the attacker's
pause (collision tick consumes one unit), outcome, and contact age. Frozen ticks retain that age.
The receiver's prior owned move type supplies the attack body, including its release to idle.
On the next update the ledger pays once and starts the actual receiver chain. Consumed contact
advances no longer accept any future geometry or receiver-life observations.
After either actor reaches its witnessed handoff, it is not simulated further.

The independent native evidence admits only the existing 32 mirrored quiet grounded normal epochs:
24 real first contacts (8 grounded hits, 12 guards, 4 trips), 8 whiffs. The exact Q200/Q214
projections are private and pinned. Source/negative scheduler bank and RNG, physical input,
and precontact geometry remain external. This is **not** the production BattleSession,
a full native scheduler, support for new collisions/re-entry, a full character import,
or a claim that all source dependencies are closed.

## Reproduction

Use the same private products and argument order as Q214 (see its README), substituting
`tools/Q216/ExchangeCheck` for `tools/Q214/ChainCheck`. The Q216 runner checks each host tick's
native attack/receiver controller order, clocks, banks and local RNG, pending/paid receipts,
receiver motion and actual handoffs. It serializes and replays the **whole** shared cursor each tick.
The prior Q214 independent receiver runner remains unchanged.

The regression rejects geometry after a consumed contact and missing facts at due receiver admission.
The controlled mutation increments contact age during freeze; the authentic native clock must reject
that mutant. No private native package, raw projection, or original asset is present in this
public source diff.

## Final verified results

- 32 source exchanges, 1,290 unique chronological host ticks, all 1,290 complete cursor restores;
  1,048 attack bodies, 908 receiver host ticks, 666 concurrent ticks.
- 24 calculated first contacts and exactly 24 next-update payments, 32 source attack returns;
  receiver returns: 12 state 0, 4 state 20, 8 state 11. 40,585 host/attack comparisons,
  19,192 receiver comparisons, and 48 deliberate boundary refusals.
- Mutant increments contact age during freeze: fails native 0-x-near at tick 371
  (expected 1, observed 2). Good source restored before final pass.
- Fresh Q214 gate: 24 chains, 908 ticks and restores, 20,245 linked checks;
  Q200 contact/shake custody 5,874 checks, 312 shake ticks and 24 transfers.
- Only the prior nullable warning in BattleSimulation.SourceObjects.cs appeared on build.
