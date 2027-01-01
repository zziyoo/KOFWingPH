# Q397E — Kyo source super follow-up launch (candidate)

The real state 2010 follows the 32-tick moving-owner SuperPause and
uses its literal palette modification: time 27, add and mul vectors.
The bounded positive root attack PalFX is retained as an owner-sourced
visual receipt, not a renderer implementation. A permanent all-attack
HitOverride register is admitted only for the authored protected helper
pose with an absolute NotHitBy mask, and retains its native -1 lifetime.
It is not admitted for the finite projectile catcher or for a hittable
helper; contact/state-transfer support is not claimed.

The actual attack helper's one-tick BindToParent is scanned before the
root in native attack priority and must be applied at final position
update. The candidate queues early root binding until both roots have
advanced, then reapplies an authored root-bound position after root push
but before contact, recomputing root x + facing * authored offset rather
than accumulating rounding errors. Nested early binds and unsupported
bound effect updates are refused. The helper's actual A,HP geometry
remains the contact authority. White foreground EnvColor (under=0) is
admitted only for actual helper first-hit contact, with the existing
source-specific receipt.

The scoped test runs the actual source startup and launch, asserts
source palette receipt, protected helper register and position binding,
and distinguishes a genuine completed whiff from an atomic source
refusal at the next unsupported post-hit SuperPause. It does not claim
payment or recovery for any refused route.

Run:
```
dotnet run --project tools/Q397E/Check -- <private-data> --launch
PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p 'test_q397*.py'
```
The default (without --launch) is the pending full source route.

## Full super follow-up candidate (Q397F)

The authored one-world-tick silent helper SuperPause has a distinct
zero-movement domain from the root-owned 32-tick startup. It is tied to
the actual consumed HP helper, target and paid receiver reaction. During
that world tick both root action clocks and common status meters freeze;
the consumed issuing helper's own action/contact clocks freeze while
other idle helpers spend their own positive super movement budget. A
reaction's frozen-world history is recorded without spending its
hitshake or paying the receipt twice. Native P2 defense multiplier is
one; no new defensive multiplier or audio is fabricated.

The original random P2 Explods use two shared source RandF draws in X/Y
order, preserving literal extents and sampled offsets with source
ownership. The anonymous effect ID remains -1. Only actual first-hit/
active target helper context, peer anchor and one-tick bind are admitted;
other randomized object forms remain refused. No renderer or original
engine visual parity is asserted.

The full test default is the intended acceptance mode for this candidate;
the older --launch gate describes the previous pre-payment checkpoint
and is useful only against that earlier source bank/runtime. Use --probe
for the actual next reported blocker. The new full gate checks the
original near hit/whiff, actual damage and recovery, separate helper
SuperPause clocks, randomized effect receipts, and frame-by-frame
checkpoint and presentation replay.
