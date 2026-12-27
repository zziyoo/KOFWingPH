# Q27 — source-owned grounded guard threat and restricted guard host

Base Q26 eb8b6b84f6ef60899ea59936d3eb3e73ed246cfe. Independent candidate.
No main, formal character visibility or released data changes.

## Ownership and narrow execution

Opt-in `controlled-motion-common-ground-guard-v1` extends Q25.
Receipt requires the actual owner [Size] single positive integer
attack.dist, no competing attack.dist.width/height/depth or dynamic
AttackDist/HitDef guard distance override. User policy does not supply
this range. Public char.go lines 397,4460–4463 give the native
default-zero back range and explicit front parsing; bytecode.go 5410–5420
resets the HitDef guard distance on ordinary state entry. Public
char.go 14096–14120 checks MT_A and strict front range
0 < relativeX < owner distance (ground Y/Z zero compatibility).
The additional bytecode digest is verified and retained by the
archive resolver; absent or incorrect digest cannot authorize the
guard host. Actual source-owned grounded attacks in the admitted scope
have MT_A throughout their finite action with only HitDef/null/return
controllers. Their imported GuardThreatFrames equals the authored
total action and ForwardGuardDistance equals the exact owner constant.
Core validates those fields and absence of unowned guard geometry.

The existing strict GuardThreat projection consumes the prior committed
attack and position state for the new ground-only host. In a stationary,
controlled public0/11 opponent-facing ground root, Back (+optional
Down) with that observed threat takes the selected source120. The
actual Q26 functions and source120,130,131,140 run once in the
movement phase, projecting stand/crouch and the owned AIR while
keeping the root stationary. The same public 0 or 11 source body
executes on guard-end return. The optional CommonGuardCursor preserves
the exact held/finite AIR control clock and current source posture.
Old snapshots omit it. No arbitrary time/animation reset on high/low
switch: Q26's actual source order determines the transitions.
Attack cancels, unrelated movement and auto-turn are deliberately
locked while this cursor is active. Actual contact/reaction under
source guard ownership is explicitly refused, rather than
misrepresenting ordinary host blockstun as native 150–155.
The new host is a controlled, no-contact, grounded projection using
committed threat, not a claim of all native actionPrepare/actionRun
or hit-detection phase equivalence, air guard, helper/projectile
threats, or complete guard-hit execution.

## Gates

Two original synthetic source archives, explicit front distances
160/140 and a longer authored normal attack to exercise held guard.
New Python tests initially red against Q26 due to unmapped domain;
a first host fixture was rejected for owner/host gravity mismatch,
then corrected using exact owner gravity.

Actual BattleSimulation.Step:

- 20 dual-seat matches, 1,100 steps and 1,100 independent serialized
  restores. Twelve threat-backed guard entries; eight exact-distance
  and outside-distance matches never enter native guard. 240 actual
  pre-step threatened observations, 2,400 strict distance probes
  around real active source moves (behind, zero, just-inside,
  exact-limit and beyond).
- 238 source guard ticks, 12 high/low-related transitions, 104 held
  samples, four actual standing and eight actual crouching source
  returns. Actual world position is unchanged during guard, posture
  and cursor match the Q26 local evaluator at every guarded tick.
- Four tampered definitions, two bad cursor variants and one actual
  close-range guard contact rejected. The latter remains a guard-hit
  blocker, not a claimed successful defensive reaction.

Regenerated Q25 16 JSON files remain byte-identical; existing source
backdash host 1,344 actual steps/restores and Q26 1,256 local guard
steps/restores repeated. Source Python suite Q8–Q27 61/61. Supporting
Core build preserves existing CS8602 warning.

Pinned public Ikemen revision 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0.
No native executable, full Core, O2/Godot or authorized original
package run. Original whole-package closure remains 0/5. Restricted
fixture-backed guard linkage does not imply release acceptance.

## Reproduce

```sh
export Q8_IKEMEN=/path/to/pinned/ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
python3 -B tools/Q8/public_guard_archive.py --out /tmp/q27-guard --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/PublicGuardCheck/PublicGuardCheck.csproj -c Release -- /tmp/q27-guard
python3 -B tools/Q8/public_backdash_archive.py --out /tmp/q27-bb --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/PublicBackdashCheck/PublicBackdashCheck.csproj -c Release -- /tmp/q27-bb
python3 -B tools/Q8/common_guard_archive.py --out /tmp/q27-local
dotnet run --project tools/Q8/CommonGuardCheck/CommonGuardCheck.csproj -c Release -- /tmp/q27-local
```
