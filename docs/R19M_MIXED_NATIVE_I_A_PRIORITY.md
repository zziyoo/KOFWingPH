# R19M M2c10: bounded direct native I/A priority population

Base: e1ce70c99da45b57d40a6a9793eb3369811dc00e (M2c9).
This stage uses the existing ordinary-live-battle host and native root
sync cell. It is not the real opening host or a complete character.

## Source evidence and bounded domain

R19S 4f7216a34d2015050c1fb7a8ee8ca87a441ad98f, report
docs/R19S_PARENT_HELPER_LIFECYCLE_AUDIT.md section 4.1 frame-1 run order:
30000 (move type A, priority 5) before idle roots (priority 4);
40000,7600,99999 (I, priority 2) after the roots, by assigned ID.
The frame-zero per-seat creation order is 40000/7600/99999/30000;
the first three originate in actual State -2, the last in -1.
The former 40000 aliases root commands (keyctrl mask 8); the other
three have independent command buffers (mask 9). R19R distinguishes
an attacking root's lower native ID before an A helper and documents
the -1 root sync skip/delay. R19S records parent 7600 creates a ghost
before its own terminal at f303, then 99999 begins f304.

The pinned R19S reduced-evidence contract was rerun in this stage:
8 scenarios, 2046 frames, 13 primary births, 1258 ghost births and
removals, 0 ghost command initializations/writes; 8 primary and 8
root latch writes. These are reduced evidence checks, not a private
archive or stock-engine rerun.

In M2c9 the plan rejected every mixed native I/A population. Merely
removing that admission guard cannot work: the ordinary late pass
previously used allocation ID order, so an attacking root's A helper
would execute *after* an older I helper; late I would also fail to
count already accepted -2/-1 root births, and a terminal newborn
could remain count-visible to a later appended newborn.

M2c10 admits only the existing direct ordered singleton -2/-1 domain
with one A tail and bounded stationary I bodies using explicit
independent native command clocks. Each I must be reachable solely
from a direct ordered -2 site with the exact one-cell native -1 sync
bank in its own seat. Its body is limited to null, VarSet, VarAdd,
terminal; local expressions, exact own sync-bank reads, and literal
positive own declared Helper counts. No ParentVar writes, foreign
reads, random, motion, contact, components, facing updates, persistent
lifetime, other clocks, root-only opening/body observers, or I tails
are newly admitted. All old restrictions remain on other populations.

## Transaction ordering

- Keep the existing early A preview relative to an idle root. I
  helpers never enter that preview; the executed A result is applied
  exactly once on commit.
- For a root already in an A action, the existing late phase of its
  A helper follows the root sync; then old I bodies execute after A,
  in allocator-ID order. The returned checkpoint population is sorted
  in original allocation order rather than action order. Cross-seat
  ordering is not licensed as observable; this bounded domain has
  only own-seat reads and the isolated sync cell.
- The I body's count sees the actual live prior actors and
  accepted root -2/-1 reservations, minus marked terminals. Accepted
  reservations are count-only until allocation; no new object's
  variable or input is observed before its body.
- Actual ordinary newborns run in append/creation order after old
  actors, never sample the birth frame, and a newborn that terminates
  is excluded from subsequent appended bodies' count on the same
  tick. The allocator still consumes its ID but no survivor is
  invented. This models the local observation boundary, not actual
  native command-table allocation internals.
- Independent scripted-pause allowances continue I and A updates
  without executing root sync during the freeze. After thaw the
  actual root sync is visible to late I.

## Original regressions

R19MNativeMixedPriorityTests uses independent authored sidecars,
original IDs 71,72,73 and an original one-button command, not archive
commands or guessed physical mappings.

1. Both seats: A writes -1 before an idle root, root sync is visible
   to I, I1 terminal removes it before I2 observes own count; the
   opposite seat is unchanged. Next frame A terminal is excluded;
   root's accepted -2 replacement counts exactly once before its body,
   and continued held input is not sampled by the newborn. Restored
   checkpoint replay is byte-identical.
2. Attacking root with actual authored A source program: root sees
   prior A bank, A writes later, I reads still-zero root cell; next
   tick root sync commits -1, late A retires before I's count. This
   specifically catches the old allocation-order late loop.
3. On the birth frame an earlier I terminates before the next I
   body, so later I sees count zero; a previously alive I on the
   next frame sees the accepted root reservation before the new
   I's terminal body. Same tick birth and removal never leave a
   committed input state.
4. Scripted Pause: I and A independently run and sample while the
   root bank remains 0; thaw updates the bank and I's root read.
   The original I and A clock and checkpoint identities remain.
5. Eight rejection controls: untyped bank, I tail, parent write,
   undeclared count, random, opponent-facing clock, persistent I and
   RoundStart I.

## Remaining boundaries

Actual State 7600 and 99999 full bodies, including parent writes,
float banks and other selectors, are not admitted by this stage.
40000's shared root command table, real RoundState 0/1 opening host,
SuperPause, actual body/contact/guard consumers, child helper ownership
and complete character closure remain separate proof obligations.

Next seam: shared -1 creator-local phase before I's own body. Use
the creator's own var59, not root var59, and count the actual live
population plus earlier accepted births. A proof-bounded appended
ghost must run its own body and terminal even when the creating
I terminates that same tick (R19S f303); preserve creation order
relative to already accepted root births and never create a survivor
with a dead parent. Frame-end input initialization must occur only
for survivors; don't reinterpret a direct root nonzero birth as the
real shared-helper creation. R19T HitBy slot and AttackDist remain
separate actual actor-local consumers, not flags which silently
invent contact semantics in this noncontact domain.

## Acceptance

Initial red: 4 original positive cases rejected at the previous
all-A admission gate, 8 rejection controls passed. Initial green
12/12; final original cases 13/13 including the Pause transaction.
Focused BattleCore 224/224 and existing targeted Python 31/31.
Same-host Release baseline 5488/5588 passed, candidate 5501/5601
passed; 13 newly passed test identities, no missing/changed outcomes
or skips. All 100 historical missing-private-fixture failures are
identical by case identity, exception message, and stack with only
source line numbers normalized. No existing test, importer or CI
workflow changed.
