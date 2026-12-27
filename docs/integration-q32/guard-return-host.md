# Q32: actual zero-payment ground guard return

Base Q31 `d848c38afdb140abdc03ae815796ea0ac07d683d`.
The opt-in controlled ground guard contact host now commits the entire
restricted zero-payment reaction, guard recovery and return to a
controllable source root. The older nonzero-payment audit continues to
reject at contact; ordinary Q27 near-contact rejection is unchanged.
No Godot visuals, native executable parity or full original-package
closure are claimed.

## Source return ordering

Pinned common1.cns.zss 357–373: the knockback function first sets
velocity to zero on HitOver; requests the fixed target 130 for State
151, or 131 for State 153, with ctrl=1. Its old body does not execute
further. 291–314: the new header has its own S/C state/physics,
inherits the previous AIR until ChangeAnim, and then evaluates
HoldDown before StopGuarding. Consequently a mismatched held Down
can change 130 to 131 (or vice versa) in the same action, followed
by 140 when holding Back is false or InGuardDist is false.
334–349: 140 has inherited posture and ctrl=1, selecting 140/141 on
Time=0. The source native post-body guard-end transition is the already
proved Q26/Q27 route to 0/11.

The new internal FromHitReturn entry accepts only the verified
terminal Q29 cursor, fixed source target, true ctrl, zero velocity,
and expected inherited AIR. The public Step still rejects arbitrary
Time=0 130/131 snapshots. It invokes the exact existing 130/131/140
controller interpreter; it does not fabricate a standing state.
The isolated host computes this transfer on the actual return frame
from actual input and pre-step threat, as used by Q27. At the commit
boundary, while still rejecting competing contacts/movement/KO, it
removes SourceGuardReaction and the legacy blockstun projection,
commits the returned source-owned guard cursor, and allows the
ordinary Q27 controller continuation. The actual returned 0/11 root
later accepts an authored command. Old checkpoint shapes remain
unchanged. The scope remains zero-payment, no competing contact
during the active reaction, no nonzero displacement, no unproved
pause/cancel. The receiver's force-feedback and visual AIR are not
verified in Godot.

## Run

```sh
export PYTHONPATH=tools/MugenImporter:tools/Q8
export Q8_IKEMEN=/path/to/pinned/ikemen
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
python3 -B tools/Q8/guard_reaction_host_archive.py --out /tmp/q32-host --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/GuardReactionHostCheck/GuardReactionHostCheck.csproj -c Release -- /tmp/q32-host
python3 -B tools/Q8/guard_contact_owner_archive.py --out /tmp/q32-paid --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/GuardContactOwnerCheck/GuardContactOwnerCheck.csproj -c Release -- /tmp/q32-paid
python3 -B tools/Q8/public_guard_archive.py --out /tmp/q32-old --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/PublicGuardCheck/PublicGuardCheck.csproj -c Release -- /tmp/q32-old
python3 -B tools/Q8/common_guard_contact_archive.py --out /tmp/q32-local
dotnet run --project tools/Q8/CommonGuardContactCheck/CommonGuardContactCheck.csproj -c Release -- /tmp/q32-local
```

Verified against prior generated archives (no importer changes):

- 69/69 Python.
- 24 complete grounded guard matches, both roster orders, both seats
  and six input patterns. 580 actual steps + 580 canonical checkpoint
  replays; 156 source reaction continuation steps, 24 knockback
  entries, 24 completed returns, 48 attacker frozen actions and 96
  negative checks. All 24 actual first block events exactly once,
  24 neutral returns and 24 actual button-started moves afterward.
- On the actual terminal frame: 6 continued held-guard states,
  18 guard-end states, 4 fixed-target/held-posture mismatches that
  correctly changed posture, 12 expired threats, 12 released Back
  (overlapping categories). Exact initial returned State, posture,
  physics, AIR, Time=1, ControlTick=1, ctrl=true checked.
- Four more same-match paired cycles: eight distinct real attack
  instances, eight blocked contacts and complete 0 returns, 202
  actual steps + 202 checkpoint replays. No stale group/double block.
- Q30 nonzero-payment: 8 genuine blocked contact refusals, 8 exact
  receipt restores, 80 preceding steps, 8 negative definitions.
  Q27: 1100 actual steps/restores, 12 guard returns, 2400 geometry
  tests, old contact refusal. Q29 local: 96 sequences, 768
  steps/restores, 264 pause observations, 97 invalid checks.
- One existing CS8602 warning retained. Full .NET suite, native
  executable and Godot not run in this round.

Next: the actual nonzero chip and power receipt must be deferred to
the original phase. Pinned char.go 11928–11931 accumulates
`getter.ghv.damage`, 12005–12007 accumulates `c.mhv.power` and
`getter.ghv.power`; 12549–12553 debits life only during the next
eligible MT_H actionRun; 12655–12664 pays both independently of
hitpause at the end of actionRun. This must not be double paid by
Core's old immediate settlement. Begin with static bounded nonlethal
chip in the exact neutral multiplier domain, both seats, power cap
and one-shot restored records. No claim on guard KO or general
damage scaling without evidence. Original full role closure 0/5;
main unchanged.
