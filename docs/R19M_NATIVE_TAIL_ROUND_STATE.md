# R19 M2c6 — live-only RoundState guard and opening-host boundary

Parent `3ac7e70ffbc3ace7e4edc50b6ba16d5a44e97f90` (M2c5).
Independent M/N/O source audits `0e1558e`, `9934d49`,
`3e23b8f` remain separate.

## Native source evidence

M's redacted controller metadata (Terry.cns:2738) and N's CMD
audit prove the negative latch's last OR branch is a hold-command
condition combined with (RoundState=0 || RoundState=1). The earlier
11 press branches have no RoundState gate; the positive latch's
root/local zero guard is later. No real physical binding is inferred.

Pinned `5dac5caf` system.go blob
`3d1adce48d8ad64babb590fe865af41966612029`, char.go
`82c17cfd35a9a404979b97f0aa708b10a441e837`, bytecode.go
`f8e6981c11a59f191220192473ba185c3e5bb9f1`.
System.roundState (1887ff) derives the phase from intro counter,
finishType, postmatch flag and fight-screen timing; bytecode.go:2680
pushes that exact result. In this reference the positive intro counter
still means 1, even during the fight call before control; do not
assume the Mugen display timing mentioned in the comment instead.

Reproduce pinned unmodified function with synthetic System fields:

```sh
python -B tools/R19M_NativeTailBankProbe/round_state_probe.py --source <pinned-src> --go <go>
```

All 10 cases passed, using ctrl_time=10, over_waittime=5:
| intro | unfinished | postmatch | native RoundState |
|---:|---|---|---:|
|12|true|false|0|
|11|true|false|1|
|10|true|false|1|
|1|true|false|1|
|0|true|false|2|
|-1|true|false|2|
|0|false|false|2|
|-5|false|false|3|
|-6|false|false|4|
|0|false|true|0|

Only the getter is executed with a symbolic finish sentinel; not
the full native stepRoundState, controls, round scheduling or render.

## Why the opening is not silently enabled

Current BattleSimulation.NativeOpening requires two authored
native root-neutral/5900 hosts. Its StepNativeOpening explicitly
rejects active object births and advances with allowSpawns=false.
M2c4's native -1 bank intentionally excludes that entry/neutral
domain. Generic SampleOpeningInput only primes root recognition,
without running the source action controllers. Treating it as
RoundState 0/1, or starting this Helper only after skipping intro
and claiming original startup equivalence, is incorrect. M2c6
does not authorize either.

## Narrow live runtime

Permit exact literal equality comparisons with RoundState 0, 1 or
2 inside an A Helper program only when each creator is bound to
the same M2c4 sole native integer sync cell. No arbitrary arithmetic,
later phase predicate or unbound scope. Old root read validation
and no-contact/no-space/no-machine boundaries remain. Previous
and current transaction visibility stay unchanged.

The admitted host is actual ordinary live battle (phase 2).
Early execution explicitly receives 2; late/newborn/independent
pause paths use the actual live phase, failing closed if executed
outside it. If this opted-in plan is sent through the existing
input-only pre-fight API, it raises NotSupportedException before
committing a frame. Genuine native opening is still not admitted.
This is a safe partial live-domain compatibility, not a complete
native 0/1 implementation and not a playable original character.

## Original regressions

Synthetic distinct logical press and hold keys are only a controlled
fixture; not a claimed original input mapping. Actual BattleSimulation
tests cover:
- live 2 witness on birth and priority passes; fresh press/unordered
  hold interaction leaves -1 for one seat and +1 for hold-only seat,
  confirming the 0/1 negative branch does not fire in live phase;
- pause stays live phase while root sync is frozen;
- authored A root late actor and newborn use the same phase;
- synthetic opening samples throw before a state/input-history/
  scheduler commit, rather than misrepresenting an opening;
- raw/derived, phase 4 and untyped scope expressions reject;
- checkpoint replay and prior regression suite.

Red: four expected failures at the previous native A expression
validator; four invalid cases already rejected. Focused **163/163**,
8 new tests. Python bank/clock/round-host suite **31/31**.
Native getter **10/10**. Neither M/N original material nor original
command literals are uploaded. Full native engine and real source
character were not executed.

Same-host full Release BattleCore: 5438/5538 baseline ->
**5446/5546** candidate. Exactly eight added passing test identities,
none removed/skipped. All 100 historical private-fixture failures
have identical names, error messages and stacks, normalizing only
source line numbers. Both complete full runs exit 1 for those
historical failures. No existing assertion/counting gate modified,
no changes to shared importer, original assets, CI, formal package,
main or Windows.

Next steps: before admitting native 0/1, split the fresh 5900 entry
controller transaction from the root -1 phase and prove the
real native creator/command timing with the source opening host.
The existing native entry path must retain its own state/animation,
root-seed and branch ordering; an independently measured full
reference-engine trace would be particularly useful. In parallel
the explicit original !IsHelper=>SelfState(0) safety guard,
Invisible assertion, exact HitBy and AttackDist(0) can be
investigated without conflating non-contact logic with combat
bodies. HitBy raw attribute operands remain redacted; do not invent
them. No increase in closed original characters.
