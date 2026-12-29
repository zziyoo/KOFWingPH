# Q224-T: original ordered crouch decision, including the earlier prefix

Parent `dc18cb87001c4d9e4d22956c931c605508f7ea81` (Q222-T).
This is the original Terry's **first controlled human crouch normal** lane;
it does not make the full -1, -2, -3 chain, full helper scheduler or complete
character playable.

## Source authority

The full original 236-row -1 program and 88-row command-helper positive body
use the already reviewed Q144–Q147 products without loosening any fingerprint.
The runtime verifies `1102cdeafaa905b679f0d5cbd1b0cd7fe703e4a80c40c847a326b037b2d0fc14`
(root source), `c2ed5d7b4189afeda31dcac0eb80f1cc4c431af180c45706ae66a66b3e23e3ab`
(helper body), and `92c476d9a2ce2cad9a613607a2a0c35946fd0494b650b44eb2adfbf00a522309`
(physical definitions).

`SourceCrouchHumanPrefix` executes the declared predicates and first reachable
ChangeState from sites **0–77** in source order. It cannot accept a manually
supplied PrefixAccepted Boolean or a caller-supplied command list. Unknown
reached operations refuse; an earlier transfer is reported, not executed by the
crouch host. It reuses the existing Q222 paired input recognition and subsequent
Q220/Q218/Q216 source exchange. Older entry points remain compatible and pinned.

### Why the command-helper zero-latch proof is narrow

The original command helper 99999 is a normal helper with scalar keyctrl=1.
The pinned native initialization gives it a fresh integer variable bank and
only command-level control (not negative-2 or -3). The original source has no
-4 definition, root-only writes to relevant helper slots in -1, and the child
detector 30000 has no parent variable writes. Its own command latch body contains
35 authored integer setters each paired with a decrement conditional on a
positive existing value. All setter guards entail a CMD that requires a
button/up or a repeated exact horizontal cardinal press under stable relative facing. The proof
checks **all** declarations for each necessary command, including variants.
Neither the old signed ages nor an arbitrary caller Boolean substitutes for
this proof.

The source prefix cursor tracks whether the preceding chronology has only
neutral/down or a single exact cardinal press per horizontal direction (a diagonal interruption and reentry counts as another press), with no
buttons, up, or facing changes. It allows the current first attack sample;
any subsequent attack refuses. During the Q220 controllable interval, the
computed position and facing bind every sample, and an unbound nonneutral
history cannot enter exchange. Helper presence, actual root integer bank,
round and root economy are still external boundary facts. This specifically
does **not** claim direct observation of all 35 native helper slots: all four
native observed low slots match the source-derived zero bank; the higher-slot
zero invariant is from authenticated source and input constraints. The
proof excludes foreign helper rewrites and any unproved later/AI domain.

The private authority verifier checks native file pins, helper initialization,
control-index scheduling, absence of authored -4, helper identity and the
detector's lack of parent writes. Its private receipt SHA-256 is
`a9adff9e10978bab95eb91742e0c1ae9eacccb2b513a85adfa44361c36aed5b6`.

## Reproduction (private inputs only)

The authorized original archive, native raw traces and derived JSON are not
published. Use the prior Q222 physical projection and authenticated products.
The Q224 projector checks both Q198 repetitions against their existing raw
manifest and checks root -1 envelopes, including actual executed controller
sites, root ID/seat, control, motion, root bank, low helper slots and destination.
Expected site/state/names are oracle only. Scoped prefix projection SHA-256
`228846fad20ecbcf92fef639f838c32a0b2d685b8606b08360737a54d10eb36b`.

```sh
python tools/Q224/authority_check.py "$ZIP" "$ENGINE" "$ROOT_SOURCE" "$MODE_BODY" "$PRIVATE_AUTHORITY_RECEIPT"
python tools/Q224/native_prefix_cases.py "$Q198_TWO_RUNS" "$PRIVATE_PREFIX"
dotnet run --project tools/Q224/PrefixCheck -- "$DETECTOR" "$CMD" "$MODE_BODY" "$PHYSICAL_CMD" "$Q222_PROJECTION" "$ROOT_SOURCE" "$PRIVATE_PREFIX"
dotnet run --project tools/Q224/ExchangeCheck -- <30-Q222-private-arguments> "$ROOT_SOURCE" "$PRIVATE_PREFIX"
```

Both scopes check 640 actual first controlled state-11 pre/post -1 observations
from 32 real mirrored routes: 32 original selections and 608 no selections
through site 77, totaling 49,872 ordered controller guard visits. Later
root writes on the no-selection route (sites 96 and 103) are native-observed
but outside this stage. In the integrated test, state/type/control/time and
position at the sample are compared from computed Q220 motion; the root bank
at pre-1 is still the authentic input. Every 11,744 paired physical sample
has a serialized restore/replay and the exact current command names are
compared at actual prefix observations. An independently rerun Q222 gate is
required before publication.

Controlled mutation: remove the original site-67 "not holddown" conjunct. The
actual 0-x-near route at F366 fails (expected 74, got 67), proving this is not
just a replay of the selected suffix. Independent synthetic first-sample CD
input selects the preceding site 56 -> 250, while prior attack, repeated or
diagonal-reentered cardinal, changed facing, missing helper, and tampered
source authority refuse. The synthetic cases are not counted as native routes.

Final focused native prefix: 39,146 standalone comparisons and 42,986
integrated comparisons; the 6 synthetic refusals are separate. The integrated
host passed all 32 exchanges, 1,290 chronological host ticks and full restores,
1,048 attacker and 908 receiver ticks (666 concurrent), 24 real contacts and
24 payments, 42,003 exchange comparisons and 240 deliberate refusal checks.
The Q220 opening, Q218 peer approach and Q216 receiver checks remain
207,272 / 20,183 / 19,192 respectively.
