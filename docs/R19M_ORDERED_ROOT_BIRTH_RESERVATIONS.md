# R19M M2c9: ordered direct root birth reservations

Base: experimental 3a93ef5a3d5e643f470a607c2bfdf4ab271738bb.
This is a narrow ordinary-live-battle transaction, not a character import
or a native opening host.

## Evidence and domain

R19S 4f7216a34d2015050c1fb7a8ee8ca87a441ad98f establishes the native
enclosing-Statedef rule and ordered direct births from -2 preceding
shared -1. At frame 0 the observed per-seat slots are 40000, 7600, 99999,
30000; 40000 shares the root command table while the other three own an
independent command buffer. Newborn command buffers are allocated only
after the action pass, and actors that die in the same pass are not
initialized. We independently reran the existing reduced-evidence
contract against the pinned R19S JSON: 8 scenarios, 2046 frames, 13
primary births, 1258 same-frame ghost births/removals, zero ghost command
initializations or writes, 8 primary and 8 root writes. This is a
reduced-evidence check, not a private archive or stock engine rerun.
R19T afaefafd6b08c64e3e94b7dc41ab4a4e0a9a0ac5 corrects the R19S report
summary and separately measures State 30000 HitBy and AttackDist.
Neither is newly admitted by this stage.

## Red/green boundary

M2c8 rejected every combination of direct -2 global creation and -1
tail creation. If only its constructor guard were relaxed, a newly
accepted -2 birth would still be invisible to an own NumHelper
predicate in the root -1 tail or earlier command guard, and two
creators could reserve the same singleton. The first four original
BattleSimulation cases failed at the previous admission gates
(6 initial rejection controls passed).

M2c9 admits only direct, noncontact A actors with independent native
input budgets. Every global birth must have an explicit source order,
positive source ID and exact own singleton absence predicate. Each
participating seat has exactly one authored -1 tail; ambiguous source
identity, duplicate global creators/order, a same-ID global creator of
a typed tail sync source, and later-phase/spatial/parent creators fail
closed. Same-ID global/tail reservation without sync is deliberately
supported as a duplicate-prevention control. Native root-bank admission
still requires the single exact typed tail sync cell; global actors
cannot become the root sync source. Mixed guards are restricted to
declared own counts and integer expressions; deferred body/variable
observers remain unproved and rejected. Early MAX cut-in is excluded
from this mixed domain.

The frame's already-accepted -2 sites are exposed by a count-only
seat-local reservation view to root command guards and the -1 tail.
No placeholder actor is added to the committed view and no state,
input, bank or command initialization is simulated by the reservation.
The ordinary existing allocation path commits eligible global births
in source order with pre-body root identity/facing and then the tail,
and runs actual newborn bodies without a birth-frame command sample.
An earlier successful direct ChangeState skips its own -1 tail but
does not discard that seat's earlier accepted -2 births. Current
priority retirement is already excluded from the count; newly accepted
births are included exactly once. Other seats' counts stay independent.
The existing late sync reads only the first live own tail actor, never
a new reservation.

## Tests

The authored sidecars in R19MNativeOrderedRootBirthTests use original
IDs 71/72/73 and an original command, not private corpus or guessed
physical mapping. They cover:
- two ordered global sites declared out of order, then a tail;
- successful earlier root command skipping only its own tail, not globals;
- same-ID duplicate prevention and same-tick fresh reservation after retirement;
- earlier root command guard seeing own -2 reservation but not an uncreated tail;
- root hitstop and foreign-seat isolation;
- zero birth bank, no newborn input sample, mirrored seat results and
  byte-identical checkpoint replay;
- isolated native integer sync source, unaffected by active earlier helpers;
- fail-closed malformed/unsupported ordered creator and sync domains.

## Deliberate limits and next step

This is not the actual frame-zero RoundState 0/1 host: the existing
StepNativeOpening guard remains. No mixed native move type/clock
population, shared root keyctrl mask 8, parent-local -1 creator,
same-frame ghost action/DestroySelf transaction, full native opening
animation, stock hardware input, SuperPause, actual attack/guard
collision or whole-character closure is claimed. In particular, the
actual parent's own var59 must not be replaced by root var59, and
a direct root with a nonzero latch must not be permitted to simulate
ghost creation. The next seam is a separately proved creator-local
shared -1/body transaction with per-actor own bank, ordered recipient
visibility, same-frame terminal exclusion and input initialization only
for survivors. R19T's legacy empty HitBy is a real active slot 0 mask
0 time 1, not a no-op; its AttackDist single zero writes only front X
guard range, not all axes or hit reach. The eventual admission needs
real actor-local state and consumers, not a flag that silently pretends
a noncontact object participates in collision/guard-distance detection.

## Acceptance results

- Initial red 4 rejected positives / 6 passing rejection controls; first
  green 10/10; final authored regression cases 14/14.
- Focused BattleCore 211/211; existing targeted Python 31/31.
- Same-host Release baseline 5474/5574 passed, candidate 5488/5588
  passed. Exact case-identity/outcome multiset comparison: 14 new
  passed identities, zero missing/changed outcomes, zero skips.
  The 100 historical private-fixture failures are identical by test
  identity, exception text and stack with only source line numbers
  normalized. No existing test, importer or CI workflow was changed.
