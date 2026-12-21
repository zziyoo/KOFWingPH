# R19-F59B1: actor-owned default-one negative hit slot

This checkpoint implements the old CNS ordinary slot-0 `NotHitBy value`
controller for a single persistent, non-contact, independently clocked
neutral helper created directly by its real root. The helper's source AIR,
coordinates, contacts (none), role and lifetime are unchanged. The opening
configuration form must be unconditional. A separate owned logic test can
assert once on an exact literal local Time. A second writer, another slot,
non-default duration or unrelated pause override is not admitted. Both
the controller body and every creator must come from an unambiguous
DEF-selected executable CNS member. The constants-only `cns` role is
not source execution, even if the state parser can read it.

When duration is exactly one, the eligible source controller's firing
at the current completed local tick is the active slot. Before the first
eligible run there is no protection. On the next eligible tick the old
duration has expired; only an actual new source firing reinstates it.
A fully frozen timer holds the slot and last firing. An actor with an
independent allowance can progress, so its one-shot assertion expires
while the other actor holds. The existing checkpoint stores the actual
firing and elapsed actor tick; its format does not change. The typed
program validates the closed relation between them on restore.

The posture mask uses S/C/A bits in that order. An exact class is one of
NA/SA/HA, NT/ST/HT or NP/SP/HP. The A* family alias selects all three subtypes
in the authored attack, throw, or projectile class. A permitted consumer
must supply the actual current attacking posture and the actual source
attack attribute. Match suppression uses posture OR attack class, not AND.

This checkpoint does not add any melee, throw, or projectile contact path
for a non-contact actor. Existing F43 combat-window behavior is unchanged.
A separate contact proof must read an actually committed source condition
after eligible prepare and before damage/contact receipts. No inference of
permanent invulnerability or invented collision geometry is made.

Pinned evidence:
[old CNS compiler selects the slot](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler_functions.go#L65-L86),
[controller time defaults to one and writes the owning actor](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L5467-L5522),
[eligible actor prepare and old slot countdown](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12215-L12372),
[separate native posture OR class comparison](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L10969-L10993).

## R19-F59B2: current-tick root melee contact

A separate, already established single-state combat body can keep one
ordinary executable own NotHitBy row alive unconditionally or through
a literal `Time<=N` prefix. This is an additional narrow bridge, not a
reclassification of B1 configuration actors or any existing F43 static
window. The old F43 `Time=N` source keeps its previous compiled data.

The existing early controller pass runs once before root melee contact
on each eligible protected-body tick. It writes the actual new slot state
and, when applicable, activates the original dynamic HitDef in source
order. A B2 body's **own hitstop** preserves its held position, source tick and
previous slot. It can still receive a different eligible root hit against
that held body; it does not advance its program, run physics, or publish
an outgoing strike while held. This is distinct from a **global** pause
with no collision phase. The original F43 static path is unaffected.

The pre-contact path reads that same execution and local tick;
the late stage commits the result without running the body program
again. For the supported prefix, the last firing remains available in a
checkpoint, but only a firing at the currently eligible local tick is
active. A fully frozen established body holds both combat and source
time. A rejected contact does not mutate damage, create hitstop, emit a
receipt, or spend the incoming group.

Only the actual source root melee posture and explicit NA/SA/HA
attributes are used through this bridge. Proof is for a directly
created existing finite combat body with an actual hurtbox, no second
incoming mask, no borrowed or local state-machine transition, no
independent combat pause allowance, no new contact classes, and no
arbitrary/externally mutating early controller behavior. The former
dynamic HitDef capture can still read its proved native root value; an
ordinary local writer cannot start reading from the root simply by
accompanying the newly early filter. Older separate dynamic/retained
damage adapters and per-contact/counter overrides on both root and
object attacks are refused instead of quietly omitting or overriding
the hit. This does not reject the actual authored source HitDef capture.
Likewise, a separately configured local get-hit corpus cannot be mixed
with this bridge by explicitly disabling Target tracking. Neither rule
changes a legacy-only roster. The typed roster also refuses an active root or
object HitDef with `keepstate=1` before the first frame: B2 has neither a
local get-hit library for its receiver nor an object-to-root KeepState adapter.
An explicit zero and an omitted field retain ordinary behavior. The existing
F44-C3 root-to-owned-receiver case still uses its original library. The raw
importer already refused this unsupported authored field in both B2 roles.
Throws, projectiles, reversals, live Target
mixing, helper-to-helper contacts, and native birth-frame contact are
separate dependencies, not equivalent to this proof.

Same original-owned source entry used for the active refresh,
posture-only, unconditional and old static/unprotected controls:
on both seats protected overlap is denied at the current local tick,
the expired overlap hits exactly once (11 damage), and the old static
case agrees where its authored window is the same. The class-only
condition does not stop the unselected special class (13 damage). The
posture-only condition stops that same special class when the live
posture matches. A real new SuperPause and its thaw are separate
BattleCore cases; the generated-role replay exercises the existing
scripted freeze and byte-identical 39-frame checkpoint continuation.
The complementary two-HitDef fixture rearms the attack at real Time 5.
The held-body and zero-pause controls both receive 13 damage at step 7
and 5 at step 8 when neither attack matches. In the posture filter
controls, the attack keeps its declared S/SA attribute but actually
enters C at Time 5; step 8 is therefore denied in both cases. These
eight dual-seat rows check exact frozen coordinates, unchanged firing
records, no outgoing attack during hold, and byte-identical replay.
The pinned source engine
[permits collision during own hitpause](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12922-L12927).

None of these checks declares Windows, Godot/Vulkan rendering, or
full-character source closure.
