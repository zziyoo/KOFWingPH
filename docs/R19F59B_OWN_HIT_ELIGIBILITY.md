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
